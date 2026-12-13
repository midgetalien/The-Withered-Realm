using System;
using System.Collections.Generic;
using System.Linq;
using Weblands.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Weblands.Features
{
    // Root Troll (#1), Phase 4a: a Weblands creature cloned at runtime from the vanilla Troll.
    //
    // The clone brings the Troll's AI, attacks, hitboxes, animator and clips, so no skeleton or animation ships with the mod.
    // 4a draws it with the vanilla Troll body under a Root-Troll tint (a placeholder that proves AI, combat, death, drops and spawning).
    // 4b swaps in our own skinned mesh from the bundle, weighted to bones with the Troll's bone NAMES (see SwapBodyMesh), as soon as
    // the bundle carries BundleBodyPath. Placement is YAML only (config/expand_world/expand_spawns_weblands.yaml): no spawn code here.
    internal sealed class RootTrollFeature : IWeblandsFeature
    {
        public string Name => "RootTroll";

        // Donors (vanilla prefab names).
        private const string DonorCreature = "Troll";
        private const string DonorRagdoll = "Troll_ragdoll";
        // The trophy the vanilla Troll actually drops (1.0.32). TrophyForestTroll also exists with the same name token, but its renderer
        // has no materials and nothing drops it, so it is not a usable donor.
        private const string DonorTrophy = "TrophyFrostTroll";

        // Tokens, following the mod's existing naming: creatures $enemy_<thing>_weblands, items $item_<thing>_weblands.
        private const string NameToken = "$enemy_roottroll_weblands";
        private const string TrophyNameToken = "$item_trophy_roottroll_weblands";
        private const string TrophyDescToken = "$item_trophy_roottroll_weblands_desc";

        // 4b: the skinned body (mesh + skin only, no armature animation, no Animator) inside weblands_assets.
        internal const string BundleBodyPath = "assets/weblands/prefabs/roottroll_body.prefab";
        // 4b: the trophy head (one static MeshRenderer, no collider).
        internal const string BundleTrophyPath = "assets/weblands/prefabs/trophyroottroll_weblands_model.prefab";
        // 4b: the trophy's inventory icon (Sprite, 256 px).
        internal const string BundleTrophyIcon = "assets/weblands/icons/trophyroottroll.png";

        // Renderer paths on the donor prefabs (Valheim 1.0.32): the Troll draws Visual/Body and Visual/Hair (root bone "Root",
        // LevelEffects.m_mainRender = Visual/Body); Troll_ragdoll draws troll_base_2/Body and troll_base_2/Hair (Ragdoll.m_mainModel =
        // troll_base_2/Body). Both fall back to a search by name if a game update moves them; the paths found are logged at startup.
        private static readonly string[] CreatureBodyPaths = { "Visual/Body" };
        private static readonly string[] CreatureHairPaths = { "Visual/Hair" };
        private static readonly string[] RagdollBodyPaths = { "troll_base_2/Body", "Body" };
        private static readonly string[] RagdollHairPaths = { "troll_base_2/Hair", "Hair" };

        // Drops (author, issue #1 / #26): a FIXED Duskwood amount per star, 8 / 12 / 16 at 0 / 1 / 2 stars, the donor's Coins entry
        // unchanged (its star multiplier included), the trophy at the donor's own chance, and no TrollHide. The per-star amounts are
        // a row in CreatureDropTable (CharacterDrop can only double per star); the Duskwood entry itself is registered at the 0-star
        // amount with its multiplier off.
        private static readonly int[] DuskwoodByStar = { 8, 12, 16 };
        private const string DonorCoins = "Coins";

        // Author's rules (#26): the defeat key of this creature, and the faction of every Weblands creature.
        private const string DefeatKey = "defeated_roottroll_weblands";
        private const Character.Faction WeblandsFaction = Character.Faction.MistlandsMonsters;
        // Used only if a game update removes the trophy from the donor's drop table: the 1.0.32 vanilla entry (chance 0.5, stars raise
        // the chance, not the amount).
        private const float TrophyChanceFallback = 0.5f;

        // True once RegisterIdentity has moved the clones' bones to our proportions (this session). ApplyVisuals reads it: our mesh
        // only goes on a skeleton that carries our proportions, and the bind-pose check then compares rotations only.
        private bool _reproportioned;

        // Bones the clips move in POSITION (1.0.32 clip probe, all 20 clips of troll_animator): Root (hip bob and crouch, an absolute
        // position every frame) and the face (eyes, brows, cheeks, lips). Their rest positions are never re-proportioned: the clips
        // would overwrite Root every frame, and the face poses are authored as absolute offsets from the vanilla head. Names the probe
        // did not list but that read as face bones (IsFaceBone) are kept too.
        private const string RootBoneName = "Root";
        private static readonly HashSet<string> PositionAnimatedBones = new HashSet<string>
        {
            RootBoneName, "LeftEye", "RightEye", "L.Brow", "R.Brow", "L.Cheek", "R.Cheek", "L.Ulip", "R.Ulip",
        };

        // How much of the vanilla clips' head turn the Root Troll keeps (1 = vanilla, 0 = none), applied by RootTrollProportions after
        // the Animator. Our model keeps the concept's hunch, so a full turn sweeps the face through the mane and hump, and no mesh or
        // weight change fixes that; a damped turn also suits a heavy, rooted creature. The owner's choice, PROVISIONAL 0.5 pending the
        // client film. Visual only for attacks (see RootTrollProportions); active only where re-proportioning applied.
        internal const float HeadTurnScale = 0.5f; // PROVISIONAL
        private const string HeadBoneName = "Head";

        // Consistency limits for our exported armature. PROVISIONAL.
        private const double RestRotationToleranceDeg = 0.05;   // our rest rotations must be the Troll's (the clips write absolute rotations)
        private const float MinLengthFactor = 0.25f;            // our bone length / vanilla bone length
        private const float MaxLengthFactor = 4.0f;
        // How much of the palm's growth the grip point follows: the vanilla grip is taken as the middle of the vanilla palm. PROVISIONAL.
        private const float PalmGripFraction = 0.5f;
        // The measured grip correction is meant to be small; a bigger one means our fist is shaped differently from the Troll's, so it
        // is reported and not applied. PROVISIONAL.
        private const float MaxGripCorrectionDeg = 25f;
        private const float MaxGripCorrectionMeters = 0.5f;
        private const float HipCrossCheckTolerance = 0.05f;     // metres; hip offset vs the leg-length estimate, a warning only

        // Set true to log the full hierarchy of the creature and ragdoll clones at startup (several hundred lines).
        private static readonly bool DebugDumpHierarchy = false;

        // 4a placeholder look: the donor material's own colour MULTIPLIED by this (sRGB, applied in linear), never a replaced _Color.
        // Leans the blue-grey vanilla Troll toward a dark plum (red and blue kept above green, overall dark). PROVISIONAL.
        private static readonly Color PlaceholderTint = new Color(0.60f, 0.38f, 0.68f);

        // Stars. Custom/Creature's _Hue/_Saturation/_Value turn this base green at 1 and 2 stars, even with hue 0 (filmed twice on
        // 2026-12-06), so the shader terms are switched OFF: every one of our star setups has hue 0, saturation 0, value 0, and the
        // per-level material LevelEffects caches is then identical to the base. The stars are expressed instead through the method that
        // proved itself at 0 stars, a _Color multiply (RootTrollStarColor below), on the per-level material copy, never on the base.
        //   0★ (level 1): the base colour (donor colour x PlaceholderTint).
        //   1★ (level 2): base x (0.85, 0.70, 0.95)   a deeper plum          PROVISIONAL
        //   2★ (level 3): base x (0.55, 0.40, 0.70)   near-black violet     PROVISIONAL
        // The factors multiply the _Color vector directly (no colour-space conversion). Scale, emission and enable-objects stay the donor's.
        internal static readonly Color[] StarColorFactors = // index 0 = 1★ (level 2), index 1 = 2★ (level 3)
        {
            new Color(0.85f, 0.70f, 0.95f, 1f), // PROVISIONAL 1★
            new Color(0.55f, 0.40f, 0.70f, 1f), // PROVISIONAL 2★
        };

        public void RegisterIdentity(RegistryContext ctx)
        {
            GameObject creature = ctx.CloneCreature(WeblandsIds.RootTroll, DonorCreature);
            GameObject ragdoll = ctx.ClonePrefab(WeblandsIds.RootTrollRagdoll, DonorRagdoll);
            GameObject trophy = ctx.CloneItem(WeblandsIds.TrophyRootTroll, DonorTrophy, TrophyNameToken, TrophyDescToken);

            // Character: CloneCreature keeps the donor's m_name ($enemy_troll), so our token is set here.
            Character character = creature.GetComponent<Character>();
            if (character == null)
                throw new InvalidOperationException($"{WeblandsIds.RootTroll}: donor {DonorCreature} has no Character on its root.");
            character.m_name = NameToken;
            character.m_boss = false;

            // Defeat key: set the way vanilla sets a creature's (Character.m_defeatSetGlobalKey: on death it is added to the killer's
            // unique keys and set as a world global key). The donor's ("KilledTroll") would unlock the vanilla troll raid, so ours is its
            // own key, 'defeated_roottroll_weblands' (the author, #26). It is never the vanilla troll key.
            ctx.Log.LogInfo($"[RootTroll] defeat key: '{DefeatKey}' (the donor's '{character.m_defeatSetGlobalKey}' is not used).");
            character.m_defeatSetGlobalKey = DefeatKey;

            // Faction: the author's rule for EVERY Weblands creature (#26), set explicitly and not left to the donor's ForestMonsters.
            // Different factions are enemies (BaseAI.IsEnemy), so a Root Troll now fights vanilla ForestMonsters it meets and not
            // Mistlands monsters.
            Character.Faction donorFaction = character.m_faction;
            character.m_faction = WeblandsFaction;
            ctx.Log.LogInfo($"[RootTroll] faction {character.m_faction} (the donor's {donorFaction}).");

            // Stats: PROVISIONAL, the vanilla Troll's own (health, damage, speeds, resistances and attacks come from the clone and
            // nothing in this mod changes them). The author has no targets and wants roughly Abomination strength, since the Weblands
            // sit next to the Swamp in progression: PROVISIONAL, tune toward Abomination (issue #1, answer 2).
            ctx.Log.LogInfo($"[RootTroll] health {character.m_health} (PROVISIONAL, the vanilla Troll's; tune toward Abomination).");

            // Trophy item.
            ItemDrop trophyDrop = trophy.GetComponent<ItemDrop>();
            if (trophyDrop != null)
                trophyDrop.m_itemData.m_shared.m_dlc = "";

            // Drops (generated on the owner, so every peer builds the same list).
            SetDrops(creature, trophy, ctx);

            ctx.AddTranslations("English", new Dictionary<string, string>
            {
                { "enemy_roottroll_weblands", "Root Troll" },
                { "item_trophy_roottroll_weblands", "Root Troll trophy" },
                // PROVISIONAL lore text (the author reviews lore).
                { "item_trophy_roottroll_weblands_desc", "A troll head grown through with dark roots. The bark still creaks when it is moved." },
            });

            // Star tints are data, not graphics: whoever owns the creature when it dies (a dedicated server too) reads hue/saturation/
            // value from its own LevelEffects and writes them to the ragdoll's ZDO, which every client then reads. So they are set here,
            // on every peer. New lists of new setups; the donor's are never edited.
            foreach (LevelEffects le in creature.GetComponentsInChildren<LevelEffects>(true))
            {
                ctx.Log.LogInfo("[RootTroll] donor star setups: " + DescribeSetups(le.m_levelSetups));
                le.m_levelSetups = TintedSetups(le.m_levelSetups);
            }
            foreach (LevelEffects le in ragdoll.GetComponentsInChildren<LevelEffects>(true))
                le.m_levelSetups = TintedSetups(le.m_levelSetups);

            // Death, LAST: if the donor's death effects ever change, this throws after the name, drops and translations are in place.
            // A NEW EffectList/array on the clone with the donor ragdoll entry pointing at our ragdoll; every entry is copied, so the
            // donor's array and its EffectData objects are never touched.
            character.m_deathEffects = ReplaceRagdoll(character.m_deathEffects, DonorRagdoll, ragdoll, ctx);

            // Proportions, after identity and in their own try/catch: the creature and its ragdoll are registered whatever happens
            // here, so a bad export costs the new proportions, never the prefab. This runs on EVERY peer, headless too: bone positions
            // decide attack origins (Attack.m_attackOriginJoint, e.g. a hand) and the hit sweep, so a server and its clients must
            // agree on them. The bundle loads headless; only drawing is skipped there.
            _reproportioned = false;
            try
            {
                _reproportioned = Reproportion(creature, ragdoll, ctx);
            }
            catch (Exception e)
            {
                ctx.Log.LogError($"[RootTroll] re-proportioning FAILED, the Root Troll keeps the vanilla Troll skeleton: {e.GetType().Name}: {e.Message}");
            }
        }

        public void ApplyVisuals(RegistryContext ctx)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                ctx.Log.LogInfo("[RootTroll] headless: visuals skipped (nothing is drawn on a dedicated server).");
                return;
            }

            GameObject creature = ctx.Get(WeblandsIds.RootTroll);
            GameObject ragdoll = ctx.Get(WeblandsIds.RootTrollRagdoll);
            if (creature == null || ragdoll == null)
                throw new InvalidOperationException("[RootTroll] identity stage did not register the creature or its ragdoll.");

            if (DebugDumpHierarchy)
            {
                Visuals.Dump("RootTroll (clone of Troll)", creature, ctx.Log);
                Visuals.Dump("RootTroll ragdoll (clone of Troll_ragdoll)", ragdoll, ctx.Log);
            }

            SkinnedMeshRenderer body = FindSmr(creature, CreatureBodyPaths, "Body", ctx, required: true);
            SkinnedMeshRenderer ragBody = FindSmr(ragdoll, RagdollBodyPaths, "Body", ctx, required: true);
            ctx.Log.LogInfo($"[RootTroll] body renderers: creature '{PathOf(creature.transform, body.transform)}', " +
                            $"ragdoll '{PathOf(ragdoll.transform, ragBody.transform)}'.");

            Material donorMat = body.sharedMaterials.Length > 0 ? body.sharedMaterials[0] : null;
            if (donorMat == null)
                throw new InvalidOperationException("[RootTroll] donor Visual/Body has no material in slot 0.");
            if (donorMat.shader == null || donorMat.shader.name != "Custom/Creature")
                ctx.Log.LogWarning($"[RootTroll] donor body material '{donorMat.name}' uses shader '{donorMat.shader?.name}', expected Custom/Creature.");

            SkinnedMeshRenderer bundleSmr = LoadBundleBody(ctx);
            if (bundleSmr != null && !_reproportioned)
            {
                // Our mesh is modelled on our proportions. On a vanilla-length skeleton the clips would bend it at the wrong joints,
                // so the whole 4b body waits for a skeleton that carries our proportions (the identity stage logged why it did not).
                ctx.Log.LogWarning("[RootTroll] the bundle has our body but the skeleton was not re-proportioned; the 4a placeholder look is kept.");
                bundleSmr = null;
            }
            Material mat;
            if (bundleSmr != null)
            {
                // 4b: our mesh. Validate BOTH bone maps before changing either renderer, so a bad bake leaves the donor look whole.
                // Order: the bind poses below are computed from the clones' bones as they are NOW, and the registry runs every
                // feature's identity stage (where Reproportion moved those bones) before any visuals stage, so they carry our lengths.
                Transform[] bodyBones = MapBones(bundleSmr, creature.transform.Find("Visual") ?? creature.transform, "creature");
                Transform[] ragBones = MapBones(bundleSmr, ragdoll.transform, "ragdoll");
                mat = CloneBodyMaterial(donorMat, bundleSmr.sharedMaterial, tint: false);
                SwapBodyMesh(body, bundleSmr, bodyBones, mat, "creature", ctx.Log, rotationsOnly: _reproportioned);
                SwapBodyMesh(ragBody, bundleSmr, ragBones, mat, "ragdoll", ctx.Log, rotationsOnly: _reproportioned);
                ctx.Log.LogInfo($"[RootTroll] 4b body mesh '{bundleSmr.sharedMesh.name}' ({bundleSmr.sharedMesh.vertexCount} verts, " +
                                $"{bundleSmr.bones.Length} bones) swapped onto the creature and the ragdoll; root bone lossyScale {body.rootBone.lossyScale}.");
            }
            else
            {
                // 4a: the vanilla body, tinted.
                mat = CloneBodyMaterial(donorMat, null, tint: true);
                SetSlot0(body, mat);
                SetSlot0(ragBody, mat);
                ctx.Log.LogInfo("[RootTroll] 4a placeholder: vanilla Troll body with the Root-Troll tint (no bundle body yet).");
            }

            // The 0★ look: the body material's own hue/saturation/value (the star setups keep them at 0) and its colour.
            ctx.Log.LogInfo($"[RootTroll] body material '{mat.name}': _Hue {Prop(mat, "_Hue")}, _Saturation {Prop(mat, "_Saturation")}, " +
                            $"_Value {Prop(mat, "_Value")}, _Color {(mat.HasProperty("_Color") ? mat.GetColor("_Color").ToString() : "n/a")}.");

            // Stars as a _Color multiply on each per-level material copy (client only; this stage does not run headless).
            RootTrollStarColor.Enable(mat, ctx.Log);

            // Hair off on both (renderer.enabled = false; never SetActive(false)).
            HideRenderer(creature, CreatureHairPaths, "Hair", ctx);
            HideRenderer(ragdoll, RagdollHairPaths, "Hair", ctx);

            // Stars tint slot 0 of m_mainRender only, and the ragdoll recolours m_mainModel: both point at the body.
            // (The star setups themselves are set in RegisterIdentity, on every peer.)
            foreach (LevelEffects le in creature.GetComponentsInChildren<LevelEffects>(true))
                le.m_mainRender = body;
            foreach (LevelEffects le in ragdoll.GetComponentsInChildren<LevelEffects>(true))
                le.m_mainRender = ragBody;
            Ragdoll rd = ragdoll.GetComponent<Ragdoll>();
            if (rd != null) rd.m_mainModel = ragBody;
            else ctx.Log.LogWarning("[RootTroll] ragdoll clone has no Ragdoll component on its root.");

            // 4b trophy: our head model (static mesh, no collider) over the cloned trophy, whose own collider and physics stay.
            // Until the bundle has it, the trophy keeps the vanilla Troll head (placeholder).
            if (ctx.Bundle != null && ctx.Bundle.Contains(BundleTrophyPath))
            {
                GameObject trophy = ctx.Get(WeblandsIds.TrophyRootTroll);
                GameObject model = ctx.LoadAsset<GameObject>(BundleTrophyPath);
                if (trophy != null && model != null)
                {
                    Visuals.HideRenderers(trophy);
                    GameObject visual = Visuals.AttachModel(trophy, model, trophy.transform.Find("attach") != null ? "attach" : null);
                    // The cloned trophy's own collider and Rigidbody stay in charge of physics.
                    foreach (Collider collider in visual.GetComponentsInChildren<Collider>(true))
                        collider.enabled = false;
                    ctx.Log.LogInfo("[RootTroll] 4b trophy model attached.");
                }
                Sprite icon = ctx.Bundle.Contains(BundleTrophyIcon) ? ctx.LoadAsset<Sprite>(BundleTrophyIcon) : null;
                if (trophy != null && icon != null)
                {
                    ctx.SetIcon(trophy, icon);
                    ctx.Log.LogInfo("[RootTroll] 4b trophy icon set.");
                }
                else
                    ctx.Log.LogWarning($"[RootTroll] trophy icon '{BundleTrophyIcon}' missing; donor icon kept.");
            }
        }

        // ---------------------------------------------------------------- re-proportioning (identity stage, every peer)

        // The clone keeps the Troll's animator and clips, which drive bones by NAME and write absolute local ROTATIONS. Every body
        // bone's POSITION is constant in every clip (1.0.32 clip probe), so the local positions (the bone lengths) can be ours while
        // every rotation stays vanilla: the clips then bend our longer or shorter limbs through the vanilla motion. Only localPosition
        // is ever written. The clips still KEY those constant positions (KeyProbe), so the new rest positions are set on the prefabs
        // (bind poses, ragdoll, the Animator's defaults) and re-applied after the Animator by RootTrollProportions.
        //
        // Fail closed: every check runs before anything is moved, on both clones; a failed check logs one ERROR and changes nothing.
        // Returns true when our proportions were applied.
        private static bool Reproportion(GameObject creature, GameObject ragdoll, RegistryContext ctx)
        {
            if (ctx.Bundle == null || !ctx.Bundle.Contains(BundleBodyPath))
            {
                ctx.Log.LogInfo($"[RootTroll] re-proportioning skipped: the bundle has no '{BundleBodyPath}' yet; the vanilla Troll skeleton is kept.");
                return false;
            }
            SkinnedMeshRenderer ours = LoadBundleBody(ctx);
            if (ours == null)
            {
                ctx.Log.LogInfo("[RootTroll] re-proportioning skipped: the body prefab did not load; the vanilla Troll skeleton is kept.");
                return false;
            }

            // Our armature: the parent of our "Root". The clones': the parent of their "Root" (creature Visual/Armature, ragdoll
            // troll_base_2/Armature.001). Our bones are the SMR's bones[] plus their parents up to the armature.
            Transform visual = creature.transform.Find("Visual") ?? creature.transform;
            Transform ourRoot = FindByName(ours.transform.root, RootBoneName);
            Transform cloneRoot = FindByName(visual, RootBoneName);
            Transform ragRoot = FindByName(ragdoll.transform, RootBoneName);
            if (ourRoot?.parent == null || cloneRoot?.parent == null || ragRoot?.parent == null)
                throw new InvalidOperationException($"no '{RootBoneName}' bone with a parent armature (ours {ourRoot != null}, creature {cloneRoot != null}, ragdoll {ragRoot != null}).");
            Transform ourArm = ourRoot.parent, cloneArm = cloneRoot.parent, ragArm = ragRoot.parent;
            SkinnedMeshRenderer cloneBody = FindSmr(creature, CreatureBodyPaths, "Body", ctx, required: true);

            var ourBones = new List<Transform>();
            var outside = new List<string>();
            foreach (Transform b in ours.bones)
            {
                Transform t = b;
                while (t != null && t != ourArm && !ourBones.Contains(t)) { ourBones.Add(t); t = t.parent; }
                if (t == null) outside.Add(b.name);
            }
            if (outside.Count > 0)
                return FailClosed(ctx, $"{outside.Count} bone(s) are not under our armature '{ourArm.name}': {Quote(outside)}");
            // Parents before children, so the log and the checks read top-down.
            ourBones.Sort((a, b) => Depth(a).CompareTo(Depth(b)));

            Dictionary<string, Transform> cloneByName = ByName(cloneArm), ragByName = ByName(ragArm);

            // Check 1: every one of our bones exists, by name, on the creature and on the ragdoll.
            var missing = ourBones.Where(b => !cloneByName.ContainsKey(b.name)).Select(b => "creature:" + b.name)
                .Concat(ourBones.Where(b => !ragByName.ContainsKey(b.name)).Select(b => "ragdoll:" + b.name)).ToList();
            if (missing.Count > 0)
                return FailClosed(ctx, $"{missing.Count} of our bone(s) have no same-named bone on the clone: {Quote(missing)}");

            // Check 2: our rest rotations are the Troll's. The clips write absolute rotations, so a bone turned at rest in our export
            // would make the mesh and the skeleton disagree. Our bones' scales must match too (a scaled parent
            // would change what a child's localPosition means). The creature is the reference; the ragdoll's rest pose is posed
            // (some rotations differ from the creature's), and rotations are never written there either.
            var turned = new List<string>();
            foreach (Transform b in ourBones)
            {
                double deg = AngleDeg(b.localRotation, cloneByName[b.name].localRotation);
                if (deg > RestRotationToleranceDeg) turned.Add($"{b.name} {deg:0.###}°");
                if ((b.localScale - cloneByName[b.name].localScale).sqrMagnitude > 1e-6f) turned.Add($"{b.name} scale {b.localScale} vs {cloneByName[b.name].localScale}");
            }
            if (turned.Count > 0)
                return FailClosed(ctx, $"{turned.Count} rest rotation/scale mismatch(es) against the Troll (tolerance {RestRotationToleranceDeg}°); " +
                                       $"the export is wrong: {string.Join(", ", turned)}");

            // Units: everything is compared in ARMATURE space. Our armature is mapped onto the clone's (ArmatureMap), so a bone's
            // localPosition means the same in both and is copied as is (k = 1), and our mesh rides along with our armature wherever its
            // own node sits (the bind poses use the same map, see SwapBodyMesh). Neither the mesh node's place nor its turn relative to
            // the armature has to match the donor's Body: the donor's Body sits 3.68 m above its armature origin, our export's at it.
            const float k = 1f;

            // New rest positions, and check 3: every length factor within limits.
            var moves = new List<KeyValuePair<string, Vector3>>();
            var outOfRange = new List<string>();
            int kept = 0;
            float minF = float.MaxValue, maxF = 0f; string minB = null, maxB = null;
            foreach (Transform b in ourBones)
            {
                if (PositionAnimatedBones.Contains(b.name) || IsFaceBone(b.name)) { kept++; continue; }
                Vector3 vanilla = cloneByName[b.name].localPosition;
                Vector3 target = b.localPosition * k;
                float f = vanilla.magnitude > 1e-7f ? target.magnitude / vanilla.magnitude : (target.magnitude > 1e-7f ? float.PositiveInfinity : 1f);
                if (f < MinLengthFactor || f > MaxLengthFactor) outOfRange.Add($"{b.name} x{f:0.###}");
                if (f < minF) { minF = f; minB = b.name; }
                if (f > maxF) { maxF = f; maxB = b.name; }
                // The ragdoll copies the creature's rest offsets (1.0.32: same numbers); if a game update ever changes that, the
                // same target would not mean the same bone there.
                Vector3 ragVanilla = ragByName[b.name].localPosition;
                if ((ragVanilla - vanilla).magnitude > Math.Max(1e-6f, vanilla.magnitude * 1e-3f))
                    outOfRange.Add($"{b.name} ragdoll rest {ragVanilla.ToString("F5")} != creature {vanilla.ToString("F5")}");
                moves.Add(new KeyValuePair<string, Vector3>(b.name, target));
            }
            if (outOfRange.Count > 0)
                return FailClosed(ctx, $"{outOfRange.Count} bone(s) out of the length factor range {MinLengthFactor}-{MaxLengthFactor} or inconsistent: {string.Join(", ", outOfRange)}");

            // Hip height. Root's clip position is absolute, in Armature space, so the clips put Root where the Troll's goes whatever our
            // legs. Our hips must sit where our Root rests relative to OUR armature: the shift is (our Root rest - the Troll's Root rest),
            // both in Armature-local units, carried into the Armature's parent space (the 130 scale and the armature's turn are in the
            // transforms) and added to the Armature's localPosition. The clips key the Armature's position too (constant, vanilla), so
            // RootTrollProportions re-applies it after the Animator like the bones. Both Roots rest at the ground on 1.0.32 and in our
            // export, so this is about 0.
            // (Until 2026-12-07 this was measured in the two MESH frames; the donor's Body node sits 3.68 m above its armature origin
            // and ours at it, so that compared two different origins and gave a false 3.68 m.)
            Vector3 deltaInArm = ourArm.InverseTransformPoint(ourRoot.position) - cloneArm.InverseTransformPoint(cloneRoot.position);
            Vector3 deltaWorld = cloneArm.TransformVector(deltaInArm);
            Vector3 cloneArmDelta = cloneArm.parent != null ? cloneArm.parent.InverseTransformVector(deltaWorld) : deltaWorld;
            Vector3 ragArmDelta = ragArm.parent != null ? ragArm.parent.InverseTransformVector(ragArm.TransformVector(deltaInArm)) : ragArm.TransformVector(deltaInArm);

            // Cross-check (a warning only), from the meshes: how high each Root rests above its own mesh's lowest point (the soles),
            // in the creature's Visual space. The hips should rise by (ours - the Troll's) for our soles to meet the ground where the
            // Troll's do. Joints are not used: our ankle joint sits higher above the sole than the Troll's, so ankle heights differ even
            // when the soles agree. Mesh bounds are the rest-pose box; the frames here are turned by multiples of 90°, so it is exact.
            float vanRootAboveSole = visual.InverseTransformPoint(cloneRoot.position).y - LowestY(visual, cloneBody.sharedMesh, cloneBody.transform.localToWorldMatrix);
            Matrix4x4 ourMeshToClone = ArmatureMap(ourArm, cloneArm) * ours.transform.localToWorldMatrix;
            float ourRootAboveSole = visual.InverseTransformPoint(cloneArm.TransformPoint(ourArm.InverseTransformPoint(ourRoot.position))).y
                                     - LowestY(visual, ours.sharedMesh, ourMeshToClone);
            float expectedRise = ourRootAboveSole - vanRootAboveSole;

            // Held items. VisEquipment hangs an item's "attach" object on m_rightHand / m_leftHand, the hand BONE itself (the wrist), at
            // localPosition zero with identity rotation, so the Troll's log sits where a vanilla fist closes. Our palm is longer (finger
            // bases about x1.95 from the wrist against x1.17 for the hand bone), so the grip point is moved along the hand by the growth
            // of half a palm (PalmGripFraction): the base. A small measured correction goes on top (MeasureGrip): the log keeps its
            // vanilla relation to the fist, so it runs through the closed fist and not across the knuckles. The item itself is never
            // edited: a new child of the hand bone becomes the attach joint.
            VisEquipment vis = creature.GetComponent<VisEquipment>();
            var targetByName = moves.ToDictionary(m => m.Key, m => m.Value);
            var gripShifts = new Dictionary<string, KeyValuePair<Vector3, Quaternion>>();
            if (vis != null)
                foreach (string side in new[] { "Right", "Left" })
                {
                    Transform handJoint = side == "Right" ? vis.m_rightHand : vis.m_leftHand;
                    if (handJoint == null || handJoint.name != side + "Hand" || !cloneByName.ContainsKey(handJoint.name)) continue;
                    Vector3 oldSum = Vector3.zero, newSum = Vector3.zero; int n = 0;
                    foreach (string f in new[] { "Index1", "Middle1", "Ring1" })
                    {
                        string bone = side + "Hand" + f;
                        if (!targetByName.TryGetValue(bone, out Vector3 nv) || !cloneByName.TryGetValue(bone, out Transform fb) || fb.parent != handJoint) continue;
                        oldSum += fb.localPosition; newSum += nv; n++;
                    }
                    if (n == 0) continue;
                    Vector3 basePos = PalmGripFraction * (newSum - oldSum) / n;
                    Quaternion rot = Quaternion.identity;
                    Vector3 pos = basePos;
                    try
                    {
                        if (MeasureGrip(side, handJoint, cloneByName, targetByName, cloneBody, ours, basePos, out Vector3 idealPos, out Quaternion idealRot, out string report))
                        {
                            float ang = Quaternion.Angle(Quaternion.identity, idealRot);
                            float off = (idealPos - basePos).magnitude * handJoint.lossyScale.y;
                            bool small = ang <= MaxGripCorrectionDeg && off <= MaxGripCorrectionMeters;
                            ctx.Log.LogInfo($"[RootTroll] {side.ToLowerInvariant()} grip measured: {report}; correction {ang:0.##}° and {off:0.###} m from the base " +
                                            (small ? "(applied)." : $"(NOT applied: over the {MaxGripCorrectionDeg}° / {MaxGripCorrectionMeters} m limit; our fist differs from the Troll's)."));
                            if (small) { pos = idealPos; rot = idealRot; }
                        }
                        else ctx.Log.LogWarning($"[RootTroll] {side.ToLowerInvariant()} grip: no measurement ({report}); the base grip is kept.");
                    }
                    catch (Exception e) { ctx.Log.LogWarning($"[RootTroll] {side.ToLowerInvariant()} grip measurement failed ({e.Message}); the base grip is kept."); }
                    gripShifts[side] = new KeyValuePair<Vector3, Quaternion>(pos, rot);
                }
            else
                ctx.Log.LogWarning("[RootTroll] no VisEquipment on the creature; held items keep the vanilla hand joint.");

            // Apply. Originals are kept so an exception half-way puts everything back (never half-applied).
            // The joint anchors are recomputed last: positions are undone on a failure, and nothing after the joints can throw.
            var undo = new List<KeyValuePair<Transform, Vector3>>();
            int rejoined;
            RootTrollProportions keeper = null;
            var grips = new List<GameObject>();
            Transform oldRightHand = vis != null ? vis.m_rightHand : null, oldLeftHand = vis != null ? vis.m_leftHand : null;
            try
            {
                foreach (var m in moves)
                {
                    foreach (Transform t in new[] { cloneByName[m.Key], ragByName[m.Key] })
                    {
                        undo.Add(new KeyValuePair<Transform, Vector3>(t, t.localPosition));
                        t.localPosition = m.Value;
                    }
                }
                undo.Add(new KeyValuePair<Transform, Vector3>(cloneArm, cloneArm.localPosition));
                cloneArm.localPosition += cloneArmDelta;
                undo.Add(new KeyValuePair<Transform, Vector3>(ragArm, ragArm.localPosition));
                ragArm.localPosition += ragArmDelta;
                // The clips key these positions every frame (at the vanilla value), so the creature also gets the LateUpdate
                // enforcer with the same targets, Armature included (see RootTrollProportions).
                keeper = visual.gameObject.AddComponent<RootTrollProportions>();
                keeper.m_bones = moves.Select(m => cloneByName[m.Key]).Concat(new[] { cloneArm }).ToArray();
                keeper.m_localPositions = moves.Select(m => m.Value).Concat(new[] { cloneArm.localPosition }).ToArray();
                // Head damping: the rest rotation is read here from the clone's Head, which is still the vanilla rest rotation
                // (nothing above writes a rotation).
                if (cloneByName.TryGetValue(HeadBoneName, out Transform head))
                {
                    keeper.m_head = head;
                    keeper.m_headRest = head.localRotation;
                    keeper.m_headTurnScale = HeadTurnScale;
                }
                else
                    ctx.Log.LogWarning($"[RootTroll] no '{HeadBoneName}' bone on the creature; head turns are not damped.");
                rejoined = ReanchorJoints(ragdoll, ctx);
                foreach (var g in gripShifts)
                {
                    Transform hand = g.Key == "Right" ? vis.m_rightHand : vis.m_leftHand;
                    var grip = new GameObject(hand.name + "_grip");
                    grips.Add(grip);
                    grip.transform.SetParent(hand, false);
                    grip.transform.localPosition = g.Value.Key;
                    grip.transform.localRotation = g.Value.Value;
                    if (g.Key == "Right") vis.m_rightHand = grip.transform; else vis.m_leftHand = grip.transform;
                    ctx.Log.LogInfo($"[RootTroll] {g.Key.ToLowerInvariant()} grip: attach joint moved from the '{hand.name}' origin (0,0,0) to " +
                                    $"{g.Value.Key.ToString("F5")} in its frame ({(g.Value.Key * hand.lossyScale.y).magnitude:0.###} m from the wrist), rotated " +
                                    $"{Quaternion.Angle(Quaternion.identity, g.Value.Value):0.##}° (PROVISIONAL).");
                }
            }
            catch
            {
                foreach (GameObject grip in grips) Object.DestroyImmediate(grip);
                if (vis != null) { vis.m_rightHand = oldRightHand; vis.m_leftHand = oldLeftHand; }
                for (int i = undo.Count - 1; i >= 0; i--) undo[i].Key.localPosition = undo[i].Value;
                if (keeper != null) Object.DestroyImmediate(keeper);
                throw;
            }

            ctx.Log.LogInfo($"[RootTroll] re-proportioned: {moves.Count} bone(s) changed on the creature and the ragdoll ({kept} of our " +
                            $"{ourBones.Count} kept vanilla: Root and face); length factor largest x{maxF:0.###} ({maxB}), smallest x{minF:0.###} " +
                            $"({minB}); unit scale {k:0.#####}; {rejoined} ragdoll joint anchor(s) recomputed; head turns kept at " +
                            $"x{(keeper.m_head != null ? keeper.m_headTurnScale : 1f):0.##} (PROVISIONAL).");
            ctx.Log.LogInfo($"[RootTroll] hip offset: Armature += {cloneArmDelta.ToString("F4")} (creature, Visual space; " +
                            $"{deltaWorld.magnitude:0.###} m), ragdoll Armature += {ragArmDelta.ToString("F5")} (its parent space).");
            float hipUp = visual.InverseTransformVector(deltaWorld).y;
            if (float.IsNaN(expectedRise))
                ctx.Log.LogWarning("[RootTroll] hip cross-check NOT ASSESSED: a mesh has no bounds.");
            else if (Math.Abs(expectedRise - hipUp) > HipCrossCheckTolerance)
                ctx.Log.LogWarning($"[RootTroll] hip cross-check: the hips rise {hipUp:0.###} m but the meshes say {expectedRise:0.###} m " +
                                   $"(Root above the soles: ours {ourRootAboveSole:0.###} m, the Troll's {vanRootAboveSole:0.###} m; tolerance " +
                                   $"{HipCrossCheckTolerance} m): the feet will float or sink by about {hipUp - expectedRise:0.###} m.");
            else
                ctx.Log.LogInfo($"[RootTroll] hip cross-check PASS: hips rise {hipUp:0.###} m, the meshes say {expectedRise:0.###} m " +
                                $"(Root above the soles: ours {ourRootAboveSole:0.###} m, the Troll's {vanRootAboveSole:0.###} m).");
            return true;
        }

        private static bool FailClosed(RegistryContext ctx, string why)
        {
            ctx.Log.LogError($"[RootTroll] re-proportioning skipped, nothing changed (vanilla Troll skeleton kept): {why}");
            return false;
        }

        // Ragdoll joints. Each CharacterJoint stores its anchor in its OWN body's local space (on this rig the bone origin) and, with
        // autoConfigureConnectedAnchor on (Unity's default), PhysX derives the connected anchor from the two bodies' positions when
        // the joint is created, i.e. when the ragdoll is instantiated from this prefab. Moving the bones in the prefab before that is
        // therefore safe for those joints. On 1.0.32 all 10 CharacterJoints of Troll_ragdoll are auto-configured with anchor (0,0,0)
        // (KeyProbe, 2026-12-07), so nothing is recomputed today. A joint with auto-configure OFF keeps a stored connected anchor that would now point at
        // the vanilla length; it is recomputed here from the moved bones, but only when the vanilla value matched the vanilla
        // positions in the first place (otherwise its offset is deliberate and is left alone). Collider sizes (capsules on the limbs)
        // stay vanilla: the ragdoll's physics shape is the Troll's, only its joint positions are ours.
        private static int ReanchorJoints(GameObject ragdoll, RegistryContext ctx)
        {
            int recomputed = 0, auto = 0, left = 0;
            foreach (Joint j in ragdoll.GetComponentsInChildren<Joint>(true))
            {
                if (j.connectedBody == null) continue;
                if (j.autoConfigureConnectedAnchor) { auto++; continue; }
                // The stored value was valid for the vanilla rest pose if it equals the anchor seen from the connected body; that
                // relation is checked on the parent-child offset, which is the only thing that moved.
                Vector3 now = j.connectedBody.transform.InverseTransformPoint(j.transform.TransformPoint(j.anchor));
                Vector3 stored = j.connectedAnchor;
                if (j.transform.parent == j.connectedBody.transform && j.anchor == Vector3.zero)
                {
                    j.connectedAnchor = now;
                    recomputed++;
                }
                else
                {
                    left++;
                    ctx.Log.LogWarning($"[RootTroll] ragdoll joint '{j.name}' -> '{j.connectedBody.name}' has a stored connected anchor " +
                                       $"{stored.ToString("F5")} that is not a plain parent link; left as is.");
                }
            }
            if (recomputed + auto + left > 0)
                ctx.Log.LogInfo($"[RootTroll] ragdoll joints: {auto} auto-configured (re-derived at spawn), {recomputed} recomputed, {left} left.");
            return recomputed;
        }

        // The hand's finger-base frame, in the hand bone's local frame: x along the knuckle line (Index1 -> Ring1), y from the wrist toward
        // the knuckles, z = x cross y (the palm normal up to sign, the same on both skeletons). Null if a finger base is missing.
        private static bool FistBasis(Func<string, Vector3?> fingerBase, string side, out Vector3 x, out Vector3 y, out Vector3 z)
        {
            x = y = z = Vector3.zero;
            Vector3? i1 = fingerBase(side + "HandIndex1"), m1 = fingerBase(side + "HandMiddle1"), r1 = fingerBase(side + "HandRing1");
            if (i1 == null || m1 == null || r1 == null) return false;
            x = (r1.Value - i1.Value).normalized;
            Vector3 centroid = (i1.Value + m1.Value + r1.Value) / 3f;
            y = (centroid - Vector3.Dot(centroid, x) * x).normalized;
            z = Vector3.Cross(x, y);
            return x.sqrMagnitude > 0.5f && y.sqrMagnitude > 0.5f;
        }

        private static Quaternion BasisRotation(Vector3 x, Vector3 y, Vector3 z) => Quaternion.LookRotation(z, y);

        // Where the hand and finger vertices of a mesh sit, in the hand bone's local frame and the finger-base basis: the centre of the
        // 5%-95% box on each axis (a rough fist centre; thumbs and strays trimmed) and the box size. Needs a readable mesh with weights
        // and bind poses; null otherwise. Bind poses map the mesh to a bone's local space, so the hand's own pose gives hand coordinates
        // whatever the vertex's own bone; no bone position enters.
        private static bool FistFromMesh(SkinnedMeshRenderer smr, string side, Vector3 x, Vector3 y, Vector3 z, out Vector3 center, out Vector3 size, out int count)
        {
            center = size = Vector3.zero; count = 0;
            Mesh mesh = smr.sharedMesh;
            if (mesh == null || !mesh.isReadable) return false;
            Transform[] bones = smr.bones;
            Matrix4x4[] poses = mesh.bindposes;
            if (bones == null || poses == null || poses.Length != bones.Length) return false;
            int hand = Array.FindIndex(bones, b => b != null && b.name == side + "Hand");
            if (hand < 0) return false;
            var inSet = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                string n = bones[i] != null ? bones[i].name : "";
                inSet[i] = n.StartsWith(side + "Hand", StringComparison.Ordinal) && !n.Contains("Thumb");
            }
            Vector3[] verts = mesh.vertices;
            BoneWeight[] w = mesh.boneWeights;
            if (w.Length != verts.Length) return false;
            var a = new List<float>(); var b2 = new List<float>(); var c = new List<float>();
            for (int v = 0; v < verts.Length; v++)
            {
                if (w[v].weight0 < 0.5f || !inSet[w[v].boneIndex0]) continue;
                Vector3 p = poses[hand].MultiplyPoint3x4(verts[v]);
                a.Add(Vector3.Dot(p, x)); b2.Add(Vector3.Dot(p, y)); c.Add(Vector3.Dot(p, z));
            }
            count = a.Count;
            if (count < 20) return false;
            Vector2 ra = Trimmed(a), rb = Trimmed(b2), rc = Trimmed(c);
            center = x * (ra.x + ra.y) * 0.5f + y * (rb.x + rb.y) * 0.5f + z * (rc.x + rc.y) * 0.5f;
            size = new Vector3(ra.y - ra.x, rb.y - rb.x, rc.y - rc.x);
            return true;
        }

        private static Vector2 Trimmed(List<float> v)
        {
            v.Sort();
            return new Vector2(v[(int)(v.Count * 0.05f)], v[Math.Min(v.Count - 1, (int)(v.Count * 0.95f))]);
        }

        // The log keeps the relation to our fist that it has to the vanilla fist. The fist frame F = (centre, finger-base basis) is
        // measured on the vanilla body (from its hand and finger vertices when readable, else the middle of wrist and knuckles) and on
        // our mesh the same way; the log's frame is the hand's (identity at the wrist), so in our hand it sits at F_ours * F_vanilla^-1:
        // rotation = basis_ours * basis_vanilla^-1, position = centre_ours - rotation * centre_vanilla. Returns false (reason in
        // 'report') when a measurement is missing. 'basePos' is only used to report; the caller decides whether the correction is small.
        private static bool MeasureGrip(string side, Transform hand, Dictionary<string, Transform> cloneByName, Dictionary<string, Vector3> targetByName,
                                        SkinnedMeshRenderer cloneBody, SkinnedMeshRenderer ours, Vector3 basePos,
                                        out Vector3 pos, out Quaternion rot, out string report)
        {
            pos = basePos; rot = Quaternion.identity; report = "";
            Func<string, Vector3?> vanillaBase = n => cloneByName.TryGetValue(n, out Transform t) && t.parent == hand ? t.localPosition : (Vector3?)null;
            Func<string, Vector3?> ourBase = n => targetByName.TryGetValue(n, out Vector3 v) ? v : (Vector3?)null;
            if (!FistBasis(vanillaBase, side, out Vector3 xv, out Vector3 yv, out Vector3 zv) || !FistBasis(ourBase, side, out Vector3 xo, out Vector3 yo, out Vector3 zo))
            { report = "a finger base bone is missing"; return false; }

            // Knuckle line direction, the hand frame's own: angle between ours and the vanilla.
            float knuckleDeg = Vector3.Angle(xv, xo);
            Vector3 cv, co, sv = Vector3.zero, so = Vector3.zero; string source;
            bool fromMesh = FistFromMesh(cloneBody, side, xv, yv, zv, out cv, out sv, out int nv) & FistFromMesh(ours, side, xo, yo, zo, out co, out so, out int no);
            if (!fromMesh)
            {
                // Bones only: the middle of the wrist and the knuckle centroid on each side.
                cv = 0.5f * (vanillaBase(side + "HandIndex1").Value + vanillaBase(side + "HandMiddle1").Value + vanillaBase(side + "HandRing1").Value) / 3f * 1f;
                co = 0.5f * (ourBase(side + "HandIndex1").Value + ourBase(side + "HandMiddle1").Value + ourBase(side + "HandRing1").Value) / 3f * 1f;
                source = "bones only (a body mesh was unreadable)";
            }
            else source = $"hand/finger vertices ({nv} vanilla, {no} ours)";

            rot = BasisRotation(xo, yo, zo) * Quaternion.Inverse(BasisRotation(xv, yv, zv));
            pos = co - rot * cv;
            float s = hand.lossyScale.y;
            report = $"{source}; knuckle line turned {knuckleDeg:0.##}°; fist centre vanilla {(cv * s).ToString("F3")} m, ours {(co * s).ToString("F3")} m" +
                     (fromMesh ? $"; fist box vanilla {(sv * s).ToString("F2")} m, ours {(so * s).ToString("F2")} m (x{so.x / sv.x:0.##} knuckle, x{so.y / sv.y:0.##} length, x{so.z / sv.z:0.##} depth)" : "");
            return true;
        }

        // The lowest point of a mesh's rest-pose bounds in 'space' (the creature's Visual), given the mesh's frame in world. NaN if empty.
        private static float LowestY(Transform space, Mesh mesh, Matrix4x4 meshToWorld)
        {
            if (mesh == null) return float.NaN;
            Bounds b = mesh.bounds;
            if (b.size == Vector3.zero) return float.NaN;
            float low = float.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                low = Math.Min(low, space.InverseTransformPoint(meshToWorld.MultiplyPoint3x4(c)).y);
            }
            return low;
        }

        // Maps our bundle prefab's world onto a clone's world through the two armatures: a point at some place relative to OUR armature
        // lands at the same Armature-local place relative to the clone's. Bone local positions are already in these shared units
        // (k = 1 in Reproportion), so our mesh and our skeleton stay together whatever our mesh node's place and turn.
        private static Matrix4x4 ArmatureMap(Transform ourArm, Transform cloneArm) => cloneArm.localToWorldMatrix * ourArm.worldToLocalMatrix;

        private static bool IsFaceBone(string name)
        {
            string n = name.ToLowerInvariant();
            return n.Contains("eye") || n.Contains("brow") || n.Contains("cheek") || n.Contains("lip");
        }

        // Angle between two rotations in degrees, in double precision. Quaternion.Angle returns 0 below about 0.16° (it treats a
        // dot product within 1e-6 of 1 as equal), which is coarser than the 0.05° this check needs.
        private static double AngleDeg(Quaternion a, Quaternion b)
        {
            double dot = Math.Abs((double)a.x * b.x + (double)a.y * b.y + (double)a.z * b.z + (double)a.w * b.w);
            double na = Math.Sqrt((double)a.x * a.x + (double)a.y * a.y + (double)a.z * a.z + (double)a.w * a.w);
            double nb = Math.Sqrt((double)b.x * b.x + (double)b.y * b.y + (double)b.z * b.z + (double)b.w * b.w);
            double c = Math.Min(1.0, dot / (na * nb));
            // 2*atan2(|sin|, cos) is accurate near 0, where acos is not.
            return 2.0 * Math.Atan2(Math.Sqrt(Math.Max(0.0, 1.0 - c * c)), c) * 180.0 / Math.PI;
        }

        private static Transform FindByName(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        private static Dictionary<string, Transform> ByName(Transform root)
        {
            var d = new Dictionary<string, Transform>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (!d.ContainsKey(t.name)) d[t.name] = t;
            return d;
        }

        private static int Depth(Transform t)
        {
            int d = 0;
            for (; t != null; t = t.parent) d++;
            return d;
        }

        private static string Quote(IEnumerable<string> names) => string.Join(", ", names.Select(n => "'" + n + "'"));

        // ---------------------------------------------------------------- identity helpers

        private static EffectList ReplaceRagdoll(EffectList source, string donorRagdoll, GameObject ours, RegistryContext ctx)
        {
            EffectList.EffectData[] src = source?.m_effectPrefabs ?? Array.Empty<EffectList.EffectData>();
            var copy = new EffectList.EffectData[src.Length];
            int replaced = 0;
            for (int i = 0; i < src.Length; i++)
            {
                copy[i] = CopyEffect(src[i]);
                if (copy[i] != null && copy[i].m_prefab != null && copy[i].m_prefab.name == donorRagdoll)
                {
                    copy[i].m_prefab = ours;
                    replaced++;
                }
            }
            if (replaced == 0)
                throw new InvalidOperationException($"[RootTroll] no '{donorRagdoll}' entry in the donor's m_deathEffects " +
                                                    $"({string.Join(", ", src.Select(e => e?.m_prefab != null ? e.m_prefab.name : "null"))}).");
            ctx.Log.LogInfo($"[RootTroll] death effects: {replaced} ragdoll entry replaced of {src.Length}.");
            return new EffectList { m_effectPrefabs = copy };
        }

        private static EffectList.EffectData CopyEffect(EffectList.EffectData e)
        {
            if (e == null) return null;
            return new EffectList.EffectData
            {
                m_prefab = e.m_prefab,
                m_enabled = e.m_enabled,
                m_variant = e.m_variant,
                m_attach = e.m_attach,
                m_follow = e.m_follow,
                m_inheritParentRotation = e.m_inheritParentRotation,
                m_inheritParentScale = e.m_inheritParentScale,
                m_multiplyParentVisualScale = e.m_multiplyParentVisualScale,
                m_randomRotation = e.m_randomRotation,
                m_scale = e.m_scale,
                m_childTransform = e.m_childTransform,
            };
        }

        private static void SetDrops(GameObject creature, GameObject trophy, RegistryContext ctx)
        {
            CharacterDrop cd = creature.GetComponent<CharacterDrop>();
            if (cd == null) cd = creature.AddComponent<CharacterDrop>();

            // The donor's trophy chance, read from the donor's own table so it stays vanilla-like across game updates.
            CharacterDrop.Drop donorTrophy = cd.m_drops?.FirstOrDefault(d => d?.m_prefab != null && d.m_prefab.name == DonorTrophy);
            if (donorTrophy == null)
                ctx.Log.LogWarning($"[RootTroll] donor has no {DonorTrophy} drop; trophy chance falls back to {TrophyChanceFallback}.");
            ctx.Log.LogInfo("[RootTroll] donor drops: " + DescribeDrops(cd.m_drops));

            var drops = new List<CharacterDrop.Drop>();

            GameObject duskwood = ctx.Get(WeblandsIds.Duskwood);
            if (duskwood != null)
            {
                drops.Add(new CharacterDrop.Drop
                {
                    m_prefab = duskwood,
                    // The 0-star amount, flat (the author's 8; the range is gone). The upper bound is exclusive: +1 makes 8 exact.
                    m_amountMin = DuskwoodByStar[0],
                    m_amountMax = DuskwoodByStar[0] + 1,
                    m_chance = 1f,
                    // No per-star doubling (the author: "excessive at two stars"): CreatureDropTable sets 12 and 16 for 1 and 2 stars.
                    m_levelMultiplier = false,
                    // Same as Duskwood from the trees (DuskwoodTrees): the world's resource-rate setting does not scale it.
                    m_dontScale = true,
                });
            }
            else
            {
                ctx.Log.LogError($"[RootTroll] {WeblandsIds.Duskwood} is not registered yet; the Root Troll drops no Duskwood.");
            }

            // Coins: the donor's entry exactly as it is (amount, chance, world scaling and its per-star multiplier), copied into a new Drop.
            CharacterDrop.Drop donorCoins = cd.m_drops?.FirstOrDefault(d => d?.m_prefab != null && d.m_prefab.name == DonorCoins);
            if (donorCoins != null)
                drops.Add(new CharacterDrop.Drop
                {
                    m_prefab = donorCoins.m_prefab,
                    m_amountMin = donorCoins.m_amountMin,
                    m_amountMax = donorCoins.m_amountMax,
                    m_chance = donorCoins.m_chance,
                    m_onePerPlayer = donorCoins.m_onePerPlayer,
                    m_levelMultiplier = donorCoins.m_levelMultiplier,
                    m_levelMultiplierNotAmount = donorCoins.m_levelMultiplierNotAmount,
                    m_dontScale = donorCoins.m_dontScale,
                });
            else
                ctx.Log.LogWarning($"[RootTroll] donor has no {DonorCoins} drop; the Root Troll drops no coins.");

            // The trophy behaves exactly like the donor's (amount, chance, star and world scaling); PROVISIONAL.
            drops.Add(donorTrophy != null
                ? new CharacterDrop.Drop
                {
                    m_prefab = trophy,
                    m_amountMin = donorTrophy.m_amountMin,
                    m_amountMax = donorTrophy.m_amountMax,
                    m_chance = donorTrophy.m_chance,
                    m_onePerPlayer = donorTrophy.m_onePerPlayer,
                    m_levelMultiplier = donorTrophy.m_levelMultiplier,
                    m_levelMultiplierNotAmount = donorTrophy.m_levelMultiplierNotAmount,
                    m_dontScale = donorTrophy.m_dontScale,
                }
                : new CharacterDrop.Drop
                {
                    m_prefab = trophy,
                    m_amountMin = 1,
                    m_amountMax = 1,
                    m_chance = TrophyChanceFallback,
                    m_levelMultiplier = true,
                    m_levelMultiplierNotAmount = true,
                });

            // Left out on purpose: the vanilla Troll's TrollHide (the author, #26). The donor table is logged above.
            cd.m_drops = drops; // a new list: the donor's list is never edited
            ctx.Log.LogInfo("[RootTroll] drops: " + DescribeDrops(drops));
            // The per-star Duskwood amounts (every peer, since drops are generated on the owner). Logs its own table line.
            CreatureDropTable.Register(ctx.Log, WeblandsIds.RootTroll, WeblandsIds.Duskwood, DuskwoodByStar);
        }

        private static string DescribeDrops(List<CharacterDrop.Drop> drops)
        {
            if (drops == null || drops.Count == 0) return "(none)";
            return string.Join(", ", drops.Select(d =>
                $"{(d?.m_prefab != null ? d.m_prefab.name : "null")} {d?.m_amountMin}-{(d == null ? 0 : Math.Max(d.m_amountMin, d.m_amountMax - 1))} " +
                $"@{d?.m_chance:0.###}{(d != null && d.m_levelMultiplier ? " x2/star" : "")}{(d != null && d.m_dontScale ? " dontScale" : "")}" +
                $"{(d != null && d.m_onePerPlayer ? " onePerPlayer" : "")}"));
        }

        private static string DescribeSetups(List<LevelEffects.LevelSetup> setups)
        {
            if (setups == null || setups.Count == 0) return "(none)";
            return string.Join(", ", setups.Select((x, i) =>
                $"{i + 1}★ scale {x?.m_scale:0.###} hue {x?.m_hue:0.###} sat {x?.m_saturation:0.###} value {x?.m_value:0.###}"));
        }

        // ---------------------------------------------------------------- visuals helpers

        private static List<LevelEffects.LevelSetup> TintedSetups(List<LevelEffects.LevelSetup> donor)
        {
            var result = new List<LevelEffects.LevelSetup>();
            int count = Math.Max(donor?.Count ?? 0, StarColorFactors.Length);
            for (int i = 0; i < count; i++)
            {
                LevelEffects.LevelSetup d = donor != null && i < donor.Count ? donor[i] : null;
                var s = new LevelEffects.LevelSetup
                {
                    m_scale = d?.m_scale ?? 1f,
                    m_hue = 0f,          // shader terms off: the stars are a _Color multiply (see StarColorFactors)
                    m_saturation = 0f,
                    m_value = 0f,
                    m_setEmissiveColor = d?.m_setEmissiveColor ?? false,
                    m_emissiveColor = d?.m_emissiveColor ?? Color.white,
                    m_enableObject = d?.m_enableObject,
                };
                result.Add(s);
            }
            return result;
        }

        // A new material cloned from the donor's own body material (Custom/Creature cannot be Shader.Find-ed, and Standard gets no
        // Valheim ambient). Same resets as Visuals.CloneDonorMaterial, taken from Visual/Body slot 0 rather than "first by shader",
        // so Hair's material can never be picked.
        private static Material CloneBodyMaterial(Material donor, Material bundleMat, bool tint)
        {
            var mat = new Material(donor) { name = "RootTroll_Weblands_body" };
            if (mat.HasProperty("_MainTex_ST")) mat.SetVector("_MainTex_ST", new Vector4(1f, 1f, 0f, 0f));
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            mat.DisableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;

            if (bundleMat != null)
            {
                // 4b: our albedo/normal on the donor's shader and properties.
                if (bundleMat.HasProperty("_MainTex") && bundleMat.GetTexture("_MainTex") != null)
                    mat.SetTexture("_MainTex", bundleMat.GetTexture("_MainTex"));
                if (bundleMat.HasProperty("_BumpMap") && bundleMat.GetTexture("_BumpMap") != null)
                    mat.SetTexture("_BumpMap", bundleMat.GetTexture("_BumpMap"));
            }
            if (tint && mat.HasProperty("_Color"))
            {
                Vector4 own = mat.GetVector("_Color");
                Color lin = PlaceholderTint.linear;
                mat.SetVector("_Color", new Vector4(own.x * lin.r, own.y * lin.g, own.z * lin.b, own.w));
            }
            return mat;
        }

        private static string Prop(Material m, string name) => m.HasProperty(name) ? m.GetFloat(name).ToString("0.###") : "n/a";

        private static void SetSlot0(Renderer r, Material mat)
        {
            Material[] mats = r.sharedMaterials;                  // a copy of the array
            if (mats.Length == 0) mats = new Material[1];
            mats[0] = mat;
            r.sharedMaterials = mats;
        }

        private static SkinnedMeshRenderer LoadBundleBody(RegistryContext ctx)
        {
            if (ctx.Bundle == null || !ctx.Bundle.Contains(BundleBodyPath)) return null;
            GameObject prefab = ctx.LoadAsset<GameObject>(BundleBodyPath);
            if (prefab == null) return null;

            // The prefab is only READ (mesh, bone names, material); it is never instantiated, so an Animator on it never reaches the
            // creature (ZSyncAnimation grabs the first Animator it finds). Still reported, so it is stripped at import.
            foreach (Behaviour b in prefab.GetComponentsInChildren<Behaviour>(true))
                if (b != null && b.GetType().Name == "Animator")
                    ctx.Log.LogWarning($"[RootTroll] {BundleBodyPath} carries an Animator on '{b.name}'; strip it at import (it is not used).");

            Renderer[] renderers = prefab.GetComponentsInChildren<Renderer>(true);
            SkinnedMeshRenderer[] smrs = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (smrs.Length != 1 || renderers.Length != 1)
                throw new InvalidOperationException($"[RootTroll] {BundleBodyPath} must hold exactly one renderer, a SkinnedMeshRenderer; " +
                                                    $"found {renderers.Length} renderer(s): {string.Join(", ", renderers.Select(r => r.name + ":" + r.GetType().Name))}.");
            SkinnedMeshRenderer smr = smrs[0];
            if (smr.sharedMesh == null) throw new InvalidOperationException($"[RootTroll] {BundleBodyPath}: SkinnedMeshRenderer has no mesh.");
            // The bind poses are written onto a runtime copy, which needs a CPU-readable mesh (Read/Write enabled at import).
            if (!smr.sharedMesh.isReadable)
                throw new InvalidOperationException($"[RootTroll] {BundleBodyPath}: mesh '{smr.sharedMesh.name}' is not readable; enable Read/Write at import.");
            if (smr.bones == null || smr.bones.Length == 0 || smr.bones.Any(b => b == null))
                throw new InvalidOperationException($"[RootTroll] {BundleBodyPath}: SkinnedMeshRenderer has no bones, or a null bone.");
            if (smr.rootBone == null) throw new InvalidOperationException($"[RootTroll] {BundleBodyPath}: SkinnedMeshRenderer has no root bone.");
            return smr;
        }

        // Our bones[] in the bundle SMR's order, each resolved by NAME among the target's own transforms. Throws listing every miss.
        private static Transform[] MapBones(SkinnedMeshRenderer bundleSmr, Transform searchRoot, string label)
        {
            var byName = new Dictionary<string, Transform>();
            foreach (Transform t in searchRoot.GetComponentsInChildren<Transform>(true))
                if (!byName.ContainsKey(t.name)) byName[t.name] = t;

            var result = new Transform[bundleSmr.bones.Length];
            var missing = new List<string>();
            for (int i = 0; i < result.Length; i++)
            {
                string n = bundleSmr.bones[i].name;
                if (!byName.TryGetValue(n, out result[i])) missing.Add(n);
            }
            if (!byName.ContainsKey(bundleSmr.rootBone.name)) missing.Add(bundleSmr.rootBone.name + " (root bone)");
            if (missing.Count > 0)
                throw new InvalidOperationException($"[RootTroll] {label}: {missing.Count} of {result.Length} bundle bone(s) have no same-named transform " +
                                                    $"under '{searchRoot.name}' (unknown bone names: {string.Join(", ", missing.Select(m => "'" + m + "'"))}). " +
                                                    "Every bone of the body mesh, including each rigid plate's bone, must be an existing Troll bone; " +
                                                    "check for exporter prefixes or suffixes such as 'Armature|' or '.001'.");
            return result;
        }

        // The CreatureBody pattern: keep the donor SMR (LevelEffects.m_mainRender / Ragdoll.m_mainModel point at it), change only what it draws.
        // The bundle mesh is authored in the renderer's rest-pose frame; its imported bind poses (from our own armature) are not used.
        // The bind poses are computed here from the clone's OWN bones, in the clone prefab's rest pose before any animation, so the
        // armature's scale and any bind/rest turn on the donor rig cancel out. They go on a runtime COPY of the mesh, one per renderer;
        // the bundle asset is never modified.
        private static void SwapBodyMesh(SkinnedMeshRenderer target, SkinnedMeshRenderer bundleSmr, Transform[] bones, Material mat,
                                         string label, BepInEx.Logging.ManualLogSource log, bool rotationsOnly)
        {
            string rootName = bundleSmr.rootBone.name;
            Transform root = bones.FirstOrDefault(b => b.name == rootName)
                             ?? target.transform.root.GetComponentsInChildren<Transform>(true).First(t => t.name == rootName);

            Mesh source = bundleSmr.sharedMesh;
            var bindposes = new Matrix4x4[bones.Length];
            // Where our mesh sits on this clone: carried from OUR armature onto the clone's (ArmatureMap), the same map the bone
            // positions use, so mesh and skeleton agree whatever our mesh node's place and turn. The donor renderer's own frame is
            // NOT used: its node sits 3.68 m above the armature origin and ours at it, so our mesh would float by that much.
            Transform ourRoot = bundleSmr.transform.root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == rootName);
            Matrix4x4 meshToWorld = ourRoot != null && ourRoot.parent != null && root.parent != null
                ? ArmatureMap(ourRoot.parent, root.parent) * bundleSmr.transform.localToWorldMatrix
                : target.transform.localToWorldMatrix;
            for (int i = 0; i < bones.Length; i++)
                bindposes[i] = bones[i].worldToLocalMatrix * meshToWorld;

            // Check: our mesh assumes the art frame equals this renderer's stored rest pose. The donor renderer's own bind poses
            // (read at runtime from the player's game, never shipped) say what the game's mesh was bound with. If the stored rest pose
            // differs from that bind pose, our computed bind poses would be off by the same amount, so the donor's are used instead.
            CheckAgainstDonorBindposes(target, bones, bindposes, label, log, rotationsOnly);

            Matrix4x4[] shipped = source.bindposes;
            if (shipped != null && shipped.Length > 0)
            {
                float maxDev = 0f;
                for (int i = 0; i < Math.Min(shipped.Length, bindposes.Length); i++)
                    for (int k = 0; k < 16; k++)
                        maxDev = Math.Max(maxDev, Math.Abs(shipped[i][k] - bindposes[i][k]));
                log.LogInfo($"[RootTroll] {label}: the bundle mesh's {shipped.Length} imported bind pose(s) (Unity always writes them) are " +
                            $"replaced on the runtime copy. Max element deviation from the computed ones: {maxDev:0.######}.");
            }

            Mesh mesh = Object.Instantiate(source);
            mesh.name = source.name + "_" + label;
            mesh.bindposes = bindposes;

            target.sharedMesh = mesh;
            target.bones = bones;
            target.rootBone = root;
            target.localBounds = bundleSmr.localBounds;
            target.updateWhenOffscreen = true;   // bind-pose bounds of a skinned mesh do not cover the animated pose
            target.sharedMaterials = new[] { mat };
        }

        // Relative tolerance per bind-pose matrix (largest element difference / largest donor element). Bind poses on this rig carry the
        // armature scale (about 1/130), so an absolute tolerance would be meaningless.
        private const float BindposeTolerance = 1e-3f;

        // Tolerance of the rotations-only form of the check, in degrees. PROVISIONAL.
        private const double BindposeRotationToleranceDeg = 0.1;

        // NT-1. With the vanilla skeleton the whole matrix is compared. Once Reproportion has moved the bones, the donor's bind poses
        // legitimately differ in their TRANSLATION (they were made for vanilla lengths), so the check compares the ROTATION part only.
        // Rotations were chosen over a comparison against our bundle skeleton because the risk this check exists for is a rest pose
        // turned away from the bind pose on the DONOR rig, and the rest rotations are still the donor's (Reproportion never writes a
        // rotation, and it refused to run unless ours equal the Troll's within 0.05°); our bundle's own bind poses come from our
        // exporter and would only re-check the export. In that mode a failure keeps the computed bind poses (the donor's carry
        // vanilla lengths and would tear the mesh) and says so.
        private static void CheckAgainstDonorBindposes(SkinnedMeshRenderer target, Transform[] bones, Matrix4x4[] computed, string label,
                                                       BepInEx.Logging.ManualLogSource log, bool rotationsOnly)
        {
            Mesh donorMesh = target.sharedMesh;
            Transform[] donorBones = target.bones;
            Matrix4x4[] donorPoses = null;
            try { donorPoses = donorMesh != null ? donorMesh.bindposes : null; }
            catch (Exception e) { log.LogWarning($"[RootTroll] {label}: donor bind poses unreadable ({e.Message}); bind-pose check NOT ASSESSED."); return; }
            if (donorPoses == null || donorBones == null || donorPoses.Length == 0 || donorPoses.Length != donorBones.Length)
            {
                log.LogWarning($"[RootTroll] {label}: donor renderer has {donorPoses?.Length ?? 0} bind pose(s) for {donorBones?.Length ?? 0} bone(s); " +
                               "bind-pose check NOT ASSESSED, computed bind poses used.");
                return;
            }

            var donorByName = new Dictionary<string, Matrix4x4>();
            for (int i = 0; i < donorBones.Length; i++)
                if (donorBones[i] != null && !donorByName.ContainsKey(donorBones[i].name)) donorByName[donorBones[i].name] = donorPoses[i];

            if (rotationsOnly)
            {
                double worstDeg = 0; string worstRot = null; int matchedRot = 0;
                for (int i = 0; i < bones.Length; i++)
                {
                    if (!donorByName.TryGetValue(bones[i].name, out Matrix4x4 d)) continue;
                    matchedRot++;
                    // Frame-free: each side's bind pose times the inverse of its own mesh frame is that bone's world-to-local
                    // (the donor's at bind time, ours = the clone's rest), so the mesh frames, which differ, drop out.
                    double deg = AngleDeg(RotationOf(d * target.transform.worldToLocalMatrix), RotationOf(bones[i].worldToLocalMatrix));
                    if (deg > worstDeg) { worstDeg = deg; worstRot = bones[i].name; }
                }
                if (worstDeg <= BindposeRotationToleranceDeg)
                    log.LogInfo($"[RootTroll] {label}: bind-pose check (rotations only, re-proportioned skeleton) PASS, {matchedRot} of {bones.Length} " +
                                $"bone(s) matched to the donor renderer; largest turn {worstDeg:0.####}° (tolerance {BindposeRotationToleranceDeg}°).");
                else
                    log.LogWarning($"[RootTroll] {label}: bind-pose check (rotations only) FAIL: the renderer's rest pose is turned {worstDeg:0.####}° " +
                                   $"from the donor's bind pose on '{worstRot}' (tolerance {BindposeRotationToleranceDeg}°). The computed bind poses are " +
                                   "kept (the donor's carry vanilla lengths); expect a twisted mesh on that bone.");
                return;
            }

            float worst = 0f; string worstBone = null; int matched = 0;
            var rel = new float[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                if (!donorByName.TryGetValue(bones[i].name, out Matrix4x4 d)) { rel[i] = -1f; continue; }
                matched++;
                float diff = 0f, scale = 0f;
                for (int k = 0; k < 16; k++)
                {
                    diff = Math.Max(diff, Math.Abs(d[k] - computed[i][k]));
                    scale = Math.Max(scale, Math.Abs(d[k]));
                }
                rel[i] = scale > 0f ? diff / scale : diff;
                if (rel[i] > worst) { worst = rel[i]; worstBone = bones[i].name; }
            }

            if (worst <= BindposeTolerance)
            {
                log.LogInfo($"[RootTroll] {label}: bind-pose check PASS, {matched} of {bones.Length} bone(s) matched to the donor renderer; " +
                            $"largest relative difference {worst:0.######} (tolerance {BindposeTolerance}).");
                return;
            }

            int replaced = 0;
            for (int i = 0; i < bones.Length; i++)
                if (rel[i] >= 0f) { computed[i] = donorByName[bones[i].name]; replaced++; }
            log.LogWarning($"[RootTroll] {label}: the renderer's stored rest pose differs from the donor's bind pose (largest relative difference " +
                           $"{worst:0.######} on '{worstBone}', tolerance {BindposeTolerance}). Using the donor's runtime bind poses for {replaced} of " +
                           $"{bones.Length} bone(s); {bones.Length - replaced} keep the computed ones. Check the art frame of the bundle mesh.");
        }

        // The rotation of a bind-pose matrix with its scale taken out (these carry the armature's 1/130).
        private static Quaternion RotationOf(Matrix4x4 m)
        {
            Vector3 up = new Vector3(m.m01, m.m11, m.m21).normalized;
            Vector3 forward = new Vector3(m.m02, m.m12, m.m22).normalized;
            return Quaternion.LookRotation(forward, up);
        }

        private static SkinnedMeshRenderer FindSmr(GameObject root, string[] paths, string name, RegistryContext ctx, bool required)
        {
            Renderer r = FindRenderer(root, paths, name);
            var smr = r as SkinnedMeshRenderer;
            if (smr == null && required)
                throw new InvalidOperationException($"[RootTroll] {root.name}: no SkinnedMeshRenderer at {string.Join(" / ", paths)} or named '{name}'.");
            return smr;
        }

        private static void HideRenderer(GameObject root, string[] paths, string name, RegistryContext ctx)
        {
            Renderer r = FindRenderer(root, paths, name);
            if (r == null) { ctx.Log.LogWarning($"[RootTroll] {root.name}: no '{name}' renderer to hide."); return; }
            r.enabled = false;
        }

        private static string PathOf(Transform root, Transform node)
        {
            var parts = new List<string>();
            for (Transform t = node; t != null && t != root; t = t.parent) parts.Insert(0, t.name);
            return string.Join("/", parts);
        }

        private static Renderer FindRenderer(GameObject root, string[] paths, string name)
        {
            foreach (string p in paths)
            {
                Transform t = root.transform.Find(p);
                if (t != null && t.TryGetComponent(out Renderer r)) return r;
            }
            return root.GetComponentsInChildren<Renderer>(true).FirstOrDefault(x => x.name == name);
        }
    }
}
