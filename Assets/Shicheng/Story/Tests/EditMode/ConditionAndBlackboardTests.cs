using System.Collections.Generic;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    public class ConditionTests : StoryTestBase
    {
        static bool Eval(string expr, Blackboard b) => Condition.Parse(expr).Evaluate(b);

        [Test]
        public void AndBindsTighterThanOr()
        {
            var b = new Blackboard();
            b.Set("a", true);
            b.Set("b", false);
            b.Set("c", false);
            Assert.IsTrue(Eval("a or b and c", b), "a or (b and c)");
            Assert.IsFalse(Eval("(a or b) and c", b));
        }

        [Test]
        public void NotAndParentheses()
        {
            var b = new Blackboard();
            b.Set("a", true);
            b.Set("b", false);
            Assert.IsTrue(Eval("!(a and b)", b));
            Assert.IsFalse(Eval("!a and !b", b));
            Assert.IsTrue(Eval("not b", b));
            b.Set("n", 0);
            // "!" applies to the whole comparison: !(n > 5) is true, while (!n) > 5 would be 1 > 5 = false.
            Assert.IsTrue(Eval("!n > 5", b));
        }

        [Test]
        public void UndefinedKeysAreFalseOrZero()
        {
            var b = new Blackboard();
            Assert.IsFalse(Eval("missing", b));
            Assert.IsTrue(Eval("!missing", b));
            Assert.IsTrue(Eval("missing == 0", b));
            Assert.IsTrue(Eval("missing < 1", b));
            Assert.IsTrue(Eval("missing == false", b));
            Assert.IsTrue(Eval("missing == \"\"", b));
            Assert.IsFalse(Eval("missing >= 1", b));
        }

        [Test]
        public void NumericComparisonsMixIntAndFloat()
        {
            var b = new Blackboard();
            b.Set("trust", 30);
            b.Set("mood", 29.5f);
            Assert.IsTrue(Eval("trust >= 30", b));
            Assert.IsFalse(Eval("trust > 30", b));
            Assert.IsTrue(Eval("mood < trust", b));
            Assert.IsTrue(Eval("trust == 30.0", b));
            Assert.IsTrue(Eval("trust != 31 and mood <= 29.5", b));
            Assert.IsTrue(Eval("-1 < mood", b));
        }

        [Test]
        public void StringComparison()
        {
            var b = new Blackboard();
            b.Set("name", "kuri");
            b.Set("weather", "rain");
            Assert.IsTrue(Eval("name == \"kuri\"", b));
            Assert.IsFalse(Eval("name == \"Kuri\"", b), "ordinal, case-sensitive");
            Assert.IsTrue(Eval("name != \"bob\" and weather == \"rain\"", b));
            Assert.IsTrue(Eval("weather > \"cloud\"", b), "ordinal ordering");
        }

        [Test]
        public void ParseErrorsAreReported()
        {
            Assert.IsFalse(Condition.TryParse("a ==", out _, out var e1));
            StringAssert.Contains("end", e1);
            Assert.IsFalse(Condition.TryParse("(a", out _, out var e2));
            StringAssert.Contains(")", e2);
            Assert.IsFalse(Condition.TryParse("a = 1", out _, out var e3));
            StringAssert.Contains("==", e3);
            Assert.IsFalse(Condition.TryParse("", out _, out _));
            Assert.IsFalse(Condition.TryParse("a b", out _, out _));
            Assert.IsFalse(Condition.TryParse("name == \"x", out _, out _));
        }

        [Test]
        public void CollectsKeys()
        {
            var c = Condition.Parse("!intro_done and (trust >= 30 or npc.mood == \"happy\")");
            CollectionAssert.AreEquivalent(new[] { "intro_done", "trust", "npc.mood" }, c.Keys);
        }
    }

    public class BlackboardTests : StoryTestBase
    {
        [Test]
        public void ChangedFiresOnlyOnRealChanges()
        {
            var b = new Blackboard();
            var changes = new List<string>();
            b.Changed += changes.Add;
            b.Set("day", 1);
            b.Set("day", 1);          // same value: no event
            b.Set("day", 2);
            b.Set("intro_done", true);
            b.Remove("day");
            b.Remove("day");          // already gone: no event
            CollectionAssert.AreEqual(new[] { "day", "day", "intro_done", "day" }, changes);
        }

        [Test]
        public void AddKeepsIntsAndStartsAtZero()
        {
            var b = new Blackboard();
            b.Add("day", 1);
            b.Add("day", 2);
            Assert.AreEqual(StoryValueKind.Int, b.Get("day").Kind);
            Assert.AreEqual(3, b.GetInt("day"));

            b.Add("day", 0.5);
            Assert.AreEqual(StoryValueKind.Float, b.Get("day").Kind);
            Assert.AreEqual(3.5f, b.GetFloat("day"), 1e-5);

            b.Set("trust", 1.5f);
            b.Add("trust", 1);
            Assert.AreEqual(StoryValueKind.Float, b.Get("trust").Kind);
            Assert.AreEqual(2.5f, b.GetFloat("trust"), 1e-5);
        }

        [Test]
        public void DictionaryRoundTripKeepsTypes()
        {
            var b = new Blackboard();
            b.Set("intro_done", true);
            b.Set("day", 3);
            b.Set("trust", 12.5f);
            b.Set("weather", "rain");
            var saved = b.ToDictionary();

            var c = new Blackboard();
            c.Set("stale", 1);
            c.LoadFromDictionary(saved);
            Assert.IsFalse(c.Has("stale"));
            Assert.AreEqual(4, c.Count);
            Assert.AreEqual(StoryValue.From(true), c.Get("intro_done"));
            Assert.AreEqual(StoryValue.From(3), c.Get("day"));
            Assert.AreEqual(StoryValueKind.Float, c.Get("trust").Kind);
            Assert.AreEqual(12.5f, c.GetFloat("trust"), 1e-5);
            Assert.AreEqual("rain", c.GetString("weather"));
        }

        [Test]
        public void KeyNamingRule()
        {
            Assert.IsTrue(Blackboard.IsValidKey("intro_done"));
            Assert.IsTrue(Blackboard.IsValidKey("npc.kuri.mood"));
            Assert.IsTrue(Blackboard.IsValidKey("day2"));
            Assert.IsFalse(Blackboard.IsValidKey("IntroDone"));
            Assert.IsFalse(Blackboard.IsValidKey("2day"));
            Assert.IsFalse(Blackboard.IsValidKey("has space"));

            new Blackboard().Set("BadKey", 1);
            Assert.AreEqual(1, Warnings.Count, "bad key names warn (once)");
        }
    }
}
