using System.Collections.Generic;
using System.Linq;
using FarmSide.Story.Steps;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>P0 DSL: wait_signal A|B + wait.matched, wait_until, seen.* / held.*, tone.</summary>
    public class P0DslTests : StoryTestBase
    {
        static Director MakeDirector(StoryLibrary lib, FakeActor actor, Blackboard board)
        {
            lib.ApplyDefaults(board);
            return new Director(lib, board, actor);
        }

        // ------------------------------------------------------------------ wait_signal A|B

        [Test]
        public void SignalPatternAlternatives()
        {
            Assert.IsTrue(SignalPattern.Match("light_on:bedroom|outfit:work", "outfit:work"));
            Assert.IsTrue(SignalPattern.Match("light_on:bedroom|outfit:work", "light_on:bedroom"));
            Assert.IsFalse(SignalPattern.Match("light_on:bedroom|outfit:work", "light_on:kitchen"));
            Assert.IsTrue(SignalPattern.Match("tilled:*|watered:plot_?", "watered:plot_3"));
            Assert.IsTrue(SignalPattern.Match("a||b", "b"), "empty alternatives are ignored");
            CollectionAssert.AreEqual(new[] { "a", "b" }, SignalPattern.Alternatives("a|b|"));
            Assert.AreEqual("light_on:bedroom", SignalPattern.Example("light_on:bedroom|outfit:work"));
            Assert.AreEqual("gift:test", SignalPattern.Example("gift:*"), "single patterns unchanged");
        }

        [TestCase("outfit:work")]
        [TestCase("light_on:bedroom")]
        public void WaitSignalEitherAlternativeFinishesAndRecordsTheMatch(string signal)
        {
            var lib = Load("task t\n  wait_signal light_on:bedroom|outfit:work\n  set done true\nend\n");
            var actor = new FakeActor();
            var board = new Blackboard();
            var runner = StartTask(lib, "t", actor, board);
            TickAt(runner, actor, 0);
            runner.PostSignal("light_on:kitchen");
            TickAt(runner, actor, 1);
            Assert.AreEqual(RunnerState.Running, runner.State);
            runner.PostSignal(signal);
            TickAt(runner, actor, 2);
            Assert.AreEqual(RunnerState.Finished, runner.State);
            Assert.AreEqual(signal, board.GetString(SignalMemory.WaitMatchedKey));
            Assert.IsTrue(board.GetBool("done"));
        }

        [Test]
        public void WaitMatchedDrivesABranch()
        {
            var lib = Load(
                "task t\n" +
                "  wait_signal light_on:bedroom|outfit:work\n" +
                "  if wait.matched == \"light_on:bedroom\"\n" +
                "    set first \"light\"\n" +
                "  else\n" +
                "    set first \"outfit\"\n" +
                "  end\n" +
                "end\n");
            var actor = new FakeActor();
            var board = new Blackboard();
            var runner = StartTask(lib, "t", actor, board);
            TickAt(runner, actor, 0);
            runner.PostSignal("light_on:bedroom");
            TickAt(runner, actor, 1);
            Assert.AreEqual("light", board.GetString("first"));
            Assert.IsEmpty(StoryValidator.Validate(lib).Where(i => i.Message.Contains("wait.matched")), "wait.matched is a known key");
        }

        [Test]
        public void WaitSignalAlternativesAreListedSeparatelyForIntegration()
        {
            var lib = Load("task t\n  wait_signal light_on:bedroom|outfit:work timeout=5\nend\n");
            var refs = new StoryRefs();
            foreach (var s in lib.Find("t").Steps) s.CollectRefs(refs);
            CollectionAssert.AreEqual(new[] { "light_on:bedroom", "outfit:work" }, refs.SignalsWaited.Select(r => r.Id).ToArray());
        }

        // ------------------------------------------------------------------ wait_until

        [Test]
        public void WaitUntilWaitsForTheCondition()
        {
            var lib = Load("task t\n  wait_until held.carrot and held.tomato\n  set ok true\nend\n");
            var actor = new FakeActor();
            var board = new Blackboard();
            var runner = StartTask(lib, "t", actor, board);
            TickAt(runner, actor, 0);
            SignalMemory.Record(board, "item_pickup:carrot");
            TickAt(runner, actor, 1);
            Assert.AreEqual(RunnerState.Running, runner.State);
            Assert.That(runner.WaitReason, Does.StartWith("wait until"));
            SignalMemory.Record(board, "item_pickup:tomato");
            TickAt(runner, actor, 2);
            Assert.AreEqual(RunnerState.Finished, runner.State);
            Assert.IsTrue(board.GetBool("ok"));
        }

        [Test]
        public void WaitUntilTimeoutElseNudges()
        {
            var lib = Load(
                "line L_need \"We'll need both!\"\n" +
                "task t\n  wait_until n >= 3 timeout=5 else=L_need nudges=1\n  set after true\nend\n");
            var actor = new FakeActor { LineDuration = 1 };
            var board = new Blackboard();
            var runner = StartTask(lib, "t", actor, board);
            TickAt(runner, actor, 0);
            TickAt(runner, actor, 5);
            Assert.AreEqual(1, actor.Count("say L_need"), "first timeout: nudge");
            TickAt(runner, actor, 6);      // line ends, timer restarts
            TickAt(runner, actor, 10);
            Assert.AreEqual(RunnerState.Running, runner.State);
            TickAt(runner, actor, 11.1);   // second timeout after the only nudge: continue
            Assert.AreEqual(RunnerState.Finished, runner.State);
            Assert.AreEqual(1, actor.Count("say L_need"));
        }

        [Test]
        public void WaitUntilParsesFreeConditionTextWithTrailingOptions()
        {
            var lib = Load("line L_x \"x\"\ntask t\n  wait_until wait.matched == \"a b\" or n >= 2 timeout=3 else=L_x\nend\n");
            var step = (WaitUntilStep)lib.Find("t").Steps[0];
            Assert.AreEqual(3f, step.Timeout);
            Assert.AreEqual("L_x", step.ElseLine);
            var board = new Blackboard();
            board.Set("n", 2);
            Assert.IsTrue(step.Condition.Evaluate(board));
            board.Set("n", 0);
            board.Set("wait.matched", "a b");
            Assert.IsTrue(step.Condition.Evaluate(board));
        }

        [Test]
        public void WaitUntilErrors()
        {
            var lib = new StoryLibrary();
            lib.AddScript("bad.story", "task t\n  wait_until timeout=3\n  wait_until a and\n  wait_until ok else=L_x\nend\n");
            var errors = lib.Issues.Where(e => e.IsError).Select(e => e.ToString()).ToList();
            Assert.AreEqual(3, errors.Count, string.Join("\n", errors));
            StringAssert.StartsWith("bad.story:2 missing condition", errors[0]);
            StringAssert.StartsWith("bad.story:3", errors[1]);
            StringAssert.Contains("else= needs timeout=", errors[2]);
        }

        // ------------------------------------------------------------------ seen.* / held.*

        [Test]
        public void SignalKeysAreConverted()
        {
            Assert.AreEqual("seen.sowed.plot_1.carrot", SignalMemory.SeenKey("sowed:plot_1:carrot"));
            Assert.AreEqual("seen.item_placed.hand_mirror.fireplace", SignalMemory.SeenKey("item_placed:hand_mirror@fireplace"));
            Assert.AreEqual("seen.light_on.bedroom", SignalMemory.SeenKey("Light_On::Bedroom"));
            Assert.AreEqual("seen.stove_on", SignalMemory.SeenKey("stove_on"));
            Assert.IsNull(SignalMemory.SeenKey("hint:Try the hoe"), "free text is not recorded");
            Assert.IsNull(SignalMemory.SeenKey(":::"));
            Assert.AreEqual("held.study_key", SignalMemory.HeldKey("study_key"));
            Assert.AreEqual("seen.sowed.carrot", SignalMemory.SummaryKey("sowed:plot_1:carrot"));
            Assert.IsNull(SignalMemory.SummaryKey("watered:plot_1"), "only signals with three or more parts");
        }

        [Test]
        public void ThreePartSignalsAlsoRecordFirstAndLastPart()
        {
            var board = new Blackboard();
            SignalMemory.Record(board, "sowed:plot_3:tomato");
            Assert.IsTrue(board.GetBool("seen.sowed.plot_3.tomato"));
            Assert.IsTrue(board.GetBool("seen.sowed.tomato"));
            Assert.IsFalse(board.Has("seen.sowed.carrot"));
            var lib = Load("task t\n  wait_until seen.sowed.carrot and seen.sowed.tomato\n  set ok true\nend\n");
            var actor = new FakeActor();
            var runner = StartTask(lib, "t", actor, board);
            TickAt(runner, actor, 0);
            Assert.AreEqual(RunnerState.Running, runner.State);
            SignalMemory.Record(board, "sowed:plot_1:carrot");
            TickAt(runner, actor, 1);
            Assert.IsTrue(board.GetBool("ok"));
        }

        [Test]
        public void DirectorRecordsSeenAndHeld()
        {
            var actor = new FakeActor();
            var board = new Blackboard();
            var d = MakeDirector(Load("task idle priority=routine\n  wait 1\nend\n"), actor, board);
            d.PostSignal("tilled:plot_2");
            d.PostSignal("item_pickup:carrot");
            Assert.IsTrue(board.GetBool("seen.tilled.plot_2"));
            Assert.IsTrue(board.GetBool("seen.item_pickup.carrot"));
            Assert.IsTrue(board.GetBool("held.carrot"));
            d.PostSignal("item_drop:carrot");
            Assert.IsFalse(board.GetBool("held.carrot"));
            Assert.IsTrue(board.Has("held.carrot"), "dropped = false, not removed");
            Assert.IsTrue(board.GetBool("seen.item_drop.carrot"));

            d.RecordSignals = false;
            d.PostSignal("noise");
            Assert.IsFalse(board.Has("seen.noise"));
        }

        [Test]
        public void SeenAndHeldAreReadOnlyForScripts()
        {
            var board = new Blackboard();
            board.Set("seen.secret", true);
            Assert.IsFalse(board.Has("seen.secret"));
            Assert.AreEqual(1, Warnings.Count(w => w.Contains("read-only")));
            board.Set("seen.secret", true);
            Assert.AreEqual(1, Warnings.Count(w => w.Contains("read-only")), "warned once per key");

            var lib = Load("task t\n  set held.knife true\n  if seen.stove_on and held.kettle\n    wait 1\n  end\nend\n");
            var issues = StoryValidator.Validate(lib);
            Assert.AreEqual(1, issues.Count(i => i.Message.Contains("'held.knife' is read-only")));
            Assert.IsFalse(issues.Any(i => i.Message.Contains("never set")), "seen.* / held.* reads are known keys");
        }

        [Test]
        public void WaitUntilSeesASignalRecordedTheSameTick()
        {
            var actor = new FakeActor();
            var board = new Blackboard();
            var d = MakeDirector(Load("task t priority=story once\n  wait_until seen.tilled.plot_1\n  set ok true\nend\n"), actor, board);
            d.Tick();
            Assert.AreEqual(RunnerState.Running, d.Story.State);
            d.PostSignal("tilled:plot_1");
            d.Tick();
            Assert.IsTrue(board.GetBool("ok"));
        }

        [Test]
        public void SaveKeepsSeenButNotHeld()
        {
            var actor = new FakeActor();
            var board = new Blackboard();
            var lib = Load("var gold 5\ntask t priority=routine\n  wait 1\nend\n");
            var d = MakeDirector(lib, actor, board);
            var state = new NpcStateModel(new NpcStatsSettings());
            d.PostSignal("sowed:plot_1:carrot");
            d.PostSignal("item_pickup:knife");
            var data = StorySave.Capture(d, board, state, null, null);
            var keys = data.blackboard.Select(v => v.key).ToList();
            CollectionAssert.Contains(keys, "seen.sowed.plot_1.carrot");
            CollectionAssert.DoesNotContain(keys, "held.knife");

            var board2 = new Blackboard();
            var d2 = MakeDirector(lib, new FakeActor(), board2);
            StorySave.Apply(data, d2, board2, new NpcStateModel(new NpcStatsSettings()), null, null);
            Assert.IsTrue(board2.GetBool("seen.sowed.plot_1.carrot"), "seen.* restored through the system path");
            Assert.IsFalse(board2.Has("held.knife"));
            Assert.IsFalse(Warnings.Any(w => w.Contains("read-only")));
        }

        // ------------------------------------------------------------------ tone

        [Test]
        public void SayToneIsStoredOnTheInlineLine()
        {
            var lib = Load(
                "line L_def \"[sad]Please… don't go.\" tone=\"softly, holding back tears\"\n" +
                "task t\n" +
                "  say L_a \"[joy][wave]Good morning, Sunshine!\" tone=\"bright, warm\"\n" +
                "  say L_b \"No tone here.\" nowait\n" +
                "end\n");
            Assert.IsTrue(lib.Lines.TryGet("L_a", out var a));
            Assert.AreEqual("bright, warm", a.Tone);
            Assert.AreEqual("[joy][wave]Good morning, Sunshine!", a.Text);
            Assert.IsTrue(lib.Lines.TryGet("L_b", out var b));
            Assert.AreEqual("", b.Tone);
            Assert.IsTrue(lib.Lines.TryGet("L_def", out var def));
            Assert.AreEqual("softly, holding back tears", def.Tone);
            Assert.IsTrue(((SayStep)lib.Find("t").Steps[1]).NoWait);
        }

        [Test]
        public void ToneErrors()
        {
            var lib = new StoryLibrary();
            lib.AddScript("bad.story",
                "task t\n" +
                "  say L_csv tone=\"soft\"\n" +       // tone needs inline text
                "  say L_x \"x\" tone=\"\"\n" +       // empty
                "  say L_y \"y\" tone=\"[joy]\"\n" +  // brackets
                "end\n");
            var errors = lib.Issues.Where(e => e.IsError).Select(e => e.ToString()).ToList();
            Assert.AreEqual(3, errors.Count, string.Join("\n", errors));
            StringAssert.StartsWith("bad.story:2", errors[0]);
            StringAssert.StartsWith("bad.story:3", errors[1]);
            StringAssert.StartsWith("bad.story:4", errors[2]);
        }

        [Test]
        public void LinesCsvToneColumnIsOptional()
        {
            var errors = new List<StoryError>();
            var oldTable = LineTable.Parse("id,speaker,text,audio,note\nL_a,kuri,\"[joy]A\",,\n", "lines.csv", errors);
            Assert.IsEmpty(errors);
            Assert.IsTrue(oldTable.TryGet("L_a", out var a));
            Assert.AreEqual("", a.Tone);

            var table = LineTable.Parse("id,speaker,text,audio,note,tone\nL_b,kuri,\"[sad]B\",,,\"softly, slowly\"\n", "lines.csv", errors);
            Assert.IsEmpty(errors);
            Assert.IsTrue(table.TryGet("L_b", out var bLine));
            Assert.AreEqual("softly, slowly", bLine.Tone);
        }

        [Test]
        public void DifferentToneForTheSameTextIsAWarning()
        {
            var lib = new StoryLibrary();
            lib.AddScript("d.story", "task t\n  say L_a \"[joy]A\" tone=\"bright\"\nend\n");
            lib.LoadLines("id,speaker,text,tone\nL_a,kuri,\"[joy]A\",calm\n", "lines.csv");
            Assert.IsFalse(lib.HasErrors);
            Assert.AreEqual(1, lib.Issues.Count(i => !i.IsError && i.Message.Contains("tone")));
            Assert.IsTrue(lib.Lines.TryGet("L_a", out var a));
            Assert.AreEqual("calm", a.Tone, "the CSV row wins");
        }

        [Test]
        public void TtsExportUsesFishAudioS2Prompt()
        {
            var lines = new[]
            {
                new LineEntry { Id = "L_t", Speaker = "kuri", Text = "[sad][wave]Please… it's dangerous out there.  Don't go.", Tone = "softly, holding back tears" },
                new LineEntry { Id = "L_n", Speaker = "kuri", Text = "[joy]Hi!", Tone = "" },
            };
            var rows = TtsScript.BuildExport(lines, l => false, null, false, emo => emo == "joy" ? "(happy)" : "(sad)");
            Assert.AreEqual("[softly, holding back tears] Please… it's dangerous out there. Don't go.", rows[0].Text);
            Assert.AreEqual("softly, holding back tears", rows[0].Tone);
            Assert.AreEqual("(happy)Hi!", rows[1].Text, "no tone: the old emotion prefix rule");
            Assert.AreEqual("L_t|[softly, holding back tears] Please… it's dangerous out there. Don't go.\nL_n|(happy)Hi!\n", TtsScript.ToTxt(rows));

            Assert.AreEqual(TtsScript.Hash("[joy]a"), TtsScript.Hash("[joy]a", ""), "an empty tone keeps old manifest hashes");
            Assert.AreNotEqual(TtsScript.Hash("[joy]a"), TtsScript.Hash("[joy]a", "whisper"), "a tone change needs a new voice");
            var manifest = new TtsManifest();
            manifest.Set("L_t", TtsScript.Hash(lines[0].Text), "x", "t");
            Assert.IsTrue(TtsScript.ChangedSinceExport(lines[0], manifest), "adding a tone marks the voice as changed");
        }

        [Test]
        public void VoiceCheckWarnsAboutBracketsInCsvTone()
        {
            var errors = new List<StoryError>();
            var table = LineTable.Parse("id,speaker,text,tone\nL_a,kuri,A,[joy]\n", "lines.csv", errors);
            var issues = VoiceCheck.Validate(table, l => true, null, null);
            Assert.AreEqual(1, issues.Count(i => i.Message.Contains("must not contain")));
        }

        // ------------------------------------------------------------------ think (player's inner voice)

        [Test]
        public void ThinkDefinesAnInnerVoiceLineAndWaitsForTheCaption()
        {
            var lib = Load("task t\n  think L_th \"[think]That mirror… and the card.\"\n  think L_th nowait\n  set done true\nend\n");
            Assert.IsTrue(lib.Lines.TryGet("L_th", out var line));
            Assert.AreEqual(LineTable.PlayerVoiceSpeaker, line.Speaker);
            Assert.IsFalse(LineTable.IsVoiced(line));
            var actor = new FakeActor { ThinkDuration = 2 };
            var board = new Blackboard();
            var runner = StartTask(lib, "t", actor, board);
            TickAt(runner, actor, 0);
            Assert.AreEqual("thinking L_th", runner.WaitReason);
            TickAt(runner, actor, 1);
            Assert.AreEqual(RunnerState.Running, runner.State);
            TickAt(runner, actor, 2.1);
            Assert.AreEqual(RunnerState.Finished, runner.State, "second think is nowait");
            Assert.AreEqual(2, actor.Count("think L_th"));
            Assert.AreEqual(0, actor.Log.Count(e => e.StartsWith("say ")), "she does not say it");
        }

        [Test]
        public void InnerVoiceLinesAreNeverExportedOrMissingVoice()
        {
            var lib = Load("task t\n  think L_th \"Just a quick look.\"\n  say L_k \"[joy]Hi!\"\nend\n");
            var rows = TtsScript.BuildExport(lib.Lines.All, l => false, null, true);
            CollectionAssert.AreEqual(new[] { "L_k" }, rows.Select(r => r.Id).ToArray());
            var issues = VoiceCheck.Validate(lib.Lines, l => false, null, null);
            Assert.IsFalse(issues.Any(i => i.Message.Contains("L_th")));
            Assert.IsTrue(issues.Any(i => i.Message.Contains("L_k")));
        }

        [Test]
        public void ThinkErrors()
        {
            var lib = new StoryLibrary();
            lib.AddScript("bad.story", "task t\n  think L_a \"x\" tone=\"soft\"\n  think\nend\n");
            var errors = lib.Issues.Where(e => e.IsError).Select(e => e.ToString()).ToList();
            Assert.AreEqual(2, errors.Count, string.Join("\n", errors));
            StringAssert.StartsWith("bad.story:2", errors[0]);
            StringAssert.StartsWith("bad.story:3", errors[1]);
        }

        // ------------------------------------------------------------------ schedule weight (P0 column)

        [Test]
        public void ScheduleWeightColumnIsOptional()
        {
            var errors = new List<StoryError>();
            var old = Schedule.Parse("start_hour,end_hour,activity,point_or_route,loop\n8,10,till,farm_field,false\n", "s.csv", errors);
            Assert.IsEmpty(errors);
            Assert.AreEqual(1f, old.Entries[0].Weight);
            var weighted = Schedule.Parse("start_hour,end_hour,activity,point_or_route,loop,weight\n8,10,till,farm_field,false,3\n10,11,feed,sheep_pen,false,\n11,12,x,y,false,-1\n", "s.csv", errors);
            Assert.AreEqual(3f, weighted.Entries[0].Weight);
            Assert.AreEqual(1f, weighted.Entries[1].Weight, "empty = 1");
            Assert.AreEqual(1, errors.Count);
            StringAssert.StartsWith("s.csv:4 bad weight", errors[0].ToString());
        }
    }
}
