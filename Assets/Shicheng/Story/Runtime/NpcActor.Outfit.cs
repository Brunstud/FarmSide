using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// O1: the body side of outfits (IOutfitActor, DSL outfit): passes requests to NpcOutfit and moves what hangs on the old
    /// model's bones to the new one.
    /// </summary>
    public partial class NpcActor : IOutfitActor
    {
        NpcOutfit wardrobe;
        bool warnedNoOutfit;

        NpcOutfit Wardrobe => wardrobe != null ? wardrobe : wardrobe = GetComponent<NpcOutfit>();

        public string Outfit => Wardrobe != null ? Wardrobe.Current : OutfitKeys.Work;
        public bool OutfitPending => Wardrobe != null && Wardrobe.IsPending;

        public bool RequestOutfit(string key)
        {
            if (Wardrobe != null) return Wardrobe.Request(key);
            if (!warnedNoOutfit) Debug.LogWarning($"[Outfit] {name} has no NpcOutfit. Run FarmSide/Tools/Build/NPC/Setup Outfits.", this);
            warnedNoOutfit = true;
            return false;
        }

        /// <summary>Called by NpcOutfit while both models exist (motor.animator is already the new one).</summary>
        internal void RebindModel(Animator from, Animator to)
        {
            // Hands: the same attach points (and whatever they hold), the same hand, the same local offset.
            foreach (var kv in holdPoints)
            {
                if (kv.Value == null) continue;
                var bone = to.GetBoneTransform(HandBone(kv.Key));
                if (bone != null) kv.Value.SetParent(bone, false);
                else Debug.LogWarning($"[Outfit] {name}: the new model has no {kv.Key} hand bone.", this);
            }

            // Sitting / lying: stay in that state (the motor is locked to the pose). Standing: Idle, from the fresh Animator.
            if ((pose != NpcPose.Stand || poseChanging) && from.isActiveAndEnabled && from.runtimeAnimatorController != null)
            {
                var state = from.IsInTransition(0) ? from.GetNextAnimatorStateInfo(0) : from.GetCurrentAnimatorStateInfo(0);
                to.Play(state.fullPathHash, 0, state.normalizedTime);
            }

            if (!offstage) return;
            foreach (var r in to.GetComponentsInChildren<Renderer>(true))
                if (r.enabled) { r.enabled = false; hiddenRenderers.Add(r); }
            foreach (var c in to.GetComponentsInChildren<Collider>(true))
                if (c.enabled) { c.enabled = false; hiddenColliders.Add(c); }
        }
    }
}
