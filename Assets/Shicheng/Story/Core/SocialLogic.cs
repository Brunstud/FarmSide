using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmSide.Story
{
    /// <summary>
    /// D3-D (D-17 / D-18 / D-19): every tunable number of her "active social" behaviour in the Day 3+ free mode: looking for the
    /// player, checking on the player, stalking and the task board. Lives in NpcStatsConfig &gt; settings &gt; social; defaults are the
    /// decisions' values. Times are REAL seconds, distances metres.
    /// </summary>
    [Serializable]
    public class SocialSettings
    {
        [Header("Find the player (D-17: 90-240 real s, from affection)")]
        [Tooltip("Interval at affection 0 (s).")] public float findMaxSeconds = 240f;
        [Tooltip("Interval at affection 100 (s).")] public float findMinSeconds = 90f;
        [Tooltip("Check-in interval at pressure P = 0 (s).")] public float checkMaxSeconds = 150f;
        [Tooltip("Check-in interval at pressure P = 1 (s). P = NpcStateModel.CheckP.")] public float checkMinSeconds = 30f;
        [Tooltip("Random spread of both intervals (0.25 = +-25 %).")] public float jitter = 0.25f;
        [Tooltip("Affection from which the chat lines are the close ones (else the familiar ones).")] public float closeAffection = 67f;
        [Tooltip("She gives up walking to the player after this long (s).")] public float findGiveUpSeconds = 60f;

        [Header("Check on the player")]
        [Tooltip("She walks to within this path distance of the player to look at what they do (m).")] public float checkDistance = 5f;
        [Tooltip("Chance of a light remark when nothing is wrong (else she leaves silently).")] public float checkRemarkChance = 0.6f;
        [Tooltip("V0.5 #17: from this Control a violation gets a reminder (heavier) instead of a request. Control runs 0-100.")] public float remindControl = 40f;
        [Tooltip("V0.5 #17: from this Control a REPEATED violation gets L_d3_check_rem_2_high (below: L_d3_check_rem_2).")] public float remindHighControl = 60f;
        [Tooltip("V0.5 #17: the violation counts as repeated from this many suspicious checks in a row (1 = the first reminder).")] public int repeatedViolationChecks = 2;
        [Tooltip("V0.5 #19: she holds her caught expression this long (s) before the greeting of L_d3_cover_3.")] public float coverHoldSeconds = 0.5f;

        [Header("Stalk (D-17: Control 60-79 / 80-99)")]
        [Tooltip("Chance that a find becomes a stalk at Control 60-79.")] public float stalkChance60 = 0.30f;
        [Tooltip("Chance that a find becomes a stalk at Control 80-99.")] public float stalkChance80 = 0.60f;
        [Tooltip("She keeps this far behind the player (m): min.")] public float stalkMinDistance = 3f;
        [Tooltip("max.")] public float stalkMaxDistance = 5f;
        [Tooltip("Seen by the player this long in a row (s) = busted: she covers and turns it into a normal find.")] public float stalkSeenSeconds = 1f;
        [Tooltip("The player only notices her within this range (m).")] public float stalkNoticeRange = 12f;
        [Tooltip("She gives up after this long (s) and goes back to her routine.")] public float stalkMaxSeconds = 25f;
        [Tooltip("The follow point is recomputed this often (s).")] public float stalkRetargetSeconds = 0.7f;
        [Tooltip("The follow point lies at least this many degrees off the player's view direction (the view cone is NpcStatsSettings.playerViewAngle).")]
        public float stalkAngleMargin = 25f;

        [Header("Task board (D-18 / D-19)")]
        [Tooltip("Lines on the board (completed ones stay until 08:00).")] public int boardCapacity = 5;
        [Tooltip("Unfinished commissions at the same time.")] public int maxActive = 3;
        [Tooltip("Chance that a find also hands out a commission when there is room.")] public float postChance = 1f;
        [Tooltip("Affection reward on completion: min / max (whole points).")] public int affectionMin = 2;
        public int affectionMax = 4;
        [Tooltip("Trust reward: done within trustFastSeconds = +2, within trustSlowSeconds = +1, later 0 (real seconds since posted).")]
        public float trustFastSeconds = 180f;
        public float trustSlowSeconds = 600f;
        [Tooltip("Control change on completion. D-19 says commissions do NOT lower Control, so 0; a positive value lowers it (never below 0).")]
        public float controlReduction = 0f;
        [Tooltip("The board is cleared of completed lines when the game clock passes this hour (day_tick, 08:00).")] public float boardClearHour = 8f;
    }

    public enum SocialTier { Familiar, Close }

    /// <summary>The two independent real-second timers (find / check) and the interval formulas.</summary>
    public sealed class SocialTimers
    {
        public double FindLeft { get; private set; } = double.PositiveInfinity;
        public double CheckLeft { get; private set; } = double.PositiveInfinity;
        public bool Armed { get; private set; }

        public static float FindInterval(SocialSettings s, float affection, float rand01) =>
            Spread(Mathf.Lerp(s.findMaxSeconds, s.findMinSeconds, Mathf.Clamp01(affection / 100f)), s.jitter, rand01);

        public static float CheckInterval(SocialSettings s, float pressure, float rand01) =>
            Spread(Mathf.Lerp(s.checkMaxSeconds, s.checkMinSeconds, Mathf.Clamp01(pressure)), s.jitter, rand01);

        /// <summary>value * (1 +- jitter): rand01 0..1 maps to -jitter..+jitter.</summary>
        public static float Spread(float value, float jitter, float rand01) =>
            value * (1f + (Mathf.Clamp01(rand01) * 2f - 1f) * Mathf.Max(0f, jitter));

        public void ScheduleFind(SocialSettings s, float affection, float rand01)
        {
            FindLeft = FindInterval(s, affection, rand01);
            Armed = true;
        }

        public void ScheduleCheck(SocialSettings s, float pressure, float rand01)
        {
            CheckLeft = CheckInterval(s, pressure, rand01);
            Armed = true;
        }

        /// <summary>Counts down both timers unless paused (a paused frame adds nothing: the timers simply stand still).</summary>
        public void Tick(float dt, bool paused)
        {
            if (paused || dt <= 0f) return;
            FindLeft -= dt;
            CheckLeft -= dt;
        }

        public bool FindDue => FindLeft <= 0.0;
        public bool CheckDue => CheckLeft <= 0.0;
        public void ForceFindDue() => FindLeft = 0.0;
        public void ForceCheckDue() => CheckLeft = 0.0;
    }

    /// <summary>
    /// V0.5 #16 / #17: which line of the check-in (pure logic). Request (Control below remindControl) is routed by context: a
    /// forbidden zone -> the zone pool, a suspicious item -> the item pool, unknown / both -> the zone pool. A reminder (Control >=
    /// remindControl) uses rem_1 / rem_2 / rem_3; L_d3_check_rem_2_high replaces rem_2 from remindHighControl on a repeated violation.
    /// </summary>
    public static class CheckLines
    {
        public const string RequestZone = "L_d3_check_req_1_zone";
        public const string RequestItem = "L_d3_check_req_1_item";
        public const string RemindHigh = "L_d3_check_rem_2_high";
        static readonly string[] RequestZonePool = { RequestZone, "L_d3_check_req_2" };
        static readonly string[] RequestItemPool = { RequestItem, "L_d3_check_req_3" };
        static readonly string[] ReminderPool = { "L_d3_check_rem_1", "L_d3_check_rem_2", "L_d3_check_rem_3" };

        /// <summary>The item pool only when she sees a suspicious item and the player is NOT in a forbidden zone; anything else = the zone line.</summary>
        public static bool IsItemContext(bool inForbiddenZone, bool holdingSuspiciousItem) => holdingSuspiciousItem && !inForbiddenZone;

        public static bool IsReminder(SocialSettings s, float control) => control >= s.remindControl;

        public static bool UseHigh(SocialSettings s, float control, int violationStreak) =>
            control >= s.remindHighControl && violationStreak >= Math.Max(1, s.repeatedViolationChecks);

        /// <summary>The pool to draw from (the caller keeps the no-repeat memory under <paramref name="memoryKey"/>).</summary>
        public static string[] Pool(SocialSettings s, float control, bool inForbiddenZone, bool holdingSuspiciousItem, int violationStreak, out string memoryKey)
        {
            if (!IsReminder(s, control))
            {
                bool item = IsItemContext(inForbiddenZone, holdingSuspiciousItem);
                memoryKey = item ? "check_req_item" : "check_req_zone";
                return item ? RequestItemPool : RequestZonePool;
            }
            memoryKey = "check_rem";
            return UseHigh(s, control, violationStreak) ? new[] { RemindHigh } : ReminderPool;
        }
    }

    /// <summary>Which line comes next: random, never the one just played.</summary>
    public static class LinePick
    {
        public static int Next(int count, int last, double rand01)
        {
            if (count <= 1) return 0;
            int n = (int)(Math.Min(0.999999, Math.Max(0.0, rand01)) * (count - 1));   // 0..count-2
            return n >= last && last >= 0 ? n + 1 : n;
        }
    }

    /// <summary>Stalk rules: the chance by Control tier, the "seen for 1 s" watch and the follow geometry.</summary>
    public static class StalkRules
    {
        /// <summary>Control 60-79: stalkChance60; 80-99: stalkChance80; otherwise 0 (100 = the danger tea owns her).</summary>
        public static float Chance(SocialSettings s, float control)
        {
            if (control >= 100f) return 0f;
            if (control >= 80f) return s.stalkChance80;
            if (control >= 60f) return s.stalkChance60;
            return 0f;
        }

        public static bool ShouldStalk(SocialSettings s, float control, double rand01) => rand01 < Chance(s, control);

        /// <summary>The player's view cone (full angle in degrees) contains the direction from the player to her.</summary>
        public static bool InViewCone(Vector3 playerForward, Vector3 playerToNpc, float fullAngle)
        {
            playerForward.y = 0f;
            playerToNpc.y = 0f;
            if (playerToNpc.sqrMagnitude < 1e-6f || playerForward.sqrMagnitude < 1e-6f) return true;
            return Vector3.Angle(playerForward, playerToNpc) <= fullAngle * 0.5f;
        }

        /// <summary>Preferred angle off the player's view direction for the follow point (135 = side-behind).</summary>
        public const float PreferredAngle = 135f;

        /// <summary>
        /// Flat direction from the player toward the follow point: the player's view direction turned by PreferredAngle (never
        /// less than half the view cone + margin) to the side she is already on (sideSign +1 right / -1 left).
        /// </summary>
        public static Vector3 BehindDirection(Vector3 playerForward, float fullViewAngle, float margin, float sideSign)
        {
            playerForward.y = 0f;
            if (playerForward.sqrMagnitude < 1e-6f) playerForward = Vector3.forward;
            playerForward.Normalize();
            float angle = Mathf.Clamp(Mathf.Max(PreferredAngle, fullViewAngle * 0.5f + margin), 0f, 180f) * Mathf.Sign(sideSign == 0f ? 1f : sideSign);
            // rotation about Y, clockwise seen from above (forward turns toward the right); plain maths so it also runs outside the editor
            float rad = angle * Mathf.Deg2Rad, sin = Mathf.Sin(rad), cos = Mathf.Cos(rad);
            return new Vector3(playerForward.x * cos + playerForward.z * sin, 0f, -playerForward.x * sin + playerForward.z * cos);
        }
    }

    public enum StalkEvent { None, Busted, GaveUp }

    /// <summary>"Seen for 1 s in a row": the seen timer grows only while she is seen and resets the moment she is not; plus the 25 s cap.</summary>
    public sealed class StalkWatch
    {
        readonly float seenNeeded, maxSeconds;
        public float SeenFor { get; private set; }
        public float Elapsed { get; private set; }
        public StalkEvent Result { get; private set; }

        public StalkWatch(float seenNeeded, float maxSeconds)
        {
            this.seenNeeded = seenNeeded;
            this.maxSeconds = maxSeconds;
        }

        public StalkEvent Tick(float dt, bool seenByPlayer)
        {
            if (Result != StalkEvent.None) return StalkEvent.None;   // settled once
            Elapsed += dt;
            SeenFor = seenByPlayer ? SeenFor + dt : 0f;
            if (SeenFor >= seenNeeded) return Result = StalkEvent.Busted;
            if (Elapsed >= maxSeconds) return Result = StalkEvent.GaveUp;
            return StalkEvent.None;
        }
    }

    // ====================================================================== task board

    /// <summary>G: the order is the catalog order (CommissionCatalog.All is indexed by the kind); new kinds go at the end.</summary>
    public enum CommissionKind { Water, Sweep, Tea, Dish, Harvest, FeedSheep, MilkCow, Till, ShearSheep, Houseplant }

    /// <summary>One kind of commission: the signal that completes it and the board label (D-19 pool, only signals that exist).</summary>
    public sealed class CommissionDef
    {
        public readonly CommissionKind Kind;
        public readonly string Id;
        /// <summary>Completing signal pattern (SignalPattern: '*' wildcard, '|' alternatives).</summary>
        public readonly string Pattern;
        /// <summary>Panel button signal (a concrete signal that matches Pattern).</summary>
        public readonly string PanelSignal;
        public readonly string Label;
        /// <summary>
        /// G: the completing signal comes at most once a day (Yunfan's served:dish: the soup bowl resets on day_tick). Once it
        /// came today — posted or not — the kind is not handed out again before the 08:00 clear.
        /// </summary>
        public readonly bool OncePerDay;

        public CommissionDef(CommissionKind kind, string id, string pattern, string panelSignal, string label, bool oncePerDay = false)
        {
            Kind = kind;
            Id = id;
            Pattern = pattern;
            PanelSignal = panelSignal;
            Label = label;
            OncePerDay = oncePerDay;
        }
    }

    public static class CommissionCatalog
    {
        public static readonly CommissionDef[] All =
        {
            new CommissionDef(CommissionKind.Water, "water", "watered:*", "watered:plot_1", "Water the field"),
            new CommissionDef(CommissionKind.Sweep, "sweep", "task_done:sweep_dust", "task_done:sweep_dust", "Sweep the floor"),   // F2b: Yunfan's own name (the old indoor_sweep is translated at the entry)
            // F1: the hand-over raises gift:<itemId> and the cup's id is tea_cup (P0 B2); the old gift:tea stays accepted.
            new CommissionDef(CommissionKind.Tea, "tea", "gift:tea_cup|gift:tea", "gift:tea_cup", "Make me a cup of tea"),
            // G: Yunfan's PlaceSpot raises served:dish once a day (bowl on the place mat)
            new CommissionDef(CommissionKind.Dish, "dish", "served:dish", "served:dish", "Cook a dish", oncePerDay: true),
            new CommissionDef(CommissionKind.Harvest, "harvest", "task_done:harvest", "task_done:harvest", "Bring in the harvest"),
            // G: Zijian raises fed:sheep / fed:cow per animal (one bell = several); fed:cow does not count for the sheep.
            new CommissionDef(CommissionKind.FeedSheep, "sheep", "fed:sheep", "fed:sheep", "Feed the sheep"),
            // G (all real, Zijian): milking (per cow per day), tilling (per plot), shearing (per sheep per day); Yunfan: the house plant
            new CommissionDef(CommissionKind.MilkCow, "milk", "milked:cow", "milked:cow", "Milk the cow"),
            new CommissionDef(CommissionKind.Till, "till", "tilled:*", "tilled:plot_1", "Till a bed in the field"),
            new CommissionDef(CommissionKind.ShearSheep, "shear", "sheared:sheep", "sheared:sheep", "Shear a sheep"),
            new CommissionDef(CommissionKind.Houseplant, "houseplant", "task_done:water_houseplant", "task_done:water_houseplant", "Water the house plant"),
        };

        public static CommissionDef Of(CommissionKind kind) => All[(int)kind];
    }

    public sealed class CommissionEntry
    {
        public CommissionKind Kind;
        public bool Done;
        public double PostedAt, DoneAt;
        public CommissionDef Def => CommissionCatalog.Of(Kind);
    }

    /// <summary>Why a commission cannot be handed out right now.</summary>
    public static class CommissionGate
    {
        /// <summary>Control 100 (danger tea) / the tea itself / a chase: nothing is handed out.</summary>
        public static bool MayPost(float control, bool teaActive, bool chaseActive) => control < 100f && !teaActive && !chaseActive;
    }

    /// <summary>
    /// The task board: at most boardCapacity lines (done lines stay until 08:00), at most maxActive unfinished, no kind twice.
    /// A signal only completes a line that is already on the board, so signals from before the posting never count.
    /// </summary>
    public sealed class CommissionBoard
    {
        readonly List<CommissionEntry> entries = new List<CommissionEntry>();
        /// <summary>G: once-a-day kinds whose signal already came today (cleared at 08:00 with the done lines).</summary>
        readonly HashSet<CommissionKind> usedToday = new HashSet<CommissionKind>();
        public int Capacity = 5;
        public int MaxActive = 3;

        public IReadOnlyList<CommissionEntry> Entries => entries;
        public int ActiveCount
        {
            get
            {
                int n = 0;
                foreach (var e in entries) if (!e.Done) n++;
                return n;
            }
        }

        public bool Has(CommissionKind kind)
        {
            foreach (var e in entries) if (e.Kind == kind) return true;
            return false;
        }

        public bool CanPost(CommissionKind kind) => entries.Count < Capacity && ActiveCount < MaxActive && !Has(kind) && !usedToday.Contains(kind);

        /// <summary>G: the signal of a once-a-day kind already came today (it cannot come again before 08:00).</summary>
        public bool UsedToday(CommissionKind kind) => usedToday.Contains(kind);

        /// <summary>The kinds that could be posted now.</summary>
        public List<CommissionKind> Postable()
        {
            var list = new List<CommissionKind>();
            foreach (var def in CommissionCatalog.All) if (CanPost(def.Kind)) list.Add(def.Kind);
            return list;
        }

        public CommissionEntry Post(CommissionKind kind, double now)
        {
            if (!CanPost(kind)) return null;
            var entry = new CommissionEntry { Kind = kind, PostedAt = now };
            entries.Add(entry);
            return entry;
        }

        /// <summary>A signal came in: the first unfinished entry whose pattern matches is done (one per signal).</summary>
        public CommissionEntry OnSignal(string signal, double now)
        {
            if (string.IsNullOrEmpty(signal)) return null;
            foreach (var def in CommissionCatalog.All)
                if (def.OncePerDay && SignalPattern.Match(def.Pattern, signal)) usedToday.Add(def.Kind);
            // One signal completes at most one line, and a done line never again: bursts (fed:* per animal, one
            // task_done:harvest per plant, repeated light_on) pay once.
            foreach (var e in entries)
            {
                if (e.Done || !SignalPattern.Match(e.Def.Pattern, signal)) continue;
                e.Done = true;
                e.DoneAt = now;
                return e;
            }
            return null;
        }

        /// <summary>08:00: completed lines go, unfinished ones stay. Returns how many were removed.</summary>
        public int ClearDone()
        {
            usedToday.Clear();   // G: a new day: once-a-day signals can come again
            return entries.RemoveAll(e => e.Done);
        }

        public void Clear()
        {
            entries.Clear();
            usedToday.Clear();
        }

        public IReadOnlyCollection<CommissionKind> UsedTodayKinds => usedToday;

        public void Restore(IEnumerable<(CommissionKind Kind, bool Done, double PostedAt, double DoneAt)> savedEntries,
            IEnumerable<CommissionKind> savedUsedToday)
        {
            entries.Clear();
            usedToday.Clear();
            if (savedEntries != null)
            {
                foreach (var item in savedEntries)
                {
                    int idx = (int)item.Kind;
                    if (idx < 0 || idx >= CommissionCatalog.All.Length) continue;
                    entries.Add(new CommissionEntry
                    {
                        Kind = item.Kind,
                        Done = item.Done,
                        PostedAt = item.PostedAt,
                        DoneAt = item.DoneAt,
                    });
                }
            }
            if (savedUsedToday != null)
                foreach (var k in savedUsedToday)
                {
                    int idx = (int)k;
                    if (idx >= 0 && idx < CommissionCatalog.All.Length) usedToday.Add(k);
                }
        }
    }

    /// <summary>What a finished commission pays (D-19: Affection and Trust up; Control not lowered unless the parameter says so).</summary>
    public struct CommissionReward
    {
        public int Affection, Trust;
        public float ControlDelta;   // negative = lower

        public static CommissionReward Compute(SocialSettings s, double elapsedSeconds, double rand01)
        {
            int lo = Math.Min(s.affectionMin, s.affectionMax), hi = Math.Max(s.affectionMin, s.affectionMax);
            int span = hi - lo + 1;
            return new CommissionReward
            {
                Affection = lo + Math.Min(span - 1, (int)(Math.Min(0.999999, Math.Max(0.0, rand01)) * span)),
                Trust = elapsedSeconds <= s.trustFastSeconds ? 2 : elapsedSeconds <= s.trustSlowSeconds ? 1 : 0,
                ControlDelta = -Math.Max(0f, s.controlReduction),
            };
        }
    }

    /// <summary>The text of the task board (TextMeshPro rich text): open lines plain, done lines green check + strikethrough.</summary>
    public static class CommissionBoardText
    {
        // U+221A (square root) is in the default TMP font; the usual check-mark glyphs are not.
        public const string Check = "√";

        public static string Format(IReadOnlyList<CommissionEntry> entries, int maxLines = 5)
        {
            var sb = new System.Text.StringBuilder("<b>Tasks</b>");
            int shown = 0;
            if (entries != null)
                foreach (var e in entries)
                {
                    if (shown++ >= maxLines) break;
                    sb.Append('\n');
                    if (e.Done) sb.Append("<color=#4CC95C>").Append(Check).Append("</color> <s><color=#7FA886>").Append(e.Def.Label).Append("</color></s>");
                    else sb.Append("- ").Append(e.Def.Label);
                }
            if (shown == 0) sb.Append("\n<color=#8A8A8A>(nothing yet)</color>");
            return sb.ToString();
        }
    }
}
