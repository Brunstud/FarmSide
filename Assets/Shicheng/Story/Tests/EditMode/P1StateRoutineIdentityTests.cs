using System.Collections.Generic;
using System.IO;
using System.Linq;
using FarmSide.Story.Identity;
using FarmSide.Story.Steps;
using NUnit.Framework;
using UnityEngine;

namespace FarmSide.Story.Tests
{
    /// <summary>P1-a: KuriStateSystem v1.1 sleep rules / identity reset / trust tiers, the daily routine, SunshineRegistry, the graveyard sync and the save migration.</summary>
    public class P1SleepAndIdentityStateTests : StoryTestBase
    {
        static NpcStateModel Free() => new NpcStateModel(new NpcStatsSettings()) { Phase = StatPhase.Free };

        /// <summary>One tick that moves the clock to 'hour' after 'passed' game hours.</summary>
        static void At(NpcStateModel m, float hour, float passed, string activity = null, float perHour = float.NaN, bool jumped = false)
        {
            m.Tick(0.1f, new NpcStateInput
            {
                Now = 0,
                Hour = Mathf.Repeat(hour, 24f),
                GameHours = passed,
                ClockJumped = jumped,
                Activity = activity,
                ActivityEnergyPerHour = perHour,
            });
        }

        /// <summary>Walk the clock from from to to in 0.05 h steps (hours computed from the start, no drift).</summary>
        static float Walk(NpcStateModel m, float from, float to, string activity = null, float perHour = float.NaN)
        {
            float span = Mathf.Repeat(to - from, 24f);
            int steps = Mathf.RoundToInt(span / 0.05f);
            float h = from;
            for (int i = 1; i <= steps; i++)
            {
                h = from + i * 0.05f;
                At(m, h, 0.05f, activity, perHour);
            }
            return Mathf.Repeat(h, 24f);
        }

        [Test]
        public void LatestBedtimeAndEnergyRulesDecideSleep()
        {
            var m = Free();
            m.Set(NpcStat.Energy, 50f, true);
            At(m, 23f, 0f);
            Assert.IsFalse(m.WantsSleep, "23:00 with energy 50: still up");
            Walk(m, 23f, 0.9f);
            Assert.IsFalse(m.WantsSleep, "00:54: still up");
            Walk(m, 0.9f, 1.1f);
            Assert.IsTrue(m.WantsSleep, "01:00 is the latest bedtime");
            Assert.AreEqual(39.5f, m.Get(NpcStat.Energy), 0.3f, "awake -5 per game hour");

            // Asleep +11 / game hour: 39.5 -> 90 after ~4.6 h, then up and she stays up (woke rested inside the window).
            Walk(m, 1.1f, 6f, "sleep", 11f);
            Assert.IsFalse(m.WantsSleep, "energy >= 90: up");
            Walk(m, 6f, 7.5f);
            Assert.IsFalse(m.WantsSleep, "no second bedtime in the same night");

            // Asleep at 07:00 with little energy: 08:00 still wakes her.
            var late = Free();
            late.Set(NpcStat.Energy, 5f, true);
            At(late, 7f, 0f);
            Assert.IsTrue(late.WantsSleep, "energy < 10");
            Walk(late, 7f, 8f, "sleep", 11f);
            Assert.IsFalse(late.WantsSleep, "the latest wake-up is 08:00");
            Assert.AreEqual(16f, late.Get(NpcStat.Energy), 0.3f);

            // A daytime nap when energy drops below 10.
            var nap = Free();
            nap.Set(NpcStat.Energy, 12f, true);
            At(nap, 14f, 0f);
            Assert.IsFalse(nap.WantsSleep);
            Walk(nap, 14f, 14.5f);
            Assert.IsTrue(nap.WantsSleep, "below 10 in the afternoon: nap");
        }

        [Test]
        public void AClockJumpIsSimulatedWithTheSleepRules()
        {
            // Player goes to bed at 22:30 and wakes at 08:30; she had energy 20 and was not asleep in this frame.
            var m = Free();
            m.Set(NpcStat.Energy, 20f, true);
            At(m, 22.5f, 0f);
            At(m, 8.5f, 10f, jumped: true);
            Assert.IsFalse(m.WantsSleep, "she is up for the good morning");
            // Awake 22:30-01:00 (-5/h: 20 -> 8.75, below 10 at the 01:00 step), asleep 01:00-08:00 (+11/h), awake again 08:00-08:30.
            Assert.AreEqual(82f, m.Get(NpcStat.Energy), 0.5f);
        }

