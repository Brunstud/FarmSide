using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>
    /// B1 patch: the point list in code (StoryPointsSetup.Points / DeprecatedPoints), StoryPoints.md and
    /// StoryMasterOutline.md section 13 must agree.
    /// </summary>
    public class StoryPointsSetupTests
    {
        // Relative to the project root (the Editor's working directory).
        const string DocsFolder = "Assets/Shicheng/Docs";

        static string ReadDoc(string name)
        {
            string path = Path.Combine(DocsFolder, name);
            if (!File.Exists(path)) Assert.Ignore($"This comparison requires local {name}.");
            return File.ReadAllText(path).Replace("\r\n", "\n");
        }

        static string Block(string text, string tag)
        {
            int start = text.IndexOf($"<!-- {tag}:BEGIN -->", System.StringComparison.Ordinal);
            int end = text.IndexOf($"<!-- {tag}:END -->", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, tag + " block start missing");
            Assert.Greater(end, start, tag + " block end missing");
            return text.Substring(start, end - start);
        }

        static string[][] Rows(string block) => block.Split('\n')
            .Where(line => line.StartsWith("| `"))
            .Select(line => line.Trim().Trim('|').Split('|').Select(cell => cell.Trim()).ToArray()).ToArray();

        static string Id(string cell) => cell.Trim('`');

        [Test]
        public void PointListsAreConsistentInCode()
        {
            var ids = StoryPointsSetup.Points.Select(point => point.Id).ToArray();
            Assert.AreEqual(29, ids.Length);   // R2-P1: + stargaze_return; O2: + grave_sora_focus; P3: - house_back
            CollectionAssert.Contains(ids, "stargaze_return");
            CollectionAssert.Contains(ids, StoryPointsSetup.GraveFocusId);
            CollectionAssert.AllItemsAreUnique(ids);
            var retired = StoryPointsSetup.DeprecatedIds.ToArray();
            CollectionAssert.AllItemsAreUnique(retired);
            CollectionAssert.IsEmpty(ids.Intersect(retired), "an ID cannot be both listed and retired");
            CollectionAssert.IsEmpty(ids.Intersect(StoryPointsSetup.MergedSpawnIds));
            CollectionAssert.IsEmpty(ids.Intersect(StoryPointsSetup.RemovedPointIds), "a removed point cannot still be listed");
            CollectionAssert.Contains(StoryPointsSetup.RemovedPointIds, "house_back");
        }

        [Test]
        public void ClassifyTellsListedMergedRetiredAndUnknownIds()
        {
            Assert.AreEqual(StoryPointsSetup.PointStatus.Listed, StoryPointsSetup.Classify("bed_side"));
            Assert.AreEqual(StoryPointsSetup.PointStatus.Merged, StoryPointsSetup.Classify("Day1_PlayerSpawn"));
            Assert.AreEqual(StoryPointsSetup.PointStatus.Deprecated, StoryPointsSetup.Classify("tea_table"));
            Assert.AreEqual(StoryPointsSetup.PointStatus.Deprecated, StoryPointsSetup.Classify("midnight_cemetery"));
            Assert.AreEqual(StoryPointsSetup.PointStatus.Unknown, StoryPointsSetup.Classify("some_new_point"));
        }

        [Test]
        public void OutlineSection13AndStoryPointsMdAreIdentical()
        {
            string outline = ReadDoc("StoryMasterOutline.md"), points = ReadDoc("StoryPoints.md");
            Assert.AreEqual(Block(outline, "POINTS"), Block(points, "POINTS"), "the point tables must be identical in both documents");
            Assert.AreEqual(Block(outline, "RETIRED"), Block(points, "RETIRED"), "the retired-ID tables must be identical in both documents");
        }

        [Test]
        public void DocsListEveryPointWithItsUsage()
        {
            var rows = Rows(Block(ReadDoc("StoryPoints.md"), "POINTS"));
            CollectionAssert.AreEquivalent(StoryPointsSetup.Points.Select(point => point.Id), rows.Select(row => Id(row[0])));
            foreach (var row in rows)
            {
                Assert.AreEqual(6, row.Length, row[0]);
                Assert.IsNotEmpty(row[3], row[0] + ": 用在哪 must say what the point is for");
                Assert.IsNotEmpty(row[4], row[0] + ": 谁在用 must name the user (or say 暂无)");
                Assert.AreEqual("保留", row[5], row[0] + ": every listed point is kept");
                var group = StoryPointsSetup.Points.Single(point => point.Id == Id(row[0])).Group;
                Assert.AreEqual(group, row[1], row[0] + ": group");
            }
        }

        [Test]
        public void EveryPointHasAPlacementRowInStoryPointsMd()
        {
            string text = ReadDoc("StoryPoints.md");
            string placement = text.Substring(0, text.IndexOf("## 点位审计与已废弃 ID", System.StringComparison.Ordinal));
            foreach (var point in StoryPointsSetup.Points)
            {
                var row = Regex.Match(placement, @"^\| `" + Regex.Escape(point.Id) + @"` \|.*$", RegexOptions.Multiline);
                Assert.IsTrue(row.Success, point.Id + " needs a row in its group table (用途 + 摆放约定)");
                Assert.IsFalse(Regex.IsMatch(row.Value, @"\|\s*\|"), point.Id + ": empty cell");
            }
        }

        [Test]
        public void RetiredTableMatchesTheCode()
        {
            var rows = Rows(Block(ReadDoc("StoryPoints.md"), "RETIRED"));
            var expected = StoryPointsSetup.MergedSpawnIds.Concat(StoryPointsSetup.DeprecatedIds);
            CollectionAssert.AreEquivalent(expected, rows.Select(row => Id(row[0])));
        }
    }
}
