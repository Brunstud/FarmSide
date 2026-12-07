using System.Collections.Generic;
using FarmSide.Finale;
using UnityEngine;
using UnityEngine.AI;

namespace FarmSide.Story.Runtime
{
    public partial class NpcDirector
    {
        void BeginEndStage(bool entering)
        {
            if (!entering)
            {
                try
                {
                    Days.NoteAnnounced(Board.GetInt("day",1));
                    if (FindPlayer()) TrackZones(immediate:true);
                }
                finally { StoryBus.StageTransitionActive = approximateJump = false; }
                return;
            }
            StoryBus.StageTransitionActive = approximateJump = true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (TryGetComponent<StoryDebugController>(out var debug) && debug.FollowMode) debug.SetFollowMode(false);
#endif
            actor.StopSpeaking();
            if (KuriSubtitle.PlayerVoiceSubtitle.Exists) KuriSubtitle.PlayerVoiceSubtitle.Instance.Hide();
            Social?.Yield("stage");
            KeyWatch?.AbortNow("stage");
            if (PlayerAnchorController.ActiveName != null) FindAnyObjectByType<PlayerAnchorController>()?.CancelForStage();
            FarmSide.Comfort.StargazeTwinkle.CancelForStage();
            DialogueGate.Set(false,null);
            taskStart = null;
            hourSavePending = daySavePending = false;
        }

        void SetStageClock(int day, float hour)
        {
            if (freeSession) SetFreeSession(false);
            if (day <= 2)
            {
                foreach (var v in Library.Vars)
                    if (v.Key.StartsWith("d3.") || v.Key == "did.alarm" || v.Key == "did.chase1_done" ||
                        v.Key == MainLineCoordinator.KeyD2Escape || v.Key == MainLineCoordinator.KeyD2EscapeWarp)
                        Board.Set(v.Key, v.Default);
            }
            controlClock = true;
            if (Clock != null) Clock.ControlClock = true;
            Core.AutoRunStory = autoRunStory = farmStoryStarted = true;
            if (day >= 3) routineEnabled = true;
            ApplyNodeStart(new NodeStart { Day=day, Hour=hour, Mode=StoryNodeTime.ModeFor(day), Detail="stage" }, true);
            Days.Restore(day);
            MirrorClock();
            Daily?.Reset();
            MainLine?.RestoreCheckpoint(null);
            if (actor.TryGetComponent<NpcOutfit>(out var outfit)) outfit.SyncToStageNow();
            StoryBgmController.Instance?.ReevaluateAfterJump("stage");
        }

        string PlaceStage(StoryStage stage)
        {
            if (stage.Kind == "preset")
            {
                Board.Set("wake.after_death",false);
                Board.Set("d3.tea_expired",false);
                bool finale = stage.Id == "d3_finale";
                Board.Set("d3.fuse", finale || stage.Id == "d3_gate");
                Board.Set("d3.gate_key", finale);
                Board.Set("d3.old_key", finale);
                Board.Set("did.alarm", finale);
                Board.Set("did.chase1_done", finale);
                State.Set(NpcStat.Control, stage.Id == "d3_tea" ? 100 : 0, true);
                State.WriteTo(Board);
                MainLine?.RestoreCheckpoint(stage.Task);
                if (finale) FindAnyObjectByType<EntryGate>()?.PrepareStageEntrance();
            }
            else if (stage.Kind == "morning")
            {
                Board.Set("wake.after_death",false);
                Board.Set("d3.tea_expired",false);
            }
            var issues = new List<string>();
            Transform target = PlayerStagePoint(stage.PlayerPoint);
            if (target == null || !NavMesh.SamplePosition(target.position - target.forward * (stage.PlayerPoint.StartsWith("@") || stage.PlayerPoint == stage.NpcPoint ? 0.8f : 0f),
                    out var hit, 3f, NavMesh.AllAreas)) issues.Add("Check player point " + stage.PlayerPoint);
            else if (!FinalePlayer.TeleportTo(hit.position,target.forward))
            {
                var desktop = FindAnyObjectByType<DesktopTestPlayer>();
                if (desktop != null) desktop.Teleport(hit.position,target.eulerAngles.y);
                else issues.Add("Player not found");
            }
            if (!actor.WarpToPoint(stage.NpcPoint,false,WarpReason.SaveLoad)) issues.Add("Check Kuri point " + stage.NpcPoint);
            if (issues.Count > 0) Debug.LogWarning("[Stage] " + string.Join(", ",issues),this);
            StoryBgmController.Instance?.ReevaluateAfterJump(stage.Task);
            return string.Join(", ",issues);
        }

        static Transform PlayerStagePoint(string id)
        {
            if (id == "@gate_key")
            {
                foreach (var gate in FindObjectsByType<FarmGateLock>(FindObjectsSortMode.None))
                    if (gate.RequiredKey != null && gate.RequiredKey.gameObject.activeInHierarchy) return gate.RequiredKey.transform;
                var spot = FindAnyObjectByType<Yunfan.GateKeySpot>();
                return spot && spot.standIn && spot.standIn.isActiveAndEnabled ? spot.standIn.transform : null;
            }
            if (id == "@flashlight") return FindAnyObjectByType<FlashlightBeam>()?.transform;
            return StoryPointPlacement.ResolvePoint(id,true) ?? GameObject.Find(id)?.transform;
        }
    }
}
