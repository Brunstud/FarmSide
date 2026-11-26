using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>U-F: the graves song is sustained like the farm-work song, until the stargazing song starts.</summary>
    public class U3Tests
    {
        [Test]
        public void GravesSongIsSustainedFromItsStartUntilTheStargazingSong()
        {
            Assert.IsTrue(Day1Music.IsSustainStart("graves", "cemetery_talk:start"));
            Assert.IsFalse(Day1Music.IsSustainStart("graves", "farm_work:start"));
            Assert.IsFalse(Day1Music.IsSustainStart("graves", "task_done:d1_graves"), "its old end signal no longer ends it");
            Assert.IsTrue(Day1Music.IsSustainStart("farm_work", "farm_work:start"), "unchanged");
            Assert.AreEqual("stargaze:start", Day1Music.SustainReleaseSignal);
        }
    }
}
