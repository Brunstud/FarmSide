using System.Collections.Generic;
using System.Globalization;
using System.Text;
using FarmSide.Story.Steps;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>Scriptable GameClock stand-in: time only moves when the test says so.</summary>
    public sealed class FakeClock : IClockDevice
    {
        public readonly List<string> Log = new List<string>();
        public bool Available { get; set; } = true;
        public float Hour { get; set; } = 6f;
        public bool Flowing { get; set; }
        public float MinutesPerSecond { get; set; } = 1f;

        static string N(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        public void JumpTo(float hour, float seconds)
        {
            Log.Add($"jump {N(hour)} {N(seconds)}");
            Hour = hour;
        }

        public void StartFlow(float minutesPerSecond)
        {
            Log.Add($"start {N(minutesPerSecond)}");
            MinutesPerSecond = minutesPerSecond;
            Flowing = true;
        }

        public void StopFlow()
        {
            Log.Add("stop");
            Flowing = false;
        }
    }

    public abstract class P3aTestBase : StoryTestBase
    {
        protected static Director MakeDirector(string script, FakeActor actor, Blackboard board, StoryClock clock = null)
        {
            var d = new Director(Load(script), board, actor) { Clock = clock };
            return d;
        }

        protected static void TickAt(Director d, FakeActor a, double t)
        {
            a.Now = t;
            d.Tick();
        }
    }

    // ====================================================================== 1. signal buffer

    public class SignalBufferTests : P3aTestBase
    {
        const string WaitScript =
            "task t\n" +
            "  wait_signal watered:field_b\n" +
            "  set got true\n" +
            "end\n";

        static TaskRunner PausedAtWait(FakeActor actor, Blackboard board, bool buffer = true)
        {
            var runner = new TaskRunner(Load(WaitScript), board, actor) { BufferWhilePaused = buffer };
            runner.Start(runner.Library.Find("t"));
            TickAt(runner, actor, 0);
            Assert.IsTrue(runner.Pause());
            return runner;
        }

        [Test]
        public void MatchingSignalWhilePausedSatisfiesTheWaitAfterResume()
        {
            var actor = new FakeActor();
            var board = new Blackboard();
            var runner = PausedAtWait(actor, board);

            runner.PostSignal("noise");
            runner.PostSignal("watered:field_b");
            Assert.AreEqual(2, runner.BufferedSignalCount);
            TickAt(runner, actor, 1);
            Assert.IsFalse(board.GetBool("got"), "paused: nothing runs");

            runner.Resume();
            TickAt(runner, actor, 2);
            Assert.IsTrue(board.GetBool("got"));
            Assert.AreEqual(RunnerState.Finished, runner.State);
            Assert.AreEqual(0, runner.BufferedSignalCount);
        }

        [Test]
        public void NonMatchingBufferedSignalsDoNotSatisfyTheWait()
        {
            var actor = new FakeActor();
            var board = new Blackboard();
            var runner = PausedAtWait(actor, board);

            runner.PostSignal("watered:field_a");
            runner.PostSignal("noise");
            runner.Resume();
            TickAt(runner, actor, 1);
            Assert.IsFalse(board.GetBool("got"));
            Assert.AreEqual("wait signal watered:field_b", runner.WaitReason);

            runner.PostSignal("watered:field_b");   // a real one after the resume still works
            TickAt(runner, actor, 2);
            Assert.IsTrue(board.GetBool("got"));
        }

        [Test]
        public void BufferOverflowDropsTheOldestAndWarnsOnce()
        {
            var actor = new FakeActor();
            var board = new Blackboard();
            var runner = PausedAtWait(actor, board);

            runner.PostSignal("watered:field_b");   // oldest: will be dropped
            for (int i = 0; i < TaskRunner.MaxBufferedSignals + 3; i++) runner.PostSignal("noise");
            Assert.AreEqual(TaskRunner.MaxBufferedSignals, runner.BufferedSignalCount);
            Assert.AreEqual(1, Warnings.Count, "one warning per pause");
            StringAssert.Contains("dropping the oldest", Warnings[0]);

            runner.Resume();
            TickAt(runner, actor, 1);
            Assert.IsFalse(board.GetBool("got"), "the matching signal was the oldest and got dropped");
        }

        [Test]
        public void WithoutBufferingPausedRunnersIgnoreSignals()
        {
            var actor = new FakeActor();
            var board = new Blackboard();
            var runner = PausedAtWait(actor, board, buffer: false);
            runner.PostSignal("watered:field_b");
            Assert.AreEqual(0, runner.BufferedSignalCount);
            runner.Resume();
            TickAt(runner, actor, 1);
            Assert.IsFalse(board.GetBool("got"), "P2 behaviour kept for runners without buffering (routine layer)");
        }

        [Test]
        public void ALineSaidAgainPassesTheBufferToTheFollowingWait()
        {
            var actor = new FakeActor { LineDuration = 2 };
            var board = new Blackboard();
            var runner = new TaskRunner(Load("task t\n  say L1\n  wait_signal watered:*\n  set got true\nend\n"), board, actor) { BufferWhilePaused = true };
            runner.Start(runner.Library.Find("t"));
            TickAt(runner, actor, 0);
            runner.Pause();                          // the line is cut (grace time over)
            runner.PostSignal("watered:field_a");
            runner.Resume();
            TickAt(runner, actor, 1);                // say L1 again; the buffer waits
            Assert.AreEqual(2, actor.Count("say L1"));
            Assert.AreEqual(1, runner.BufferedSignalCount);
            TickAt(runner, actor, 3.5);              // line over -> wait_signal gets the buffer
            Assert.IsTrue(board.GetBool("got"));
        }

        [Test]
        public void OtherWaitingStepsDropTheBuffer()
        {
            var actor = new FakeActor { StatusAfterMoveCommand = MoveStatus.Moving };
            var board = new Blackboard();
            var runner = new TaskRunner(Load("task t\n  goto field_a\n  wait_signal watered:*\n  set got true\nend\n"), board, actor) { BufferWhilePaused = true };
            runner.Start(runner.Library.Find("t"));
            TickAt(runner, actor, 0);
            runner.Pause();
            runner.PostSignal("watered:field_a");
            runner.Resume();
            TickAt(runner, actor, 1);                // goto again: not a signal wait -> stale signals dropped
            Assert.AreEqual(0, runner.BufferedSignalCount);
            actor.MoveStatus = MoveStatus.Arrived;
            TickAt(runner, actor, 2);
            Assert.IsFalse(board.GetBool("got"));
        }

        [Test]
        public void StoryWaitInterruptedByCaughtReactionResumesWithBufferedSignal()
        {
            const string script =
                "task s priority=story once\n" +
                "  when go\n" +
                "  wait_signal watered:field_b\n" +
                "  set got true\n" +
                "end\n" +
                "task caught priority=reaction interrupt=story cooldown=100 on=story:caught\n" +
                "  say C1\n" +
                "end\n";
            var actor = new FakeActor { LineDuration = 2 };
            var board = new Blackboard();
            var d = MakeDirector(script, actor, board);
            board.Set("go", true);
            TickAt(d, actor, 0);
            Assert.AreEqual(Layer.Story, d.ActiveLayer);

            d.PostSignal("story:caught");
            TickAt(d, actor, 1);
            Assert.AreEqual(Layer.Reaction, d.ActiveLayer);
            Assert.AreEqual(RunnerState.Paused, d.Story.State);

            d.PostSignal("noise");
            d.PostSignal("watered:field_b");       // the player waters while being scolded
            Assert.AreEqual(3, d.Story.BufferedSignalCount, "story:caught (queued when the pause happened) + the two");

            TickAt(d, actor, 3.5);                 // reaction line over
            TickAt(d, actor, 4);                   // story resumes: the buffered signal satisfies the wait
            Assert.AreEqual(Layer.Story, d.ActiveLayer);
            Assert.IsTrue(board.GetBool("got"));
        }
    }

    // ====================================================================== 2. inline lines

    public class InlineLineTests : P3aTestBase
    {
        [Test]
        public void InlineSayDefinesTheLine()
        {
            var lib = Load("task t\n  say L_hi \"[joy]你好，\\\"朋友\\\"\" nowait\n  say L_hi\nend\n");
            Assert.IsTrue(lib.Lines.TryGet("L_hi", out var e));
            Assert.AreEqual("[joy]你好，\"朋友\"", e.Text);
            Assert.IsTrue(e.Inline);
            Assert.IsFalse(e.Draft);
            Assert.AreEqual(LineTable.DefaultSpeaker, e.Speaker);
            var say = (SayStep)lib.Find("t").Steps[0];
            Assert.AreEqual("L_hi", say.LineId);
            Assert.IsTrue(say.NoWait);
            Assert.AreEqual(0, StoryValidator.CountErrors(StoryValidator.Validate(lib)), "both says resolve");
        }

        [Test]
        public void DraftLinesGetGeneratedIdsAndAWarning()
        {
            var lib = new StoryLibrary();
            lib.AddScript("day1.story", "task intro\n  say \"草稿一\"\n  say \"草稿二\" nowait\nend\n");
            Assert.IsFalse(lib.HasErrors);
            Assert.IsTrue(lib.Lines.TryGet("draft_day1_intro_1", out var a));
            Assert.IsTrue(a.Draft);
            Assert.IsTrue(lib.Lines.Contains("draft_day1_intro_2"));
            var warnings = lib.Issues.FindAll(i => !i.IsError);
            Assert.AreEqual(2, warnings.Count);
            StringAssert.Contains("草稿台词无稳定 id", warnings[0].Message);
            Assert.AreEqual(2, warnings[0].Line);
        }

        [Test]
        public void InlineTextDifferentFromCsvIsAnErrorInEitherLoadOrder()
        {
            const string csv = "id,speaker,text\nL_a,kuri,\"[joy]A\"\n";
            const string script = "task t\n  say L_a \"[joy]B\"\nend\n";

            var csvFirst = new StoryLibrary();
            csvFirst.LoadLines(csv, "lines.csv");
            csvFirst.AddScript("x.story", script);
            var err = csvFirst.Issues.Find(i => i.IsError);
            Assert.IsNotNull(err);
            Assert.AreEqual("x.story", err.File);
            Assert.AreEqual(2, err.Line);

            var scriptFirst = new StoryLibrary();
            scriptFirst.AddScript("x.story", script);
            scriptFirst.LoadLines(csv, "lines.csv");
            Assert.AreEqual(1, StoryValidator.CountErrors(scriptFirst.Issues));
        }

        [Test]
        public void InlineTextEqualToCsvIsFineAndTheCsvRowWins()
        {
            var lib = new StoryLibrary();
            lib.LoadLines("id,speaker,text,audio\nL_a,kuri,\"[joy]A\",Voice/a\n", "lines.csv");
            lib.AddScript("x.story", "task t\n  say L_a \" [joy]A \"\nend\n");
            Assert.IsFalse(lib.HasErrors);
            Assert.IsTrue(lib.Lines.TryGet("L_a", out var e));
            Assert.IsFalse(e.Inline);
            Assert.AreEqual("Voice/a", e.Audio);
        }

        [Test]
        public void InlineConflictsAndBadIdsAreReported()
        {
            var lib = new StoryLibrary();
            lib.AddScript("x.story", "task a\n  say L_x \"one\"\nend\ntask b\n  say L_x \"two\"\nend\n");
            Assert.AreEqual(1, StoryValidator.CountErrors(lib.Issues), "same id, different text");

            var bad = StoryParser.Parse("task t\n  say L-x \"t\"\n  say L_y \"\"\n  say L_z \"a\" later\nend\n", "y.story");
            Assert.AreEqual(3, bad.Errors.FindAll(e => e.IsError).Count);
            Assert.IsTrue(LineTable.IsValidId("L_d1_wake"));
            Assert.IsFalse(LineTable.IsValidId("L.d1"));
            Assert.IsFalse(LineTable.IsValidId("1abc"));
        }
    }

    // ====================================================================== 3. voice / TTS

    public class VoiceTests : P3aTestBase
    {
        static LineEntry Line(string id, string text, bool draft = false) =>
            new LineEntry { Id = id, Speaker = "kuri", Text = text, File = "lines.csv", Line = 2, Draft = draft };

        [Test]
        public void CleanTextAndEmotion()
        {
            Assert.AreEqual("你醒啦！ 今天 先跟我", TtsScript.CleanText("[joy][wave]你醒啦！  [fun]今天\n先跟我"));
            Assert.AreEqual("shy", TtsScript.FirstEmotion("[wave][shy]x[joy]"));
            Assert.AreEqual("joy", TtsScript.FirstEmotion("[ JOY ]x"));
            Assert.AreEqual("neutral", TtsScript.FirstEmotion("[wave]hello"));
            Assert.AreEqual(TtsScript.Hash("[joy]a"), TtsScript.Hash("[joy][wave] a "), "actions and spaces do not change the voice");
            Assert.AreNotEqual(TtsScript.Hash("[joy]a"), TtsScript.Hash("[sad]a"), "emotion does");
        }

        [Test]
        public void ExportTakesLinesWithoutVoiceOrChangedSinceExport()
        {
            var a = Line("A", "[joy]你好");
            var b = Line("B", "[sad]旧的");
            var c = Line("C", "[sad]改过");
            var dLine = Line("D", "有语音但没导出过");
            var e = Line("E", "草稿", draft: true);
            var manifest = new TtsManifest();
            manifest.Set("B", TtsScript.Hash(b.Text), "旧的", "t");
            manifest.Set("C", TtsScript.Hash("[sad]原来的"), "原来的", "t");
            var voiced = new HashSet<string> { "B", "C", "D" };
            var lines = new[] { a, b, c, dLine, e };

            var rows = TtsScript.BuildExport(lines, l => voiced.Contains(l.Id), manifest, false, emo => emo == "joy" ? "(happy)" : "");
            Assert.AreEqual(2, rows.Count);
            Assert.AreEqual("A", rows[0].Id);
            Assert.AreEqual("no voice", rows[0].Reason);
            Assert.AreEqual("(happy)你好", rows[0].Text);
            Assert.AreEqual("joy", rows[0].Emotion);
            Assert.AreEqual("C", rows[1].Id);
            Assert.AreEqual("changed", rows[1].Reason);

            var all = TtsScript.BuildExport(lines, l => voiced.Contains(l.Id), manifest, true);
            CollectionAssert.AreEqual(new[] { "A", "B", "C", "D" }, all.ConvertAll(r => r.Id), "drafts are never exported");
        }

        [Test]
        public void ExportFilesFormat()
        {
            var rows = TtsScript.BuildExport(new[] { Line("L_a", "[think]嗯，好吧"), Line("L_b", "[joy]x|y") }, l => false, null, false);
            string csv = TtsScript.ToCsv(rows);
            StringAssert.StartsWith("id,speaker,text,emotion\n", csv);
            StringAssert.Contains("L_a,kuri,嗯，好吧,think\n", csv);   // full-width comma: no quoting needed
            Assert.AreEqual("L_a|嗯，好吧\nL_b|x/y\n", TtsScript.ToTxt(rows));
            Assert.AreEqual("\"a,b\"", Csv.Escape("a,b"));
            Assert.AreEqual("\"say \"\"hi\"\"\"", Csv.Escape("say \"hi\""));
            Assert.AreEqual("plain", Csv.Escape("plain"));
        }

        [Test]
        public void ManifestJsonRoundTrip()
        {
            var m = new TtsManifest();
            m.Set("L_a", "abc", "你好", "2026-11-18 10:00");
            m.Set("L_a", "def", "你好呀", "2026-11-18 11:00");
            var back = TtsManifest.FromJson(m.ToJson());
            Assert.AreEqual(1, back.lines.Count);
            Assert.AreEqual("def", back.Find("L_a").hash);
            Assert.AreEqual("你好呀", back.Find("L_a").text);
            Assert.AreEqual(0, TtsManifest.FromJson("").lines.Count);
        }

        [Test]
        public void VoiceCheckReportsMissingChangedAndOrphans()
        {
            var table = new LineTable();
            table.Add(Line("A", "[joy]没有语音"));
            table.Add(Line("B", "[joy]新文本"));
            table.Add(Line("C", "[joy]正常"));
            table.Add(Line("draft_x_t_1", "草稿", draft: true));
            var manifest = new TtsManifest();
            manifest.Set("B", TtsScript.Hash("[joy]旧文本"), "旧文本", "t");
            manifest.Set("C", TtsScript.Hash("[joy]正常"), "正常", "t");
            var files = new HashSet<string> { "B", "C", "Z_orphan" };

            var issues = VoiceCheck.Validate(table, l => files.Contains(l.Id), files, manifest);
            Assert.AreEqual(3, issues.Count);
            Assert.IsTrue(issues.TrueForAll(i => !i.IsError), "voice problems are warnings");
            Assert.IsTrue(issues.Exists(i => i.Message.Contains("'B'") && i.Message.Contains("需要重新生成")));
            Assert.IsTrue(issues.Exists(i => i.Message.StartsWith("1 line(s) have no voice") && i.Message.Contains("A")));
            Assert.IsTrue(issues.Exists(i => i.Message.Contains("orphan") && i.Message.Contains("Z_orphan")));
        }

        [Test]
        public void Utf8Check()
        {
            Assert.IsTrue(TextEncodingCheck.IsValidUtf8(Encoding.UTF8.GetBytes("id,text\nL_a,你好\n")));
            var withBom = new List<byte> { 0xEF, 0xBB, 0xBF };
            withBom.AddRange(Encoding.UTF8.GetBytes("id,text"));
            Assert.IsTrue(TextEncodingCheck.IsValidUtf8(withBom.ToArray()));
            Assert.IsTrue(TextEncodingCheck.HasBom(withBom.ToArray()));
            Assert.AreEqual("id,text", TextEncodingCheck.DecodeUtf8(withBom.ToArray()));
            byte[] gbk = { 0x69, 0x64, 0x2C, 0xC4, 0xE3, 0xBA, 0xC3 };   // "id,你好" saved as GBK
            Assert.IsFalse(TextEncodingCheck.IsValidUtf8(gbk));
        }
    }

    // ====================================================================== 4. clock

    public class ClockTests : P3aTestBase
    {
        const string StoryWait =
            "task s priority=story once\n" +
            "  when go\n" +
            "  wait 10\n" +
            "end\n";

        [Test]
        public void TimeOptionDefaults()
        {
            var lib = Load(
                "task s priority=story once\n  wait 1\nend\n" +
                "task f priority=story once time=free\n  wait 1\nend\n" +
                "task r priority=reaction cooldown=1\n  wait 1\nend\n" +
                "task rf priority=reaction cooldown=1 time=frozen\n  wait 1\nend\n");
            Assert.IsTrue(lib.Find("s").FreezesClock, "story: frozen by default");
            Assert.IsFalse(lib.Find("f").FreezesClock);
            Assert.IsFalse(lib.Find("r").FreezesClock, "reaction: free by default");
            Assert.IsTrue(lib.Find("rf").FreezesClock);
            Assert.IsTrue(StoryParser.Parse("task x time=later\nend\n", "x").HasErrors);
        }

        [Test]
        public void FrozenTaskStopsTheClockAndPushesBackExternalStarts()
        {
            var dev = new FakeClock { Flowing = true };
            var clock = new StoryClock(dev);
            clock.SetIdleMode(IdleClockMode.Flow, 0.5f);
            var actor = new FakeActor();
            var board = new Blackboard();
            var d = MakeDirector(StoryWait, actor, board, clock);

            board.Set("go", true);
            TickAt(d, actor, 0);
            Assert.AreEqual("s", clock.FrozenBy);
            Assert.IsFalse(dev.Flowing);

            dev.StartFlow(1f);                 // e.g. TimeRules reacting to an event
            TickAt(d, actor, 1);
            Assert.IsFalse(dev.Flowing, "stopped again");
            dev.StartFlow(1f);
            TickAt(d, actor, 2);
            Assert.IsFalse(dev.Flowing);
            Assert.AreEqual(1, Warnings.Count, "warned once");

            TickAt(d, actor, 11);              // task ends -> idle flow again
            Assert.IsNull(clock.FrozenBy);
            Assert.IsTrue(dev.Flowing);
            Assert.AreEqual(0.5f, dev.MinutesPerSecond, 1e-4f);
        }

        [Test]
        public void AbortRestoresIdleModeAndModeChangesWaitForTheTaskEnd()
        {
            var dev = new FakeClock();
            var clock = new StoryClock(dev);
            clock.SetIdleMode(IdleClockMode.Fixed);
            var actor = new FakeActor();
            var board = new Blackboard();
            var d = MakeDirector(StoryWait, actor, board, clock);
            board.Set("go", true);
            TickAt(d, actor, 0);
            Assert.IsTrue(clock.IsFrozen);

            clock.SetIdleMode(IdleClockMode.Flow, 2f);   // e.g. 'clock flow 2' inside the frozen task
            Assert.IsFalse(dev.Flowing, "not applied while frozen");

            board.Set("go", false);                      // otherwise the (not completed) task starts again
            d.Story.Abort();
            TickAt(d, actor, 1);
            Assert.IsFalse(clock.IsFrozen);
            Assert.IsTrue(dev.Flowing, "idle flow applied after the abort");
            Assert.AreEqual(2f, dev.MinutesPerSecond, 1e-4f);
        }

        [Test]
        public void FreeTasksDoNotTouchTheClock()
        {
            var dev = new FakeClock();
            var clock = new StoryClock(dev);
            clock.SetIdleMode(IdleClockMode.Flow, 0.5f);
            dev.Log.Clear();
            var actor = new FakeActor();
            var board = new Blackboard();
            var d = MakeDirector(
                "task s priority=story once time=free\n  when go\n  wait 10\nend\n" +
                "task r priority=reaction cooldown=50\n  when poke\n  wait 3\nend\n", actor, board, clock);
            board.Set("go", true);
            TickAt(d, actor, 0);
            TickAt(d, actor, 5);
            board.Set("go", false);
            TickAt(d, actor, 11);
            board.Set("poke", true);
            TickAt(d, actor, 12);
            TickAt(d, actor, 16);
            Assert.IsNull(clock.FrozenBy);
            CollectionAssert.IsEmpty(dev.Log, "no StopFlow / StartFlow from free tasks");
            Assert.IsTrue(dev.Flowing);
        }

        [Test]
        public void WaitHourMovesForwardAcrossMidnight()
        {
            var dev = new FakeClock { Hour = 23f };
            var clock = new StoryClock(dev);
            var actor = new FakeActor();
            var board = new Blackboard();
            var d = MakeDirector("task s priority=story once\n  when go\n  wait_hour 2\n  set done true\nend\n", actor, board, clock);
            board.Set("go", true);
            TickAt(d, actor, 0);
            StringAssert.Contains("wait hour 02:00", d.Story.WaitReason);

            dev.Hour = 23.5f;
            TickAt(d, actor, 1);
            Assert.IsFalse(board.GetBool("done"), "23:30 is not 'after 02:00'");
            dev.Hour = 0.5f;
            TickAt(d, actor, 2);
            dev.Hour = 1.99f;
            TickAt(d, actor, 3);
            Assert.IsFalse(board.GetBool("done"));
            dev.Hour = 2f;
            TickAt(d, actor, 4);
            Assert.IsTrue(board.GetBool("done"));
        }

        [Test]
        public void WaitHourAtTheHourAndTimeout()
        {
            var dev = new FakeClock { Hour = 8f };
            var runner = new TaskRunner(Load("task t\n  wait_hour 8\n  set a true\n  wait_hour 9 timeout=5\n  set b true\nend\n"),
                new Blackboard(), new FakeActor()) { Clock = new StoryClock(dev) };
            var board = runner.Board;
            var actor = (FakeActor)runner.Actor;
            runner.Start(runner.Library.Find("t"));
            TickAt(runner, actor, 0);
            Assert.IsTrue(board.GetBool("a"), "already 08:00");
            TickAt(runner, actor, 4);
            Assert.IsFalse(board.GetBool("b"));
            TickAt(runner, actor, 5.5);
            Assert.IsTrue(board.GetBool("b"), "timeout continues");
        }

        [Test]
        public void ClockStepsParseAndDriveTheClock()
        {
            var dev = new FakeClock();
            var runner = new TaskRunner(Load("task t priority=reaction cooldown=1\n  clock jump 7 2\n  clock flow 0.25\n  clock fixed\n  clock flow\n  clock jump 18\nend\n"),
                new Blackboard(), new FakeActor()) { Clock = new StoryClock(dev) };
            runner.Start(runner.Library.Find("t"));
            TickAt(runner, (FakeActor)runner.Actor, 0);
            CollectionAssert.AreEqual(new[] { "jump 7 2", "start 0.25", "stop", "start 0.25", "jump 18 4" }, dev.Log);

            var bad = StoryParser.Parse("task t\n  clock jump 25\n  clock spin\n  clock fixed now\n  wait_hour x\nend\n", "x");
            Assert.AreEqual(4, bad.Errors.FindAll(e => e.IsError).Count);
            var ok = StoryParser.Parse("task t\n  clock jump 7 blend=1\nend\n", "x");
            Assert.IsFalse(ok.HasErrors);
            Assert.AreEqual(1f, ((ClockStep)ok.Tasks[0].Steps[0]).Blend, 1e-4f);
        }

        [Test]
        public void ReadOnlyAndMissingClock()
        {
            var dev = new FakeClock { Flowing = true };
            var readOnly = new StoryClock(dev) { ControlClock = false };
            readOnly.Jump(10f, 1f);
            readOnly.SetIdleMode(IdleClockMode.Fixed);
            readOnly.Tick(0, "story_task");
            CollectionAssert.IsEmpty(dev.Log, "controlClock off: never writes");
            Assert.IsTrue(dev.Flowing);

            var missing = new StoryClock(new FakeClock { Available = false });
            missing.Jump(10f, 1f);
            missing.SetIdleMode(IdleClockMode.Flow);
            missing.Tick(0, "story_task");
            Assert.AreEqual(1, Warnings.Count, "no GameClock: one warning");
            Assert.AreEqual(5f, StoryClock.Forward(23f, 4f), 1e-4f);
            Assert.AreEqual("07:30", StoryClock.Format(7.5f));
        }
    }

    // ====================================================================== 5. rewards

    public class RewardTests : P3aTestBase
    {
        // P1: columns signal,affection,trust,suspicion,once,note.
        const string Csv =
            "signal,affection,trust,suspicion,once,note\n" +
            "lesson_done:*,0,5,0,true,完成教学\n" +
            "task_done:indoor_*,1,3,0,false,室内家务\n" +
            "task_done:outdoor_*,1,3,0,false,室外农活\n" +
            "watered:*,1,1,0,false,浇水\n" +
            "fed:*,1,1,0,false,喂动物\n" +
            "gift:carrot,4,0,0,false,她喜欢的菜\n";

        static RewardBook Book(Blackboard board, string csv = Csv)
        {
            var errors = new List<StoryError>();
            var table = RewardTable.Parse(csv, "rewards.csv", errors);
            Assert.AreEqual(0, errors.Count, errors.Count > 0 ? errors[0].ToString() : "");
            return new RewardBook(table, (k, d) => board.Add(k, d));
        }

        [Test]
        public void WildcardRowsApply()
        {
            var board = new Blackboard();
            var book = Book(board);
            Assert.AreEqual(6, book.Table.Rules.Count);
            Assert.AreEqual(1, book.OnSignal("watered:field_b", 1));
            Assert.AreEqual(1f, board.GetFloat("trust"), 1e-4f);
            Assert.AreEqual(1f, board.GetFloat("affection"), 1e-4f);
            book.OnSignal("task_done:indoor_dishes", 2);
            Assert.AreEqual(4f, board.GetFloat("trust"), 1e-4f);
            Assert.AreEqual(2f, board.GetFloat("affection"), 1e-4f);
            Assert.AreEqual(0, book.OnSignal("task_done:test_p2_morning", 3), "own story tasks are not chores");
            Assert.AreEqual("task_done:indoor_dishes", book.Recent[book.Recent.Count - 1].Source);
            Assert.AreEqual("affection +1, trust +3", book.Recent[book.Recent.Count - 1].Change);
            book.OnSignal("gift:carrot", 4);
            Assert.AreEqual(6f, board.GetFloat("affection"), 1e-4f);
        }

        [Test]
        public void OnceRowsRewardEachSignalOnce()
        {
            var board = new Blackboard();
            var book = Book(board);
            book.OnSignal("lesson_done:water_crops", 0);
            book.OnSignal("lesson_done:water_crops", 1);
            Assert.AreEqual(5f, board.GetFloat("trust"), 1e-4f);
            book.OnSignal("lesson_done:feed_chickens", 2);
            Assert.AreEqual(10f, board.GetFloat("trust"), 1e-4f, "a different concrete signal is rewarded again");
            CollectionAssert.Contains(book.OnceGiven, "lesson_done:*|lesson_done:water_crops");
        }

        [Test]
        public void SeveralMatchingRowsAddUp()
        {
            var board = new Blackboard();
            var book = Book(board, "signal,affection,trust,suspicion,once,note\nwatered:*,0,1,0,false,a\nwatered:field_b,0.5,2,1,false,b\n");
            Assert.AreEqual(2, book.OnSignal("watered:field_b", 0));
            Assert.AreEqual(3f, board.GetFloat("trust"), 1e-4f);
            Assert.AreEqual(1f, board.GetFloat("suspicion"), 1e-4f);
            Assert.AreEqual(0.5f, board.GetFloat("affection"), 1e-4f);
            Assert.AreEqual("affection +0.5, trust +3, suspicion +1", book.Recent[0].Change);
            for (int i = 0; i < 7; i++) book.OnSignal("watered:x", i);
            Assert.AreEqual(RewardBook.RecentCapacity, book.Recent.Count);
        }

        [Test]
        public void OldColumnsStillLoadWithAWarning()
        {
            var errors = new List<StoryError>();
            var table = RewardTable.Parse("signal,trust,suspicion,longing,once,note\nwatered:*,1,0,5,false,a\n", "rewards.csv", errors);
            Assert.IsTrue(table.LegacyColumns);
            Assert.AreEqual(1, errors.Count);
            Assert.IsFalse(errors[0].IsError);
            StringAssert.Contains("longing column is ignored", errors[0].Message);
            var board = new Blackboard();
            var book = new RewardBook(table, (k, d) => board.Add(k, d));
            book.OnSignal("watered:a", 0);
            Assert.AreEqual(1f, board.GetFloat("trust"), 1e-4f);
            Assert.IsFalse(board.TryGet("longing", out _), "longing is not applied");
            Assert.IsFalse(board.TryGet("affection", out _));
        }

        [Test]
        public void RewardStepAddsAndIsListed()
        {
            var board = new Blackboard();
            var book = Book(board);
            var actor = new FakeActor();
            var runner = new TaskRunner(Load("task t\n  reward trust 5\n  reward suspicion -3\nend\n"), board, actor) { Rewards = book };
            runner.Start(runner.Library.Find("t"));
            TickAt(runner, actor, 0);
            Assert.AreEqual(5f, board.GetFloat("trust"), 1e-4f);
            Assert.AreEqual(-3f, board.GetFloat("suspicion"), 1e-4f, "a plain blackboard (no state model) takes any value");
            Assert.AreEqual(2, book.Recent.Count);
            Assert.AreEqual("script:t", book.Recent[0].Source);
            Assert.AreEqual("trust +5", book.Recent[0].Change);
            Assert.IsTrue(StoryParser.Parse("task t\n  reward trust lots\nend\n", "x").HasErrors);
        }

        [Test]
        public void CaughtWritesSuspicionFromTheBehaviourNotFromTheTable()
        {
            var settings = new NpcStatsSettings();
            var m = new NpcStateModel(settings) { Phase = StatPhase.Free };
            var board = new Blackboard();
            board.WriteInterceptor = (k, v) => m.HandleScriptWrite(k, v, board);
            m.WriteTo(board);
            var book = Book(board);
            book.Apply = (k, delta) =>
            {
                if (NpcKeys.TryStat(k, out var stat)) m.Add(stat, (float)delta);
                else board.Add(k, delta);
            };
            m.Emitted += s => book.OnSignal(s, 0);

            m.OnSignal("enter:forbidden_study", 0, 4f);
            double t = 0;
            for (int i = 0; i < 52; i++)
            {
                t += 0.1;
                m.Tick(0.1f, new NpcStateInput { Now = t, HasPlayer = true, PlayerDistance = 4f, SeesPlayer = true, ActivityEnergyPerHour = float.NaN, Hour = float.NaN });
            }
            Assert.AreEqual(1, m.CaughtCount);
            Assert.AreEqual(70f, m.Get(NpcStat.Trust), 0.01f, "trust never drops");
            Assert.AreEqual(10f, m.Get(NpcStat.Suspicion), 0.01f, "study +10");

            // Chores and gifts do not change the state model directly (rewards.csv does).
            var plain = new NpcStateModel(settings);
            plain.OnSignal("watered:field_b", 0, 1f);
            plain.OnSignal("gift:flower", 0, 1f);
            Assert.AreEqual(70f, plain.Get(NpcStat.Trust), 1e-4f);
            Assert.AreEqual(30f, plain.Get(NpcStat.Affection), 1e-4f);
        }
    }

    // ====================================================================== 6. reload / debug helpers

    public class ReloadAndDebugTests : P3aTestBase
    {
        const string Script =
            "task a priority=story once\n  when go\n  set a_runs 1\nend\n" +
            "task b priority=story once\n  when go\n  wait 100\n  set b_done true\nend\n";

        [Test]
        public void ReloadAbortsRunningTasksAndKeepsHistoryAndBlackboard()
        {
            var actor = new FakeActor();
            var board = new Blackboard();
            var d = MakeDirector(Script, actor, board);
            board.Set("go", true);
            TickAt(d, actor, 0);      // a runs and finishes
            TickAt(d, actor, 1);      // b starts
            Assert.AreEqual("b", d.Story.Task.Id);
            CollectionAssert.Contains(d.Completed, "a");

            var lib2 = Load(Script.Replace("wait 100", "wait 1"));
            d.Reload(lib2);
            Assert.AreEqual(RunnerState.Aborted, d.Story.State);
            Assert.AreSame(lib2, d.Library);
            Assert.AreEqual(1, board.GetInt("a_runs"), "blackboard kept");

            TickAt(d, actor, 2);      // b picked again from the new library (a stays completed)
            Assert.AreSame(lib2.Find("b"), d.Story.Task);
            TickAt(d, actor, 3.5);
            Assert.IsTrue(board.GetBool("b_done"), "new script text in effect");
        }

        [Test]
        public void MarkCompletedSkipsOnceTasks()
        {
            var actor = new FakeActor();
            var board = new Blackboard();
            var d = MakeDirector(Script, actor, board);
            Assert.IsTrue(d.MarkCompleted("a"));
            Assert.IsFalse(d.MarkCompleted("nope"));
            board.Set("go", true);
            TickAt(d, actor, 0);
            Assert.AreEqual("b", d.Story.Task.Id);
            Assert.AreEqual(0, board.GetInt("a_runs"));
        }

        [Test]
        public void SignalExamplesAndCollectedRefs()
        {
            Assert.AreEqual("fed:chicken_test", SignalPattern.Example("fed:chicken_*"));
            Assert.AreEqual("axb", SignalPattern.Example("a?b"));
            Assert.AreEqual("watered:field_b", SignalPattern.Example("watered:field_b"));

            var lib = Load("task t\n  wait_signal enter:field_*\n  emit story:done\n  unlock cellar\n  hint \"go\"\nend\n");
            var refs = new StoryRefs();
            foreach (var s in lib.Find("t").Steps) s.CollectRefs(refs);
            Assert.AreEqual("enter:field_*", refs.SignalsWaited[0].Id);
            CollectionAssert.AreEqual(new[] { "story:done", "unlock:cellar", "hint:go" }, refs.SignalsEmitted.ConvertAll(r => r.Id));
            Assert.IsTrue(lib.Find("t").Steps[0] is ISignalWait);
        }

        [Test]
        public void DraftIdIsSanitized()
        {
            Assert.AreEqual("draft_day_1_task_a_3", StoryParser.DraftId("Scripts/day-1.story", "task.a", 3));
        }
    }
}