        [Test]
        public void IdentityResetFollowsSectionSix()
        {
            // D3-A (D-04/06): trust no longer drops per identity; no control floor; death caps control / anxiety at 80.
            var s = new NpcStatsSettings();
            Assert.AreEqual(70f, s.TrustStart(5));
            Assert.AreEqual(70f, s.TrustStart(6), "D3-A: no -10 per identity");

            var m = Free();
            m.Set(NpcStat.Affection, 80f);
            m.Set(NpcStat.Trust, 90f);
            m.Set(NpcStat.Suspicion, 50f);
            m.Set(NpcStat.Detection, 40f);
            m.Set(NpcStat.Control, 70f);
            m.Set(NpcStat.Anxiety, 60f);
            m.Set(NpcStat.Energy, 33f);
            m.Set(NpcStat.Hunger, 44f);

            m.ResetForIdentity(6, 1);
            Assert.AreEqual(80f, m.Get(NpcStat.Affection), "P1-a patch: affection stays across identities");
            Assert.AreEqual(90f, m.Get(NpcStat.Trust), "D3-A: trust stays");
            Assert.AreEqual(50f, m.Get(NpcStat.Suspicion), "D3-A: suspicion keeps its history");
            Assert.AreEqual(0f, m.Get(NpcStat.Detection));
            Assert.AreEqual(60f, m.Get(NpcStat.Anxiety), "D3-A: min(60, 80)");
            Assert.AreEqual(70f, m.Get(NpcStat.Control), "D3-A: min(70, 80), no floor");
            Assert.AreEqual(33f, m.Get(NpcStat.Energy), "energy stays");
            Assert.AreEqual(44f, m.Get(NpcStat.Hunger), "hunger stays");
        }

        [Test]
        public void TrustFromAssignedTasksByTime()
        {
            var s = new NpcStatsSettings();
            Assert.AreEqual(8f, NpcStateModel.TrustForTask(s, 120f, 100f));
            Assert.AreEqual(8f, NpcStateModel.TrustForTask(s, 120f, 120f));
            Assert.AreEqual(4f, NpcStateModel.TrustForTask(s, 120f, 200f));
            Assert.AreEqual(1f, NpcStateModel.TrustForTask(s, 120f, 360f));
            Assert.AreEqual(0f, NpcStateModel.TrustForTask(s, 120f, 361f));
            Assert.AreEqual(0f, NpcStateModel.TrustForTask(s, 120f, -1f), "abandoned");

            var m = Free();
            Assert.AreEqual(4f, m.OnAssignedTaskCompleted(150f, 250f));
            Assert.AreEqual(74f, m.Get(NpcStat.Trust));
        }

        [Test]
        public void ScriptsCannotWriteLockedAffectionInEndingB()
        {
            var m = new NpcStateModel(new NpcStatsSettings()) { Phase = StatPhase.EndingB };
            var b = new Blackboard();
            b.WriteInterceptor = (k, v) => m.HandleScriptWrite(k, v, b);
            b.Add("affection", 10);
            Assert.AreEqual(20f, m.Get(NpcStat.Affection));
            Assert.AreEqual(1, Warnings.Count);
            StringAssert.Contains("locked", Warnings[0]);
        }
    }

    public class P1DailyRoutineTests : StoryTestBase
    {
        const string Csv =
            "activity,label,anim_tag,energy_rate,hunger_effect,window,weight,game_minutes,energy_per_game_hour,point\n" +
            "cook,Cooking…,,,,05-22,need,20,-6,kitchen_stove\n" +
            "eat,Eating…,,,reset,after cook,need,15,-2,dining_table\n" +
            "till,Tending the field…,,,,07-18,3,40,-8,farm_field\n" +
            "water,Tending the field…,,,,,,40,-8,farm_field\n" +
            "feed,Feeding the sheep…,,,,07-17,3,30,-6,sheep_pen\n" +
            "read,Reading…,,,,08-23,2,45,-3,study_room\n" +
            "tea,Tea time~,,,,14-22,2,30,-2,fireplace\n" +
            "stargaze,Stargazing…,,,,21-01 clear,2,40,-2,stargazing_kuri\n" +
            "sleep,Zzz…,,,,need,need,,11,study_room\n";

