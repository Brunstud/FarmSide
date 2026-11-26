using System.Linq;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    public sealed class TtsWorkflowTests
    {
        [Test]
        public void GroupMapUsesFirstMatchingRuleAndOrdersByTier()
        {
            var library = new StoryLibrary();
            library.AddScript("day1.story", "task d1_graves\n  say L_guide\nend\n");
            var map = TtsGroupMap.Parse("kind,match,group,tier\nsource,day2.story,Teaching,4\n" +
                "task,d1_graves,Cemetery,1\nsource,day1.story,Routine,3\nid,L_menu_,Menu,1\n");
            var refs = new TtsReferences(library);

            Assert.That(map.Match(new LineEntry { Id = "L_guide", File = "lines.csv" }, refs).Name, Is.EqualTo("Cemetery"));
            Assert.That(map.Match(new LineEntry { Id = "L_tour", File = "day1.story" }, refs).Name, Is.EqualTo("Routine"));
            Assert.That(map.Match(new LineEntry { Id = "L_menu_ready" }, refs).Name, Is.EqualTo("Menu"));
            Assert.That(map.Match(new LineEntry { Id = "L_unknown" }, refs), Is.SameAs(TtsGroup.Ungrouped));
            Assert.That(map.InPriorityOrder.Select(group => group.Folder),
                Is.EqualTo(new[] { "1_Cemetery", "1_Menu", "3_Routine", "4_Teaching", "5_Ungrouped" }));
        }

        [Test]
        public void ArchiveReferenceCheckProtectsPrefixPoolsAndNudgeVariants()
        {
            var library = new StoryLibrary();
            library.AddScript("day1.story", "task d1_graves\n  lead cemetery chat=L_chat_ else=L_wait catchup=L_back\n" +
                "  wait_player 3 timeout=15 else=L_nudge nudges=2\n  teach nudge=L_first|L_second wait=ready\nend\n");
            var refs = new TtsReferences(library);
            refs.AddCodeReferences("SocialCoordinator.cs", "Pick(\"L_social_\"); Say(\"L_greeting\");");

            Assert.That(library.HasErrors, Is.False, string.Join("\n", library.Issues));
            foreach (string id in new[] { "L_chat_1", "L_chat_thanks", "L_wait", "L_back", "L_nudge", "L_nudge_impatient",
                "L_first", "L_second", "L_social_2", "L_greeting" })
                Assert.That(refs.IsReferenced(id), Is.True, id);
            Assert.That(refs.IsReferenced("L_chatty_old"), Is.False);
            Assert.That(refs.IsReferenced("L_unused"), Is.False);
        }
    }
}
