using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>She sits: the chair is pushed in only part of the way; getting up pulls it out again and then it goes fully home.</summary>
    public class ChairRestTests
    {
        [Test]
        public void SeatedChairRestsPartWayAndStandingPullsItOutBeforeItGoesHome()
        {
            Assert.AreEqual(0.25f, ChairRest.SeatedOffset(0.4f, 0.25f), 1e-5f, "pulled out 0.35, pushed in to 0.12 from home");
            Assert.AreEqual(0.35f, ChairRest.SeatedOffset(0.35f, 0.9f), 1e-5f, "never farther out than the pull");
            Assert.AreEqual(0f, ChairRest.SeatedOffset(0.35f, 0f), "0 = all the way in (the old behaviour)");
            Assert.AreEqual(0f, ChairRest.SeatedOffset(0f, 0.25f));

            var slide = new ChairSlide();
            slide.Begin(0.35f, 0.6f);                         // pulled out for her
            slide.Step(1f);
            Assert.AreEqual(0.35f, slide.Offset, 1e-5f);
            slide.Begin(ChairRest.SeatedOffset(0.4f, 0.25f), 0.6f);   // she sits: pushed in a little
            slide.Step(1f);
            Assert.AreEqual(0.25f, slide.Offset, 1e-5f);
            Assert.IsFalse(slide.AtHome, "room for her to sit");
            slide.Begin(0.35f, 0.6f);                         // she gets up: pulled out again
            slide.Step(1f);
            Assert.AreEqual(0.35f, slide.Offset, 1e-5f);
            slide.Begin(0f, 0.6f);                            // then pushed fully in
            slide.Step(1f);
            Assert.IsTrue(slide.AtHome);
        }
    }
}