        static RoutineData Data(string csv = Csv)
        {
            var errors = new List<StoryError>();
            var d = new RoutineData { Activities = ActivityTable.Parse(csv, "activities.csv", errors) };
            Assert.IsEmpty(errors, string.Join("\n", errors));
            return d;
        }

        static DailyPlanner Planner(RoutineData data = null, int seed = 7) =>
            new DailyPlanner(data ?? Data(), new NpcStatsSettings(), null, seed) { MinutesPerSecond = () => 1f };

        static List<string> Ops(StoryTask t) => t.Steps.Select(s => s.Source).ToList();

        [Test]
        public void ActivityTableReadsSectionEightColumns()
        {
            var d = Data();
            Assert.IsTrue(d.Activities.TryGet("stargaze", out var star));
            Assert.IsTrue(star.HasWindow && star.NeedsClearSky);
            Assert.IsTrue(star.InWindow(23.5f) && star.InWindow(0.5f));
            Assert.IsFalse(star.InWindow(1f));
            Assert.AreEqual(2f, star.Weight);
            Assert.AreEqual(40f, star.GameMinutes);
            Assert.AreEqual(-2f, star.EnergyPerHour);
            Assert.AreEqual("stargazing_kuri", star.Point);
            Assert.IsTrue(d.Activities.TryGet("cook", out var cook));
            Assert.AreEqual(0f, cook.Weight, "need-driven");
            Assert.IsTrue(d.Activities.TryGet("water", out var water));
            Assert.IsFalse(water.HasWindow, "same row as till in section 8: never picked on its own");
            Assert.IsTrue(d.Activities.TryGet("sleep", out var sleep));
            Assert.IsTrue(float.IsNaN(sleep.GameMinutes));
            Assert.AreEqual(11f, sleep.EnergyPerHour);

            var errors = new List<StoryError>();
            ActivityTable.Parse("activity,label,anim_tag,energy_rate,hunger_effect,window,weight\nx,X,,,,7-x,2\ny,Y,,,,07-18,-1\n", "a.csv", errors);
            Assert.AreEqual(2, errors.Count, string.Join("\n", errors));

            // Old files without the new columns still load (energy_rate x 60 per game hour).
            var old = ActivityTable.Parse("activity,label,anim_tag,energy_rate,hunger_effect\ntill,T,,-0.3,\n", "old.csv", errors);
            Assert.AreEqual(-18f, old.ByName["till"].EnergyPerHour, 1e-4f);
        }

        [Test]
        public void NeedsComeFirst()
        {
            var p = Planner();
            var sleep = p.Choose(23f, true, 20f, 30f);
            Assert.AreEqual(DailyPlanner.SleepKey, sleep.Id);
            CollectionAssert.AreEqual(new[] { "goto study_room", "hold sleep" }, Ops(sleep));
            Assert.AreSame(sleep, p.Choose(3f, true, 90f, 30f), "same task while asleep");

            var food = p.Choose(12f, false, 80f, 30f);
            Assert.AreEqual(DailyPlanner.FoodKey, food.Id);
            CollectionAssert.AreEqual(new[] { "goto kitchen_stove", "act cook 20", "goto dining_table", "act eat 15" }, Ops(food));
            Assert.AreSame(food, p.Choose(12.2f, false, 0f, 30f));
            p.OnTaskFinished(food);

            var night = Planner();
            var t = night.Choose(22.5f, false, 90f, 30f);
            Assert.AreNotEqual(DailyPlanner.FoodKey, t.Id, "no cooking 22:00-05:00");
            Assert.AreEqual("read", night.CurrentActivity, "22:30 without a clear sky check: read or stargaze");
        }

