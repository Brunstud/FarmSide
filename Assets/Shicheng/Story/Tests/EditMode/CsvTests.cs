using System.Collections.Generic;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    public class CsvTests : StoryTestBase
    {
        [Test]
        public void QuotedFieldsKeepCommasAndEscapedQuotes()
        {
            var rows = Csv.Parse("a,\"b, c\",\"say \"\"hi\"\"\",d", out var error, out _);
            Assert.IsNull(error);
            Assert.AreEqual(1, rows.Count);
            CollectionAssert.AreEqual(new[] { "a", "b, c", "say \"hi\"", "d" }, rows[0].Fields);
        }

        [Test]
        public void NewlineInsideQuotesAndRecordLineNumbers()
        {
            string text = "id,text\nL1,\"first\nsecond\"\nL2,plain\n";
            var rows = Csv.Parse(text, out var error, out _);
            Assert.IsNull(error);
            Assert.AreEqual(3, rows.Count);
            Assert.AreEqual("first\nsecond", rows[1].Fields[1]);
            Assert.AreEqual(2, rows[1].Line);
            Assert.AreEqual(4, rows[2].Line, "the line break inside quotes still counts");
        }

        [Test]
        public void CrLfBomEmptyLinesAndEmptyFields()
        {
            string text = (char)0xFEFF + "id,text,audio\r\n\r\nL1,hello,\r\nL2,,x\r\n";
            var rows = Csv.Parse(text, out var error, out _);
            Assert.IsNull(error);
            Assert.AreEqual(3, rows.Count);
            Assert.AreEqual("id", rows[0].Fields[0], "BOM stripped");
            CollectionAssert.AreEqual(new[] { "L1", "hello", "" }, rows[1].Fields);
            CollectionAssert.AreEqual(new[] { "L2", "", "x" }, rows[2].Fields);
            Assert.AreEqual(4, rows[2].Line);
        }

        [Test]
        public void UnterminatedQuoteIsAnError()
        {
            Csv.Parse("id,text\nL1,\"oops\n", out var error, out int line);
            Assert.IsNotNull(error);
            Assert.AreEqual(2, line);
        }

        [Test]
        public void LineTableReadsColumnsByHeaderAndReportsDuplicates()
        {
            string csv =
                "ID,Text,Speaker,Note,Audio\n" +
                "L1,\"[joy]你好, 世界\",kuri,,Voice/l1\n" +
                "#comment,ignored,,,\n" +
                "L1,dup,kuri,,\n" +
                "L2,\"多行\n台词\",kuri,note,\n";
            var errors = new List<StoryError>();
            var table = LineTable.Parse(csv, "lines.csv", errors);

            Assert.AreEqual(2, table.Count);
            Assert.IsTrue(table.TryGet("L1", out var l1));
            Assert.AreEqual("[joy]你好, 世界", l1.Text);
            Assert.AreEqual("kuri", l1.Speaker);
            Assert.AreEqual("Voice/l1", l1.Audio);
            Assert.AreEqual(2, l1.Line);
            Assert.AreEqual("多行\n台词", table.All[1].Text);

            Assert.AreEqual(1, errors.Count);
            Assert.AreEqual("lines.csv:4 duplicate line id 'L1' (first at line 2)", errors[0].ToString());
        }

        [Test]
        public void LineTableNeedsIdAndTextColumns()
        {
            var errors = new List<StoryError>();
            LineTable.Parse("name,words\nL1,hi\n", "bad.csv", errors);
            Assert.AreEqual(1, errors.Count);
            StringAssert.StartsWith("bad.csv:1 ", errors[0].ToString());
        }
    }
}
