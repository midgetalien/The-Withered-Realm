using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;

namespace Weblands.Patches
{
    // HEADLESS PICK. Ported from the contributor's own mod Let It Grow (published as Wubarrk), by the same author
    // as this contribution, and contributed under this repository's MIT licence. The same file is meant to ship
    // in several mods at once; only the namespace and the logger differ between copies.
    //
    // Valheim 1.0.32's Pickable.RPC_Pick passes the local player's ZDOID to the pick effect:
    //     m_pickEffector.Create(basePos, Quaternion.identity, null, 1f, -1, Player.m_localPlayer.GetZDOID());
    // Player.m_localPlayer is null on a dedicated server, so when the server is the owner of the bush at that
    // moment (or an automation mod picks it), RPC_Pick throws before any drop and before RPC_SetPicked.
    //
    // A transpiler, so vanilla's body and every other mod's patches on RPC_Pick keep running. Only the pair
    //     ldsfld  Player.m_localPlayer
    //     call    Character.GetZDOID()
    // becomes one call to LocalPlayerZdoidOrNone(), which answers ZDOID.None without a local player. On a client
    // the result is what vanilla computed.
    //
    // Idempotent (the "marker" is the IL pair itself): Harmony feeds each transpiler the previous one's output, so
    // when another copy of this patch got there first, the pair is gone and this one returns the IL untouched.
    // Keep the class and method names identical across copies.
    [HarmonyPatch(typeof(Pickable), "RPC_Pick")]
    public static class Pickable_RPC_Pick_HeadlessPatch
    {
        private static readonly ManualLogSource Log = Logger.CreateLogSource("Weblands.HeadlessPick");

        public static ZDOID LocalPlayerZdoidOrNone()
        {
            Player local = Player.m_localPlayer;
            return local != null ? local.GetZDOID() : ZDOID.None;
        }

        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> code = instructions.ToList();
            FieldInfo localPlayer = AccessTools.Field(typeof(Player), nameof(Player.m_localPlayer));
            MethodInfo getZdoid = AccessTools.Method(typeof(Character), nameof(Character.GetZDOID));
            MethodInfo safe = AccessTools.Method(typeof(Pickable_RPC_Pick_HeadlessPatch), nameof(LocalPlayerZdoidOrNone));

            if (localPlayer == null || getZdoid == null || safe == null)
            {
                Log.LogWarning("Weblands: Pickable.RPC_Pick headless guard could not bind Player.m_localPlayer / Character.GetZDOID - RPC_Pick left untouched.");
                return code;
            }

            int swapped = 0;
            for (int i = 0; i + 1 < code.Count; i++)
            {
                if (!code[i].LoadsField(localPlayer) || !code[i + 1].Calls(getZdoid))
                {
                    continue;
                }

                // Carry labels and exception-block markers of both instructions onto the replacement.
                CodeInstruction replacement = new CodeInstruction(OpCodes.Call, safe);
                replacement.labels.AddRange(code[i].labels);
                replacement.labels.AddRange(code[i + 1].labels);
                replacement.blocks.AddRange(code[i].blocks);
                replacement.blocks.AddRange(code[i + 1].blocks);
                code[i] = replacement;
                code.RemoveAt(i + 1);
                swapped++;
            }

            if (swapped == 0)
            {
                Log.LogDebug("Weblands: Pickable.RPC_Pick has no 'Player.m_localPlayer.GetZDOID()' pair to guard - already headless-safe on this build (or another copy of this patch got there first). Left untouched.");
            }
            else
            {
                Log.LogInfo($"Weblands: Pickable.RPC_Pick headless guard in place ({swapped} site(s)).");
            }
            return code;
        }
    }
}