        [Test]
        public void PicksByWindowAndWeightAndNeverTwiceInARow()
        {
            var p = Planner(seed: 123);
            string last = null;
            var seen = new HashSet<string>();
            for (int i = 0; i < 60; i++)
            {
                var t = p.Choose(15f, false, 20f, 30f);
                Assert.IsNotNull(t);
                Assert.AreSame(t, p.Choose(15.1f, false, 20f, 30f), "kept until it finishes");
                string a = p.CurrentActivity;
                Assert.AreNotEqual(last, a, "never the same activity twice in a row");
                CollectionAssert.Contains(new[] { "till", "feed", "read", "tea" }, a, "inside its window at 15:00");
                seen.Add(a);
                last = a;
                p.OnTaskFinished(t);
            }
            Assert.AreEqual(4, seen.Count);

            var one = Planner();
            var till = one.Choose(10f, false, 20f, 30f);
            var acts = till.Steps.OfType<ActStep>().ToList();
            Assert.AreEqual(1, acts.Count);
            Assert.AreEqual(one.CurrentActivity, acts[0].Activity);
            Assert.IsInstanceOf<GotoStep>(till.Steps[0]);
        }

        [Test]
        public void DurationsAreGameMinutesAtTheClockSpeed()
        {
            var p = new DailyPlanner(Data("activity,label,anim_tag,energy_rate,hunger_effect,window,weight,game_minutes,energy_per_game_hour,point\nread,R,,,,08-23,2,45,-3,study_room\n"),
                new NpcStatsSettings(), null, 1) { MinutesPerSecond = () => 0.5f };
            var t = p.Choose(10f, false, 20f, 30f);
            Assert.AreEqual(90f, t.Steps.OfType<ActStep>().Single().Seconds, 1e-3f, "45 game minutes at 0.5 min/s");
        }

        [Test]
        public void OnlyRepeatsWhenNothingElseFitsAndWaitsWhenNothingFits()
        {
            var p = Planner();
            p.ClearSky = () => false;
            var a = p.Choose(22.5f, false, 20f, 30f);
            Assert.AreEqual("read", p.CurrentActivity, "no stars without a clear sky");
            p.OnTaskFinished(a);
            p.Choose(22.6f, false, 20f, 30f);
            Assert.AreEqual("read", p.CurrentActivity, "the only option may repeat");

            var early = Planner();
            Assert.IsNull(early.Choose(6f, false, 20f, 30f), "06:00: nothing in its window yet");
            Assert.AreEqual("nothing available", early.Reason);
        }

        [Test]
        public void InvitesBeforeTeaWhenClose()
        {
            var data = Data("activity,label,anim_tag,energy_rate,hunger_effect,window,weight,game_minutes,energy_per_game_hour,point\ntea,T,,,,14-22,2,30,-2,fireplace\n");
            var invite = new StoryTask { Id = "routine_invite_tea", Priority = TaskPriority.Routine };
            var s = new NpcStatsSettings { inviteChance = 1f };
            var p = new DailyPlanner(data, s, null, 3) { MinutesPerSecond = () => 1f, FindTask = id => id == invite.Id ? invite : null };

            var close = p.Choose(15f, false, 20f, 70f);
            Assert.IsTrue(p.Inviting);
            Assert.AreEqual("routine_invite_tea", ((CallStep)close.Steps[0]).TaskId);
            Assert.AreEqual("goto fireplace", close.Steps[1].Source);
            p.OnTaskFinished(close);

            var distant = p.Choose(15f, false, 20f, 66f);
            Assert.IsFalse(p.Inviting, "below 67: no invitation");
            Assert.IsInstanceOf<GotoStep>(distant.Steps[0]);
            p.OnTaskFinished(distant);

            s.inviteChance = 0f;
            p.Choose(15f, false, 20f, 90f);
            Assert.IsFalse(p.Inviting, "the 50% roll");
        }

