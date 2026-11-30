using System.Collections.Generic;
using System.IO;
using System.Linq;
using FarmSide.Story.Identity;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>
    /// V0.5 S3 (pure logic): earlier Sunshines (2M + 2F; #4 Sora female &amp; excluded from basement chasers; #1-#3 = 2M + 1F),
    /// explicit sex name pool (no guessing from spelling), ~1:1 draw balance from #5 on, seed determinism, and persistence
    /// round trip across death, respawn, save and load.
    /// </summary>
    public class S3AvatarTests : StoryTestBase
    {
        sealed class RecordingGraveSink : IGraveSink
        {
            public string Main;
            public readonly List<string> Small = new List<string>();
            public readonly List<string> Graves = new List<string>();

            public void Reset(int seed)
            {
                Main = null;
                Small.Clear();
                Graves.Clear();
            }

            public void SetFixedNames(string mainName, IReadOnlyList<string> smallNames)
            {
                Main = mainName;
                Small.Clear();
                Small.AddRange(smallNames);
            }

            public bool AddGrave(string name)
            {
                Graves.Add(name);
                return true;
            }
        }

        [Test]
        public void EarlierFourAreTwoMaleTwoFemaleAndBasementStartsTwoMaleOneFemaleWithoutSora()
        {
            Assert.AreEqual("Assets/Shicheng/Characters/Player.vrm", SunshineAvatar.MaleVrmPath);
            Assert.AreEqual("Assets/Shicheng/Characters/Plaxer.vrm", SunshineAvatar.FemaleVrmPath);
            Assert.AreEqual(SunshineSex.Female, SunshineIdentity.FixedSex);
            Assert.AreEqual(SunshineAvatar.FemaleVrmPath, SunshineIdentity.FixedModel);

            var femaleSlotHits = new int[3];
            for (int seed = 1; seed <= 120; seed++)
            {
                var run = new SunshineIdentity(SunshineRegistry.BuiltInEntries, seed);

                var earlier = run.EarlierSunshines();
                Assert.AreEqual(4, earlier.Count);
                Assert.AreEqual(2, earlier.Count(p => p.Sex == SunshineSex.Male), "4 earlier Sunshines: 2 Male");
                Assert.AreEqual(2, earlier.Count(p => p.Sex == SunshineSex.Female), "4 earlier Sunshines: 2 Female");
                Assert.AreEqual("Sora", earlier[3].Name);
                Assert.AreEqual(4, earlier[3].Index);
                Assert.AreEqual(SunshineSex.Female, earlier[3].Sex);
                Assert.AreEqual(SunshineAvatar.FemaleVrmPath, earlier[3].Model);

                Assert.AreEqual(3, run.Predecessors.Count, "basement starts with 3 predecessors");
                Assert.AreEqual(2, run.Predecessors.Count(p => p.Sex == SunshineSex.Male));
                Assert.AreEqual(1, run.Predecessors.Count(p => p.Sex == SunshineSex.Female));
                for (int i = 0; i < 3; i++)
                {
                    if (run.Predecessors[i].Sex == SunshineSex.Female) femaleSlotHits[i]++;
                    Assert.AreEqual(SunshineAvatar.ModelPath(run.Predecessors[i].Sex), run.Predecessors[i].Model);
                }

                var roster = FinaleRoster.Build(run, new FinaleRosterLimits());
                Assert.AreEqual(3, roster.Count);
                CollectionAssert.DoesNotContain(roster.Select(r => r.Name), "Sora", "Sora is never a basement death model");
                Assert.AreEqual(2, roster.Count(r => r.Sex == SunshineSex.Male && r.Model == SunshineAvatar.MaleVrmPath));
                Assert.AreEqual(1, roster.Count(r => r.Sex == SunshineSex.Female && r.Model == SunshineAvatar.FemaleVrmPath));

                var wall = FinaleRoster.WallNames(run);
                Assert.AreEqual(4, wall.Count);
                Assert.AreEqual("Sora", wall[3].Name);
                Assert.IsFalse(wall[3].Crossed);
                Assert.AreEqual(SunshineSex.Female, wall[3].Sex);
            }

            Assert.IsTrue(femaleSlotHits.All(n => n > 10), "any of #1/#2/#3 can be the female predecessor depending on seed");
        }

        [Test]
        public void FromFifthSunshineDrawsAreBalancedOneToOneAndDeterministicPerSeed()
        {
            var runA = new SunshineIdentity(SunshineRegistry.BuiltInEntries, 2026);
            var runB = new SunshineIdentity(SunshineRegistry.BuiltInEntries, 2026);
            var runC = new SunshineIdentity(SunshineRegistry.BuiltInEntries, 2027);

            Assert.AreEqual(runA.CurrentProfile, runB.CurrentProfile);
            CollectionAssert.AreEqual(runA.Predecessors, runB.Predecessors);

            // 42 draws (#5..#46) exhaust the remaining shipped pool after #1-#3: exact 21 Male + 21 Female.
            var seqA = new List<SunshineProfile>();
            var seqB = new List<SunshineProfile>();
            var seqC = new List<SunshineProfile>();
            bool sawSameSexPair = false;
            for (int i = 0; i < 42; i++)
            {
                seqA.Add(runA.CurrentProfile);
                seqB.Add(runB.CurrentProfile);
                seqC.Add(runC.CurrentProfile);
                if (i > 0 && seqA[i].Sex == seqA[i - 1].Sex) sawSameSexPair = true;
                if ((i + 1) % 2 == 0)
                {
                    int half = (i + 1) / 2;
                    Assert.AreEqual(half, seqA.Count(p => p.Sex == SunshineSex.Male), $"exact 1:1 at draw {i + 1}");
                    Assert.AreEqual(half, seqA.Count(p => p.Sex == SunshineSex.Female), $"exact 1:1 at draw {i + 1}");
                }
                runA.RecordDeath(DeathCause.Finale);
                runB.RecordDeath(DeathCause.Finale);
                runC.RecordDeath(DeathCause.Finale);
            }

            CollectionAssert.AreEqual(seqA, seqB, "same seed reproduces exact name + sex + model sequence");
            CollectionAssert.AreNotEqual(seqA, seqC, "different seed produces a different draw order");
            Assert.IsTrue(sawSameSexPair, "randomized pairs allow MM/FF adjacency rather than rigid M-F-M-F alternation");

            // Continue past wrap-around to 100 draws total from #5 onward: stays ~1:1.
            for (int i = 42; i < 100; i++)
            {
                seqA.Add(runA.CurrentProfile);
                runA.RecordDeath(DeathCause.Finale);
            }
            int males100 = seqA.Count(p => p.Sex == SunshineSex.Male);
            Assert.That(males100, Is.InRange(48, 52), "100 draws from #5 stay ~1:1 across pool wrap-around");

            // Across 400 seeds, #5 itself is ~1:1.
            int fifthFemale = 0;
            for (int seed = 100; seed < 500; seed++)
                if (new SunshineIdentity(SunshineRegistry.BuiltInEntries, seed).CurrentSex == SunshineSex.Female)
                    fifthFemale++;
            Assert.That(fifthFemale, Is.InRange(160, 240), $"#5 female count across 400 seeds = {fifthFemale}");
        }

        [Test]
        public void NamePoolRequiresExplicitSexWithoutGuessingAndMatchesShippedCsv()
        {
            const string mixed = "name,sex,origin\n# comment\nAna,Spain\nBen\nKai,Unknown,Hawaii\nSora,F,Japan\nJun,F,Korea\nChen,M,China\n\"Lior\",female,Israel\n";
            var parsed = SunshineRegistry.ParseEntries(mixed, "test");
            CollectionAssert.AreEqual(
                new[]
                {
                    new NamePoolEntry("Jun", SunshineSex.Female),
                    new NamePoolEntry("Chen", SunshineSex.Male),
                    new NamePoolEntry("Lior", SunshineSex.Female),
                },
                parsed,
                "rows missing explicit M/F sex (e.g. 'Ana,Spain', 'Ben') are rejected rather than guessed from spelling");
            Assert.GreaterOrEqual(Warnings.Count, 3);

            string csvPath = "Assets/Shicheng/Story/Resources/SunshineNames.csv";
            if (File.Exists(csvPath))
            {
                var shipped = SunshineRegistry.ParseEntries(File.ReadAllText(csvPath), "SunshineNames");
                CollectionAssert.AreEqual(SunshineRegistry.BuiltInEntries, shipped, "shipped CSV and BuiltInEntries match in name and explicit sex");
                Assert.AreEqual(23, shipped.Count(e => e.Sex == SunshineSex.Male));
                Assert.AreEqual(22, shipped.Count(e => e.Sex == SunshineSex.Female));
            }
        }

        [Test]
        public void PersistenceRoundTripKeepsSameRecordAcrossDeathRespawnSaveAndLoad()
        {
            var run = new SunshineIdentity(SunshineRegistry.BuiltInEntries, 909);
            var fifthAlive = run.CurrentProfile;
            Assert.AreEqual(5, fifthAlive.Index);
            Assert.AreEqual(SunshineAvatar.ModelPath(fifthAlive.Sex), fifthAlive.Model);

            // 1) Save while #5 is alive (before any player death), round-trip through Snapshot, then kill #5.
            var snapAlive = CloneSnapshot(run.Capture());
            var restoredAlive = SunshineIdentity.Restore(SunshineRegistry.BuiltInEntries, snapAlive);
            Assert.AreEqual(fifthAlive, restoredAlive.CurrentProfile, "generated name + sex + model survives save/load while alive");
            CollectionAssert.AreEqual(run.Predecessors, restoredAlive.Predecessors);

            var dead5Orig = run.RecordDeath(DeathCause.Tea);
            var dead5Restored = restoredAlive.RecordDeath(DeathCause.Tea);
            Assert.AreEqual(fifthAlive, dead5Orig.Profile, "death record uses the exact pre-generated profile of #5");
            Assert.AreEqual(dead5Orig, dead5Restored);
            Assert.AreEqual(run.CurrentProfile, restoredAlive.CurrentProfile, "#6 respawn stays in lockstep after load");

            // 2) Record Chase1 (#6) and Finale (#7) deaths, then round-trip even if the pool's sexes were later inverted.
            var sixthAlive = run.CurrentProfile;
            run.RecordDeath(DeathCause.Chase1);
            var seventhAlive = run.CurrentProfile;
            run.RecordDeath(DeathCause.Finale);
            var eighthAlive = run.CurrentProfile;

            var invertedPool = SunshineRegistry.BuiltInEntries
                .Select(e => new NamePoolEntry(e.Name, e.Sex == SunshineSex.Male ? SunshineSex.Female : SunshineSex.Male))
                .ToArray();
            var snapAfterDeaths = CloneSnapshot(run.Capture());
            var loaded = SunshineIdentity.Restore(invertedPool, snapAfterDeaths);

            CollectionAssert.AreEqual(run.Predecessors, loaded.Predecessors, "saved predecessor records win over pool changes");
            CollectionAssert.AreEqual(run.History, loaded.History, "saved death history records win over pool changes");
            Assert.AreEqual(eighthAlive, loaded.CurrentProfile, "saved living Sunshine record wins over pool changes");

            // 3) Verify graveyard, roster (death models), name wall, and profile lookup all read the exact same records.
            var grave = new RecordingGraveSink();
            new GraveyardSync().Attach(grave, loaded);
            Assert.AreEqual("Sora", grave.Main);
            CollectionAssert.AreEqual(loaded.Predecessors.Select(p => p.Name), grave.Small);
            CollectionAssert.AreEqual(new[] { fifthAlive.Name, sixthAlive.Name, seventhAlive.Name }, grave.Graves);

            var roster = FinaleRoster.Build(loaded, new FinaleRosterLimits());
            var wall = FinaleRoster.WallNames(loaded);
            foreach (var idx in new[] { 1, 2, 3, 5, 6, 7 })
            {
                Assert.IsTrue(loaded.TryGetProfile(idx, out var profile));
                var onWall = wall.Single(w => w.Index == idx);
                Assert.AreEqual(profile.Name, onWall.Name);
                Assert.AreEqual(profile.Sex, onWall.Sex);
                Assert.AreEqual(profile.Model, onWall.Model);

                var onRobot = roster.Single(r => r.SourceIndex == idx);
                Assert.AreEqual(profile.Name, onRobot.Name);
                Assert.AreEqual(profile.Sex, onRobot.Sex);
                Assert.AreEqual(profile.Model, onRobot.Model);
            }
            Assert.IsTrue(loaded.TryGetProfile(4, out var sora));
            Assert.AreEqual(SunshineIdentity.FixedProfile, sora);
            Assert.IsTrue(loaded.TryGetProfile(8, out var current));
            Assert.AreEqual(eighthAlive, current);
        }

        static IdentitySnapshot CloneSnapshot(IdentitySnapshot src) => new IdentitySnapshot
        {
            seed = src.seed,
            cursor = src.cursor,
            currentName = src.currentName,
            currentIndex = src.currentIndex,
            hasCurrentSex = src.hasCurrentSex,
            currentSex = src.currentSex,
            currentModel = src.currentModel,
            predecessors = new List<string>(src.predecessors),
            predecessorRecords = new List<IdentityRecord>(src.predecessorRecords),
            history = new List<IdentityRecord>(src.history),
        };
    }
}
