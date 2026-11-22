using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// P1-b body capabilities of NpcActor:
    ///   - Stage (IStageActor, DSL offstage / onstage): hiding turns her renderers and colliders off and disables the
    ///     NavMeshAgent (NPCMotor idles while the agent is off). A requested hide waits until the player cannot see her
    ///     (same view test as warp: the player's 55 degree cone with a clear line of sight to her chest). Showing again
    ///     restores exactly what was switched off and puts the agent back on the NavMesh. Any movement command while
    ///     offstage brings her back where she is (warning: scripts should use onstage).
    ///   - Gaze (IGazeActor, DSL wait_gaze): angle between the player's view direction and her head.
    /// </summary>
    public partial class NpcActor : IStageActor, IGazeActor
    {
        bool offstage, offstagePending;
        readonly List<Renderer> hiddenRenderers = new List<Renderer>();
        readonly List<Collider> hiddenColliders = new List<Collider>();
        float nextHideCheck;

        public bool IsOffstage => offstage;
        public bool OffstagePending => offstagePending;

        public void GoOffstage()
        {
            if (offstage) return;
            if (!offstagePending) StoryLog.Info($"[Story] {name}: leaving the stage (hides when the player cannot see her).");
            offstagePending = true;
            nextHideCheck = 0f;
            TryHide();
        }

        public void ComeOnstage()
        {
            if (offstagePending && !offstage) StoryLog.Info($"[Story] {name}: hide cancelled (still on stage).");
            offstagePending = false;
            if (!offstage) return;
            offstage = false;
            foreach (var r in hiddenRenderers) if (r != null) r.enabled = true;
            foreach (var c in hiddenColliders) if (c != null) c.enabled = true;
            hiddenRenderers.Clear();
            hiddenColliders.Clear();

            var agent = motor != null ? motor.Agent : null;
            if (agent != null && !agent.enabled && motor.IsReady)
            {
                agent.enabled = true;
                var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
                if (NavMesh.SamplePosition(transform.position, out var hit, 2.5f, filter))
                {
                    agent.Warp(hit.position);
                    transform.position = hit.position;
                }
            }
            StoryLog.Info($"[Story] {name}: back on stage.");
        }

        /// <summary>Called from LateUpdate: hide once the player stops looking (checked every 0.2 s).</summary>
        void StageLateUpdate()
        {
            if (!offstagePending || Time.time < nextHideCheck) return;
            nextHideCheck = Time.time + 0.2f;
            TryHide();
        }

        void TryHide()
        {
            if (!offstagePending) return;
            if (FindPlayer() && InPlayerView(transform.position + Vector3.up * 1.0f)) return;   // still watched
            Hide();
        }

        void Hide()
        {
            offstagePending = false;
            offstage = true;
            StopMoving();
            ForceStand();
            EndActivity();
            if (IsSpeakingNow) StopSpeaking();
            ReleaseFollow("offstage");
            if (motor != null) motor.SetFaceTarget(null);
            if (gaze != null) gaze.Clear();

            hiddenRenderers.Clear();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r.enabled) { r.enabled = false; hiddenRenderers.Add(r); }
            hiddenColliders.Clear();
            foreach (var c in GetComponentsInChildren<Collider>(true))
                if (c.enabled) { c.enabled = false; hiddenColliders.Add(c); }
            var agent = motor != null ? motor.Agent : null;
            if (agent != null && agent.enabled) agent.enabled = false;
            StoryLog.Info($"[Story] {name}: offstage (hidden at {transform.position}).");
        }

        /// <summary>Movement / follow / pose commands bring her back where she is (scripts should say onstage first).</summary>
        void EnsureOnstage(string why)
        {
            if (!offstage && !offstagePending) return;
            if (offstage) Debug.LogWarning($"[Story] {name}: '{why}' while offstage; she comes back where she is (use onstage <pointId>).", this);
            ComeOnstage();
        }

        // ------------------------------------------------------------------ gaze

        public float PlayerGazeAngle
        {
            get
            {
                if (offstage || !FindPlayer()) return 180f;
                Vector3 to = HeadPosition() - playerHead.position;
                if (to.sqrMagnitude < 1e-4f) return 0f;
                return Vector3.Angle(playerHead.forward, to);
            }
        }

        Vector3 HeadPosition()
        {
            var anim = motor != null ? motor.animator : null;
            if (anim != null && anim.isHuman)
            {
                var head = anim.GetBoneTransform(HumanBodyBones.Head);
                if (head != null) return head.position;
            }
            return transform.position + Vector3.up * 1.5f;
        }
    }
}