        [Test]
        public void ShippedRoutineTableAndInvitations()
        {
            const string dataFolder = "Assets/Shicheng/Story/Data";
            var errors = new List<StoryError>();
            var table = ActivityTable.Parse(File.ReadAllText(Path.Combine(dataFolder, "activities.csv")), "activities.csv", errors);
            Assert.IsEmpty(errors, string.Join("\n", errors));
            var expected = new Dictionary<string, (float weight, float minutes, float perHour, string point)>
            {
                { "till", (3f, 40f, -8f, "farm_field") }, { "feed", (3f, 30f, -6f, "sheep_pen") }, { "sweep", (2f, 30f, -6f, "living_room") },
                { "read", (2f, 45f, -3f, "study_room") }, { "tea", (2f, 30f, -2f, "fireplace") }, { "tend_graves", (1f, 30f, -4f, "cemetery") },
                { "stargaze", (2f, 40f, -2f, "stargazing_kuri") },
            };
            foreach (var kv in expected)
            {
                var a = table.ByName[kv.Key];
                Assert.AreEqual(kv.Value.weight, a.Weight, kv.Key);
                Assert.AreEqual(kv.Value.minutes, a.GameMinutes, kv.Key);
                Assert.AreEqual(kv.Value.perHour, a.EnergyPerHour, kv.Key);
                Assert.AreEqual(kv.Value.point, a.Point, kv.Key);
                Assert.IsFalse(a.Label.Contains("[") || a.Label.Contains("]"), "English label without brackets");
            }
            Assert.AreEqual(11f, table.ByName["sleep"].EnergyPerHour);
            Assert.AreEqual(-6f, table.ByName["cook"].EnergyPerHour);

            var lib = new StoryLibrary();
            lib.AddScript("reactions.story", File.ReadAllText(Path.Combine(dataFolder, "Scripts/reactions.story")));
            lib.LoadLines(File.ReadAllText(Path.Combine(dataFolder, "lines.csv")), "lines.csv");
            foreach (var id in new[] { "routine_invite_tea", "routine_invite_stargaze" })
            {
                var t = lib.Find(id);
                Assert.IsNotNull(t, id);
                Assert.AreEqual(TaskPriority.Routine, t.Priority, "call only");
            }
            var invites = lib.InlineLines.Where(l => l.Id.StartsWith("L_r_invite_")).ToList();
            Assert.AreEqual(2, invites.Count);
            foreach (var l in invites)
            {
                Assert.IsNotEmpty(l.Tone, l.Id);
                Assert.IsFalse(TtsScript.CleanText(l.Text).Any(c => c >= 0x4E00 && c <= 0x9FFF), l.Id + " is English");
            }
            Assert.IsNull(lib.Find("react_longing"), "longing was removed (P2: check-in system)");
        }
    }

    public class P1IdentityTests : StoryTestBase
    {
        static readonly string[] Names =
        {
            "Ana", "Ben", "Chen", "Dara", "Eli", "Femi", "Gus", "Hana", "Ivo", "Jun", "Kai", "Lena", "Mio", "Nils", "Omar",
            "Pia", "Quinn", "Ravi", "Sami", "Tomo", "Uma", "Vera", "Wim", "Xia", "Yuki", "Zane", "Aiko", "Bo", "Cleo", "Dev",
            "Emre", "Finn", "Gael", "Hugo", "Ines", "Jae", "Kofi", "Lior", "Mira", "Noor",
        };

        sealed class FakeGraveyard : IGraveSink
        {
            public readonly List<string> Calls = new List<string>();
            public int Capacity = 100;
            int used;
            public void Reset(int seed) { used = 0; Calls.Add("reset " + seed); }
            public void SetFixedNames(string mainName, IReadOnlyList<string> smallNames) => Calls.Add($"fixed {mainName}: {string.Join(",", smallNames)}");
            public bool AddGrave(string name)
            {
                bool slot = used < Capacity;
                if (slot) used++;
                Calls.Add((slot ? "grave " : "memorial ") + name);
                return slot;
            }
        }

        [Test]
        public void PoolIsShuffledPerSeedWithoutSora()
        {
            var a = new SunshineIdentity(Names.Concat(new[] { "Sora", "sora", " Ana " }), 42);
            var b = new SunshineIdentity(Names, 42);
            var c = new SunshineIdentity(Names, 43);
            Assert.AreEqual(Names.Length, a.Pool.Count, "Sora and duplicates dropped");
            CollectionAssert.DoesNotContain(a.Pool, "Sora");
            CollectionAssert.AreEqual(b.Pool, a.Pool.Where(n => n != "Sora").ToList(), "same seed, same order");
            CollectionAssert.AreNotEqual(b.Pool, c.Pool, "another run, another order");
            CollectionAssert.AreEquivalent(Names, b.Pool);

            Assert.AreEqual(3, b.Predecessors.Count);
            CollectionAssert.AreEqual(new[] { DeathCause.Tea, DeathCause.Tea, DeathCause.Chase1 }, b.Predecessors.Select(r => r.Cause));
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, b.Predecessors.Select(r => r.Index));
            CollectionAssert.AreEqual(b.Pool.Take(3), b.Predecessors.Select(r => r.Name), "#1-#3 from the pool");
            Assert.AreEqual(5, b.CurrentIndex, "the player is #5");
            Assert.AreEqual(b.Pool[3], b.CurrentName);
        }

