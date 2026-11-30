using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace FarmSide.Story.Tests
{
    /// <summary>Scriptable INpcActor: records every call in <see cref="Log"/>; time is advanced by hand.</summary>
    public sealed class FakeActor : INpcActor, IGaitActor, ILeadActor, IInnerVoice, IWarpActor, IPoseActor, IHoldActor, IReceiveActor,
        IStageActor, IGazeActor, IWaypointActor, ITalkDistanceActor, IPointQuery, IOutfitActor,
        ILeadTuningActor, IDoorTraversalActor, ILeadRouteEstimator
    {
        // V0.5: configurable lead tuning / doorway state / route time estimator for pure-logic tests (0 / -1 / NaN = fall back to LeadStep defaults).
        public float LeadWait = 0f;
        public float LeadResume = 0f;
        public float LeadMinSpace = 0f;
        public float LeadChatFirst = -1f;
        public float LeadChatMin = 0f;
        public float LeadChatMax = 0f;
        public float LeadChatMinRoute = -1f;
        public bool InDoorway;
        public float EstimatedLeadSeconds = float.NaN;

        public float LeadWaitDistance => LeadWait;
        public float LeadResumeDistance => LeadResume;
        public float LeadMinPersonalSpace => LeadMinSpace;
        public float LeadChatFirstDelay => LeadChatFirst;
        public float LeadChatMinSeconds => LeadChatMin;
        public float LeadChatMaxSeconds => LeadChatMax;
        public float LeadChatMinRouteSeconds => LeadChatMinRoute;
        public bool IsTraversingDoorway => InDoorway;
        public float EstimateLeadSeconds(IReadOnlyList<string> pointIds, bool run) => EstimatedLeadSeconds;
        // O2: outfits (logged "outfit <key>"); OutfitSwaps = false keeps the request pending (the player can see her).
        public string Outfit { get; set; } = OutfitKeys.Work;
        public bool OutfitPending { get; set; }
        public bool OutfitSwaps = true;
        public bool RequestOutfit(string key)
        {
            if (!OutfitKeys.IsKnown(key)) return false;
            Log.Add("outfit " + key);
            if (key == Outfit) return true;
            if (OutfitSwaps) Outfit = key;
            else OutfitPending = true;
            return true;
        }

        // R2-P1 (goto ... optional): points listed here count as not placed.
        public readonly HashSet<string> Unplaced = new HashSet<string>();
        public bool IsPointPlaced(string pointId) => !Unplaced.Contains(pointId);

        public readonly List<string> Log = new List<string>();

        // R2-P1 (seek): NaN = unknown (seek falls back to 2.5 m).
        public float Talk = float.NaN;
        public float TalkDistance => Talk;

        // R1: her distance to a point for "lead ... via" (unknown points: +Infinity).
        public readonly Dictionary<string, float> PointDistance = new Dictionary<string, float>();
        public float DistanceToPoint(string pointId) => PointDistance.TryGetValue(pointId, out var d) ? d : float.PositiveInfinity;

        // P1-b: stage (logged "offstage" / "onstage"); HideAtOnce = the player is not looking, so the hide happens now.
        public bool IsOffstage { get; set; }
        public bool OffstagePending { get; set; }
        public bool HideAtOnce = true;
        public void GoOffstage()
        {
            Log.Add("offstage");
            if (HideAtOnce) { IsOffstage = true; OffstagePending = false; }
            else OffstagePending = true;
        }
        public void ComeOnstage()
        {
            if (!IsOffstage && !OffstagePending) return;
            Log.Add("onstage");
            IsOffstage = false;
            OffstagePending = false;
        }

        // P1-b: where the player looks (degrees from the centre of the view to her head).
        public float PlayerGazeAngle { get; set; } = 90f;

        // B2: poses (logged "pose sit dining_table"; PoseChangeUntil keeps PoseChanging true until that time).
        public NpcPose Pose { get; set; } = NpcPose.Stand;
        public double PoseChangeUntil = -1;
        public bool PoseChanging => Now < PoseChangeUntil;
        public double PoseDuration;
        public bool SetPose(NpcPose pose, string pointId)
        {
            Log.Add($"pose {pose.ToString().ToLowerInvariant()}{(pointId != null ? " " + pointId : "")}");
            Pose = pose;
            PoseChangeUntil = Now + PoseDuration;
            return true;
        }

        // B2: hands and receive (logged "hold tea_cup right", "release right", "receive tea_cup right", "receive end").
        public readonly Dictionary<NpcHand, string> Hands = new Dictionary<NpcHand, string>();
        public bool Hold(string prop, NpcHand hand) { Log.Add($"hold {prop} {hand.ToString().ToLowerInvariant()}"); Hands[hand] = prop; return true; }
        public bool Release(NpcHand hand)
        {
            if (!Hands.Remove(hand)) return false;
            Log.Add("release " + hand.ToString().ToLowerInvariant());
            return true;
        }
        public string HeldIn(NpcHand hand) => Hands.TryGetValue(hand, out var p) ? p : null;
        public string Receiving;
        public void BeginReceive(string itemId, NpcHand hand) { Receiving = itemId; Log.Add($"receive {itemId} {hand.ToString().ToLowerInvariant()}"); }
        public void EndReceive() { Receiving = null; Log.Add("receive end"); }

        // P0: inner voice (think) — logged as "think L_x", shown for ThinkDuration seconds.
        public double ThinkDuration = 1.5;
        int thinkHandle;
        double thinkEnd;
        public bool Think(string lineId, out int handle)
        {
            handle = ++handles;
            thinkHandle = handle;
            thinkEnd = Now + ThinkDuration;
            Log.Add("think " + lineId);
            return true;
        }
        public bool IsThinking(int handle) => handle != 0 && handle == thinkHandle && Now < thinkEnd;

        // P0: gait (logged as "gait run 1.1") and the player's walking distance to a lead target.
        public NpcGait Gait { get; private set; } = NpcGait.Walk;
        public float GaitSpeed { get; private set; } = GaitLimits.DefaultRunSpeed;
        public void SetGait(NpcGait gait, float speed)
        {
            if (speed > 0f) GaitSpeed = GaitLimits.Clamp(speed);
            Gait = gait;
            Log.Add($"gait {(gait == NpcGait.Run ? "run" : "walk")} {GaitSpeed.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}");
        }
        /// <summary>P0: what PlayerPathDistanceTo returns (any point).</summary>
        public float PlayerToTarget = float.PositiveInfinity;
        public float PlayerPathDistanceTo(string pointId) => PlayerToTarget;

        // B1 patch: warp. Logged as "warp bed_side player" / "warp bed_side point"; Unseen decides IsOutOfPlayerView.
        public bool Unseen = true;
        public bool WarpResult = true;
        public bool IsOutOfPlayerView(string pointId) => Unseen;
        public bool WarpToPoint(string pointId, bool facePlayer)
        {
            Log.Add($"warp {pointId} {(facePlayer ? "player" : "point")}");
            return WarpResult;
        }

        public bool IsReady { get; set; } = true;
        public double Now { get; set; }
        public MoveStatus MoveStatus { get; set; } = MoveStatus.Idle;
        public bool IsArrived => MoveStatus == MoveStatus.Arrived;
        public float PlayerDistance { get; set; } = 10f;
        /// <summary>P3b: walking distance; null = same as PlayerDistance.</summary>
        public float? PathDistance { get; set; }
        public float PlayerPathDistance => PathDistance ?? PlayerDistance;
        public bool AppearResult = true;
        public bool AppearBehindPlayer(float distance) { Log.Add("appear " + distance.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)); return AppearResult; }

        /// <summary>Status a movement command leaves behind (Arrived = instant arrival).</summary>
        public MoveStatus StatusAfterMoveCommand = MoveStatus.Arrived;
        /// <summary>Seconds each line plays.</summary>
        public double LineDuration = 2;
        /// <summary>Line ids Say accepts (null = all).</summary>
        public HashSet<string> KnownLines;

        int handles;
        int speakingHandle;
        double speechEnd;

        public void GoToPoint(string pointId) { Log.Add("goto " + pointId); MoveStatus = StatusAfterMoveCommand; }
        public void GoToPosition(Vector3 position, float stopDistance) { Log.Add("goto_pos"); MoveStatus = StatusAfterMoveCommand; }
        public void Approach(string target, float distance) { Log.Add($"approach {target} {distance}"); MoveStatus = StatusAfterMoveCommand; }
        public void StopMoving() { Log.Add("stop"); MoveStatus = MoveStatus.Idle; }
        public void Face(string target) => Log.Add("face " + target);
        public void Look(string target) => Log.Add("look " + target);

        public bool Say(string lineId, out int handle)
        {
            handle = 0;
            if (KnownLines != null && !KnownLines.Contains(lineId)) return false;
            handle = ++handles;
            speakingHandle = handle;
            speechEnd = Now + LineDuration;
            Log.Add("say " + lineId);
            return true;
        }

        public bool IsSpeaking(int handle) => handle != 0 && handle == speakingHandle && Now < speechEnd;

        public void StopSpeaking()
        {
            Log.Add("stop_speaking");
            speakingHandle = 0;
        }

        public void PlayAction(string tag) => Log.Add("anim " + tag);
        public void BeginActivity(string name, float seconds) => Log.Add($"act {name} {seconds}");
        public void EndActivity() => Log.Add("end_act");
        public void SetFollow(bool on) => Log.Add(on ? "follow on" : "follow off");

        // P2 body snapshot: a string is enough to check save / restore order.
        public string BodyTag = "neutral";
        public object CaptureBody() { Log.Add("capture " + BodyTag); return BodyTag; }
        public void RestoreBody(object snapshot) { BodyTag = (string)snapshot; Log.Add("restore " + BodyTag); }
        public void ResetBody() { BodyTag = "neutral"; Log.Add("reset"); }

        public int Count(string entry)
        {
            int n = 0;
            foreach (var e in Log) if (e == entry) n++;
            return n;
        }
    }

    /// <summary>Captures StoryLog output so expected warnings / errors do not reach the Unity console.</summary>
    public abstract class StoryTestBase
    {
        protected readonly List<string> Warnings = new List<string>();
        protected readonly List<string> Errors = new List<string>();
        System.Action<StoryLogLevel, string> savedSink;

        [SetUp]
        public void CaptureLog()
        {
            Warnings.Clear();
            Errors.Clear();
            savedSink = StoryLog.Sink;
            StoryLog.Sink = (level, msg) =>
            {
                if (level == StoryLogLevel.Warning) Warnings.Add(msg);
                else if (level == StoryLogLevel.Error) Errors.Add(msg);
            };
        }

        [TearDown]
        public void RestoreLog() => StoryLog.Sink = savedSink;

        /// <summary>Parse a script (must have no errors) into a new library.</summary>
        protected static StoryLibrary Load(string script, string file = "test.story")
        {
            var lib = new StoryLibrary();
            lib.AddScript(file, script);
            foreach (var e in lib.Issues)
                if (e.IsError) Assert.Fail("unexpected parse error: " + e);
            return lib;
        }

        protected static TaskRunner StartTask(StoryLibrary lib, string taskId, FakeActor actor, Blackboard board)
        {
            var runner = new TaskRunner(lib, board, actor);
            runner.Start(lib.Find(taskId));
            return runner;
        }

        /// <summary>Advance the fake clock to time t and tick once.</summary>
        protected static void TickAt(TaskRunner runner, FakeActor actor, double t)
        {
            actor.Now = t;
            runner.Tick();
        }
    }
}
