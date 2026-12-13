using UnityEngine;

namespace Weblands.Features
{
    // Keeps the Root Troll's bone LENGTHS ours while the vanilla Troll clips play, and damps its head turns.
    //
    // Why a component: every clip of troll_animator (1.0.32, all 20) carries a position curve on 58 of the 61 transforms under
    // Visual, the Armature included, even where the value never changes from the vanilla rest offset (KeyProbe, 2026-12-07). So the
    // Animator writes the VANILLA localPosition into every bone each frame, and rest positions set on the prefab alone are undone as
    // soon as the creature animates. This writes ours back after the Animator, in LateUpdate, the same way the game itself moves
    // shoulder bones in CharacterAnimEvent.CustomLateUpdate. Only bones whose clip position is constant are listed (Root and the
    // face, which the clips really move, are left to the clips), so nothing animated is lost.
    //
    // Head damping: our model keeps the concept's hunch, so a full vanilla head turn sweeps the face through the mane and hump. After
    // the positions, the Head's animated local rotation is pulled toward its rest rotation (RootTrollFeature.HeadTurnScale). Only the
    // Head: the Jaw is its child and keeps its own animated rotation relative to the Head, so the mouth still opens.
    //
    // Gameplay: attack origins (Attack.m_attackOriginJoint) are read in animation events, which fire during the Animator's update,
    // before this LateUpdate, so attacks start from the undamped pose. The pose written here stays on the transforms until the next
    // Animator write, so physics and hit checks that run in between (FixedUpdate, Update) see the damped head, WEAKSPOT_HEAD
    // included. Every peer runs the same code on the same clip state, so they agree either way.
    //
    // Added by RootTrollFeature.Reproportion to the creature clone on every peer (headless too: attack origins such as a hand are
    // read from these bones), and only when re-proportioning applied. The fields are serialized, so every instance spawned from the
    // prefab carries them, with the Transform references remapped to its own bones. The ragdoll has no Animator and gets no
    // component: its rest positions are enough, and nothing turns its head.
    internal sealed class RootTrollProportions : MonoBehaviour
    {
        [SerializeField] internal Transform[] m_bones = new Transform[0];
        [SerializeField] internal Vector3[] m_localPositions = new Vector3[0];

        // The Head bone, its vanilla rest local rotation (re-proportioning never writes rotations), and how much of the animated turn
        // is kept (1 = vanilla, 0 = the head never turns). A null head turns the damping off.
        [SerializeField] internal Transform m_head;
        [SerializeField] internal Quaternion m_headRest = Quaternion.identity;
        [SerializeField] internal float m_headTurnScale = 1f;

        private void LateUpdate()
        {
            Transform[] bones = m_bones;
            Vector3[] positions = m_localPositions;
            int n = bones.Length < positions.Length ? bones.Length : positions.Length;
            for (int i = 0; i < n; i++)
            {
                Transform t = bones[i];
                if (t != null) t.localPosition = positions[i];
            }

            Transform head = m_head;
            if (head != null && m_headTurnScale < 1f && head.gameObject.activeInHierarchy)
                head.localRotation = Quaternion.Slerp(m_headRest, head.localRotation, m_headTurnScale);
        }
    }
}