        [Test]
        public void DeathsTakeTheNextNameAndThePoolRepeats()
        {
            var id = new SunshineIdentity(new[] { "A", "B", "C", "D", "E" }, 9);
            var changed = new List<string>();
            var died = new List<IdentityRecord>();
            id.IdentityChanged += r => changed.Add(r.CurrentName);
            id.DeathRecorded += died.Add;
            string first = id.CurrentName;

            var r1 = id.RecordDeath(DeathCause.Tea);
            Assert.AreEqual(first, r1.Name);
            Assert.AreEqual(5, r1.Index);
            Assert.AreEqual(6, id.CurrentIndex);
            Assert.AreEqual(id.Pool[4], id.CurrentName);
            id.RecordDeath(DeathCause.Chase1);
            Assert.AreEqual(id.Pool[0], id.CurrentName, "used up: the pool starts again");
            id.RecordDeath(DeathCause.Tea);
            id.RecordDeath(DeathCause.Finale);

            Assert.AreEqual(2, id.TeaDeaths);
            Assert.AreEqual(1, id.Chase1Deaths);
            Assert.AreEqual(1, id.FinaleDeaths);
            Assert.AreEqual(4, id.History.Count);
            Assert.AreEqual(4, died.Count);
            Assert.AreEqual(4, changed.Count);
            Assert.AreEqual(9, id.CurrentIndex);
            CollectionAssert.AreEqual(id.History.Select(h => h.Name), id.DeadNames());
        }

        [Test]
        public void SnapshotRestoresTheRun()
        {
            var id = new SunshineIdentity(Names, 77);
            id.RecordDeath(DeathCause.Tea);
            id.RecordDeath(DeathCause.Chase1);
            var snap = id.Capture();

            var back = SunshineIdentity.Restore(Names, snap);
            Assert.AreEqual(id.Seed, back.Seed);
            Assert.AreEqual(id.CurrentName, back.CurrentName);
            Assert.AreEqual(id.CurrentIndex, back.CurrentIndex);
            CollectionAssert.AreEqual(id.PredecessorNames(), back.PredecessorNames());
            CollectionAssert.AreEqual(id.DeadNames(), back.DeadNames());
            Assert.AreEqual(1, back.TeaDeaths);
            back.RecordDeath(DeathCause.Tea);
            id.RecordDeath(DeathCause.Tea);
            Assert.AreEqual(id.CurrentName, back.CurrentName, "the pool continues where it stopped");
        }

        [Test]
        public void NamePoolFileAndParser()
        {
            var parsed = SunshineRegistry.ParseNames("name,origin\n# comment\nAna,Spain\n\n Ben \nSora,Japan\nana,x\n\"Chen\",China\n");
            CollectionAssert.AreEqual(new[] { "Ana", "Ben", "Chen" }, parsed);

            var shipped = SunshineRegistry.ParseNames(File.ReadAllText("Assets/Shicheng/Story/Resources/SunshineNames.csv"));
            Assert.GreaterOrEqual(shipped.Count, 40);
            CollectionAssert.DoesNotContain(shipped.Select(n => n.ToLowerInvariant()), "sora");
            Assert.IsTrue(shipped.All(n => n.Length >= 2 && n.Length <= SunshineRegistry.MaxNameLength));
            Assert.Greater(shipped.Count(n => n.Length <= 5), shipped.Count * 0.8f, "mostly 2-5 letters");
            CollectionAssert.AreEquivalent(SunshineIdentity.Clean(SunshineRegistry.BuiltInNames), shipped, "the built-in fallback matches the file");
        }

        [Test]
        public void GraveyardFullSyncThenOneGravePerDeath()
        {
            var id = new SunshineIdentity(Names, 5);
            var g = new FakeGraveyard();
            var sync = new GraveyardSync();
            sync.Attach(g, id);
            var p = id.PredecessorNames();
            CollectionAssert.AreEqual(new[] { "reset 5", $"fixed Sora: {p[0]},{p[1]},{p[2]}" }, g.Calls);

            var r = id.RecordDeath(DeathCause.Tea);
            sync.OnDeath(r);
            Assert.AreEqual("grave " + r.Name, g.Calls.Last());
            Assert.AreEqual(1, sync.Placed);
        }

        [Test]
        public void ALateGraveyardGetsEveryDeathInOrder()
        {
            var id = new SunshineIdentity(Names, 8);
            var sync = new GraveyardSync();
            var r1 = id.RecordDeath(DeathCause.Tea);
            sync.OnDeath(r1);   // no graveyard yet: nothing happens
            var r2 = id.RecordDeath(DeathCause.Chase1);
            var r3 = id.RecordDeath(DeathCause.Finale);

            var g = new FakeGraveyard { Capacity = 2 };
            sync.Attach(g, id);
            CollectionAssert.AreEqual(new[]
            {
                "reset 8", "fixed Sora: " + string.Join(",", id.PredecessorNames()),
                "grave " + r1.Name, "grave " + r2.Name, "memorial " + r3.Name,
            }, g.Calls);
            Assert.AreEqual(2, sync.Placed);
            Assert.AreEqual(1, sync.OnMemorial, "full: the memorial stone takes it");

            // Re-registering (scene reload) replays the same calls.
            var again = new FakeGraveyard { Capacity = 2 };
            sync.Attach(again, id);
            CollectionAssert.AreEqual(g.Calls, again.Calls);
        }

        [Test]
        public void EveryDeathResetsTheStateForTheNextSunshine()
        {
            var id = new SunshineIdentity(Names, 1);
            var m = new NpcStateModel(new NpcStatsSettings()) { Phase = StatPhase.Free };
            id.IdentityChanged += run => m.ResetForIdentity(run.CurrentIndex, run.TeaDeaths);

            // D3-A (D-06): every death caps control / anxiety at 80; trust and suspicion stay; no floor.
            m.Set(NpcStat.Suspicion, 80f);
            m.Set(NpcStat.Control, 100f);
            id.RecordDeath(DeathCause.Tea);
            Assert.AreEqual(70f, m.Get(NpcStat.Trust), "#6: trust stays");
            Assert.AreEqual(80f, m.Get(NpcStat.Control), "min(100, 80)");
            id.RecordDeath(DeathCause.Chase1);
            Assert.AreEqual(70f, m.Get(NpcStat.Trust), "#7: trust stays");
            Assert.AreEqual(80f, m.Get(NpcStat.Control), "already at the cap");
            id.RecordDeath(DeathCause.Tea);
            Assert.AreEqual(80f, m.Get(NpcStat.Control));
            Assert.AreEqual(80f, m.Get(NpcStat.Suspicion), "suspicion keeps its history");
        }
    }

    public class P1SaveMigrationTests : StoryTestBase
    {
        static (Director dir, Blackboard board, NpcStateModel state) World()
        {
            var board = new Blackboard();
            var state = new NpcStateModel(new NpcStatsSettings());
            board.WriteInterceptor = (k, v) => state.HandleScriptWrite(k, v, board);
            var dir = new Director(new StoryLibrary(), board, new FakeActor());
            return (dir, board, state);
        }

        [Test]
        public void VersionOneStatsAreMigrated()
        {
            var w = World();
            var data = new StorySaveData { version = 1 };
            data.stats.Add(new SaveStat { name = "energy", value = 40f });
            data.stats.Add(new SaveStat { name = "trust", value = 25f });
            data.stats.Add(new SaveStat { name = "suspicion", value = 12f });
            data.stats.Add(new SaveStat { name = "longing", value = 80f });
            data.stats.Add(new SaveStat { name = "mood", value = 60f });
            data.stats.Add(new SaveStat { name = "detection", value = 0f });
            data.stats.Add(new SaveStat { name = "mask_crack", value = 10f });
            StorySave.Apply(data, w.dir, w.board, w.state, null, null);

            Assert.AreEqual(40f, w.state.Get(NpcStat.Energy));
            Assert.AreEqual(25f, w.state.Get(NpcStat.Trust), "saved values win (forced)");
            Assert.AreEqual(12f, w.state.Get(NpcStat.Suspicion));
            Assert.AreEqual(20f, w.state.Get(NpcStat.Affection), "P1-a patch: not in the file -> the run's current affection");
            Assert.AreEqual(0f, w.state.Get(NpcStat.Control), "new stat: default (floor)");
            Assert.AreEqual(0f, w.state.Get(NpcStat.Anxiety), "new stat: default");
            Assert.AreEqual(20f, w.state.Get(NpcStat.Hunger), "missing: default");
            Assert.IsTrue(Warnings.Any(m => m.Contains("dropped old stat(s) longing, mood, mask_crack")), string.Join("\n", Warnings));
            Assert.IsTrue(Warnings.Any(m => m.Contains("no value for") && m.Contains("control") && !m.Contains("affection")), string.Join("\n", Warnings));
            Assert.AreEqual(40f, w.board.GetFloat("energy"), 1e-3f, "mirrored");
        }

        [Test]
        public void VersionTwoKeepsTheIdentityAndTheStats()
        {
            Assert.AreEqual(2, StorySave.CurrentVersion);
            var names = new[] { "A", "B", "C", "D", "E", "F", "G" };
            var run = new SunshineIdentity(names, 11);
            run.RecordDeath(DeathCause.Tea);

            var w = World();
            w.state.ResetForIdentity(run.CurrentIndex, run.TeaDeaths);
            w.state.Set(NpcStat.Control, 35f);
            w.state.Set(NpcStat.Affection, 50f);
            var data = StorySave.Capture(w.dir, w.board, w.state, null, null, identity: run);
            Assert.IsTrue(data.hasIdentity);
            Assert.AreEqual(8, data.stats.Count, "mood is not saved");
            Assert.IsFalse(data.stats.Any(s => s.name == "mood"));
            Assert.AreEqual(0f, data.controlFloor, "D3-A: no control floor any more (field kept, ignored)");
            Assert.AreEqual(1, data.identity.history.Count);

            var w2 = World();
            SunshineIdentity restored = null;
            StorySave.Apply(data, w2.dir, w2.board, w2.state, null, null, snap => restored = SunshineIdentity.Restore(names, snap));
            Assert.IsNotNull(restored);
            Assert.AreEqual(run.CurrentName, restored.CurrentName);
            Assert.AreEqual(6, restored.CurrentIndex);
            Assert.AreEqual(1, restored.TeaDeaths);
            Assert.AreEqual(35f, w2.state.Get(NpcStat.Control));
            Assert.AreEqual(50f, w2.state.Get(NpcStat.Affection));
            Assert.AreEqual(70f, w2.state.Get(NpcStat.Trust), "D3-A: #6 keeps the trust (no -10)");
        }

        [Test]
        public void ShippedDataUsesTheNewKeys()
        {
            const string dataFolder = "Assets/Shicheng/Story/Data";
            var errors = new List<StoryError>();
            var table = RewardTable.Parse(File.ReadAllText(Path.Combine(dataFolder, "rewards.csv")), "rewards.csv", errors);
            Assert.IsEmpty(errors, string.Join("\n", errors));
            Assert.IsFalse(table.LegacyColumns);
            Assert.IsFalse(table.Rules.Any(r => r.Pattern == "story:caught"), "caught writes suspicion by behaviour now");
            Assert.IsTrue(table.Rules.All(r => r.Trust >= 0f && r.Suspicion >= 0f), "one-way stats cannot be lowered");

            foreach (var file in new[] { "Scripts/reactions.story", "Scripts/day1.story" })
            {
                var code = File.ReadAllLines(Path.Combine(dataFolder, file)).Select(l => l.Split('#')[0]);
                Assert.IsFalse(code.Any(l => l.Contains("longing") || l.Contains("mask_crack")), file + " still uses a removed key");
            }
            var day1 = File.ReadAllText(Path.Combine(dataFolder, "Scripts/day1.story"));
            StringAssert.DoesNotContain("var affection", day1, "affection is the state stat now");
            StringAssert.Contains("reward affection", day1);
        }
    }
}
