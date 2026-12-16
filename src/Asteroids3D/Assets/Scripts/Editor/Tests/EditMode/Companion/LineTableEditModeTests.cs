using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Game.Companion;
using Game.Moments;
using NUnit.Framework;
using Substrate.Sectors.Factions;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Companion
{
    [Category("UI")]
    public class LineTableEditModeTests
    {
        private const string Header = "ID,Moment,Faction,Speaker,After,Line,Status";
        private const string Moment = SectorEntered.SectorSlot;
        private const string SheetPath = "Assets/Settings/Game/Companion/CompanionLines.asset";

        private CompanionLineSheet sheet;

        [TearDown]
        public void TearDown()
        {
            if (sheet) Object.DestroyImmediate(sheet);
        }

        [TestCase("veil", "veil line | open line")]
        [TestCase("shoal", "open line")]
        [TestCase(null, "open line")]
        public void Pick_SpeaksTheMomentsFactionAndOpenRowsOnly(string faction, string expected)
        {
            var table = LineTable.Parse(Table(
                Row("V1", SectorEntered.SectorSlot, "veil", LineTable.CompanionSpeaker, "", "veil line", "In game"),
                Row("B1", SectorEntered.SectorSlot, "", LineTable.CompanionSpeaker, "", "open line", "In game"),
                Row("D1", PlayerDied.DeathSlot, "", LineTable.CompanionSpeaker, "", "death line", "In game")),
                LineSlots(SectorEntered.SectorSlot, PlayerDied.DeathSlot));
            var facts = faction == null ? new Dictionary<string, string>() : WithFaction(faction);

            var spoken = new List<string>();
            for (int i = 0, count = 1; i < count; i++)
            {
                var row = i;
                spoken.Add(table.Pick(SectorEntered.SectorSlot, facts, n =>
                {
                    count = n;
                    return row;
                }, false, _ => false)[0].Text);
            }

            Assert.AreEqual(expected, string.Join(" | ", spoken));
        }

        [Test]
        public void Pick_NoMatchingRow_ReturnsEmpty()
        {
            var table = LineTable.Parse(Table(
                Row("V1", SectorEntered.SectorSlot, "veil", LineTable.CompanionSpeaker, "", "veil line", "In game")),
                LineSlots(SectorEntered.SectorSlot));

            var called = false;
            Assert.IsEmpty(table.Pick(SectorEntered.SectorSlot, WithFaction("shoal"), n =>
            {
                called = true;
                return 0;
            }, false, _ => false));
            Assert.IsFalse(called);
        }

        [Test]
        public void Parse_KeepsOnlyInGameRows()
        {
            var table = LineTable.Parse(Table(
                Row("L1", "no-such-moment", "veil", LineTable.CompanionSpeaker, "L0", "later", "Later"),
                Row("D1", SectorEntered.SectorSlot, "veil", LineTable.CompanionSpeaker, "", "draft", "Draft"),
                Row("C1", SectorEntered.SectorSlot, "veil", LineTable.CompanionSpeaker, "", "cut", "Cut"),
                Row("G1", SectorEntered.SectorSlot, "veil", LineTable.CompanionSpeaker, "", "plays", "In game")),
                LineSlots(SectorEntered.SectorSlot));

            Assert.AreEqual("plays", table.Pick(SectorEntered.SectorSlot, WithFaction("veil"), n => 0, false, _ => false)[0].Text);
        }

        [Test]
        public void Parse_IgnoresExtraColumns()
        {
            var csv = "ID,Category,Moment,Faction,Speaker,After,Line,Status,Notes\n"
                + $"N1,Sector entry,{SectorEntered.SectorSlot},veil,{LineTable.CompanionSpeaker},,noted,In game,a note";
            var table = LineTable.Parse(csv, LineSlots(SectorEntered.SectorSlot));

            Assert.AreEqual("noted", table.Pick(SectorEntered.SectorSlot, WithFaction("veil"), n => 0, false, _ => false)[0].Text);
        }

        [Test]
        public void Parse_ReadsQuotedCells()
        {
            var table = LineTable.Parse(Table(
                Row("U1", SectorEntered.SectorSlot, "", LineTable.CompanionSpeaker, "",
                    "Hold on, \"friend\".", "In game")),
                LineSlots(SectorEntered.SectorSlot));

            Assert.AreEqual("Hold on, \"friend\".",
                table.Pick(SectorEntered.SectorSlot, WithFaction("veil"), n => 0, false, _ => false)[0].Text);
        }

        [TestCase("", "header row")]
        [TestCase("ID,Moment,Faction,Speaker,After,Line", "Status")]
        [TestCase(Header + "\n\"unterminated", "unclosed quote")]
        [TestCase(Header + "\nT1," + Moment + ",Ellis,hi,In game", "row 1")]
        [TestCase(Header + "\n," + Moment + ",,Ellis,,hi,In game", "row 1")]
        [TestCase(Header + "\nDup," + Moment + ",,Ellis,,a,In game\nDup," + Moment + ",,Ellis,,b,In game", "Dup")]
        [TestCase(Header + "\nBad," + Moment + ",,Ellis,,hi,Soon", "Bad")]
        [TestCase(Header + "\nM9,no-such-moment,,Ellis,,hi,In game", "M9")]
        [TestCase(Header + "\nSpk," + Moment + ",,,,hi,In game", "Spk")]
        [TestCase(Header + "\nTxt," + Moment + ",,Ellis,,,In game", "Txt")]
        public void Parse_ABrokenSheet_FailsByNamingWhatToFix(string csv, string named) =>
            AssertFormat(csv, named);

        [TestCase("", "Nope", TestName = "Parse_ReplyToAMissingLine_FailsByName")]
        [TestCase("Op," + PlayerDied.DeathSlot + ",,Enemy,,opened,In game", "Op", TestName = "Parse_ReplyToAnotherMoment_FailsByName")]
        [TestCase("Op," + Moment + ",,Ellis,,opened,In game", "Op", TestName = "Parse_ReplyToHisOwnLine_FailsByName")]
        [TestCase("Op," + Moment + ",shoal,Enemy,,opened,In game", "Op", TestName = "Parse_ReplyToAnotherFaction_FailsByName")]
        [TestCase("Op," + Moment + ",,Enemy,,opened,Later", "Op", TestName = "Parse_ReplyToALaterLine_FailsByName")]
        [TestCase("First," + Moment + ",,Ellis,,first,In game\nOp," + Moment + ",,Enemy,any,second,In game", "Op",
            TestName = "Parse_ReplyToAReply_FailsByName")]
        [TestCase("", "any", TestName = "Parse_ReplyWithNoOpener_FailsByName")]
        public void Parse_AReplyThatCanNeverPlay_FailsByName(string others, string after) =>
            AssertFormat($"{Header}\n{others}\nAft,{Moment},veil,Ellis,{after},answered,In game", "'Aft'");

        [TestCase(true, "Enemy: opened | Ellis: answered")]
        [TestCase(false, "Enemy: opened")]
        public void Pick_SpeaksTheOpenerThenAReplyWhereOneIsWanted(bool withReply, string expected)
        {
            var table = LineTable.Parse(Table(
                Row("E1", SectorEntered.SectorSlot, "veil", "Enemy", "", "opened", "In game"),
                Row("C1", SectorEntered.SectorSlot, "veil", LineTable.CompanionSpeaker, "any", "answered", "In game")),
                LineSlots(SectorEntered.SectorSlot));

            var picked = table.Pick(SectorEntered.SectorSlot, WithFaction("veil"), n => 0, withReply, _ => false);

            Assert.AreEqual(expected, string.Join(" | ", picked.Select(line => $"{line.Speaker}: {line.Text}")));
        }

        [Test]
        public void Pick_FollowerNeverOpens()
        {
            var table = LineTable.Parse(Table(
                Row("E1", SectorEntered.SectorSlot, "shoal", "Enemy", "", "shoal open", "In game"),
                Row("C1", SectorEntered.SectorSlot, "", LineTable.CompanionSpeaker, "any", "any reply", "In game")),
                LineSlots(SectorEntered.SectorSlot));

            var called = false;
            var picked = table.Pick(SectorEntered.SectorSlot, WithFaction("veil"), n =>
            {
                called = true;
                return 0;
            }, true, _ => false);
            Assert.IsEmpty(picked);
            Assert.IsFalse(called);
        }

        [Test]
        public void Pick_IdFollower_FollowsOnlyItsOpener()
        {
            var table = LineTable.Parse(Table(
                Row("A", SectorEntered.SectorSlot, "", "Enemy", "", "a", "In game"),
                Row("B", SectorEntered.SectorSlot, "", "Enemy", "", "b", "In game"),
                Row("C", SectorEntered.SectorSlot, "", LineTable.CompanionSpeaker, "A", "after a", "In game")),
                LineSlots(SectorEntered.SectorSlot));

            var calls = 0;
            var pickedB = table.Pick(SectorEntered.SectorSlot, WithFaction("veil"), n =>
            {
                calls++;
                return 1;
            }, true, _ => false);
            Assert.AreEqual(1, calls);
            Assert.AreEqual(1, pickedB.Count);
            Assert.AreEqual("b", pickedB[0].Text);
            Assert.AreEqual("Enemy", pickedB[0].Speaker);

            calls = 0;
            var pickedA = table.Pick(SectorEntered.SectorSlot, WithFaction("veil"), n =>
            {
                calls++;
                return 0;
            }, true, _ => false);
            Assert.AreEqual(2, calls);
            Assert.AreEqual("a", pickedA[0].Text);
            Assert.AreEqual("Enemy", pickedA[0].Speaker);
            Assert.AreEqual("after a", pickedA[1].Text);
            Assert.AreEqual(LineTable.CompanionSpeaker, pickedA[1].Speaker);
        }

        [Test]
        public void Pick_EitherRow_OpensOrFollows()
        {
            var table = LineTable.Parse(Table(
                Row("C", SectorEntered.SectorSlot, "", LineTable.CompanionSpeaker, "", "companion", "In game"),
                Row("E", SectorEntered.SectorSlot, "", "Elite", "either", "elite", "In game")),
                LineSlots(SectorEntered.SectorSlot));

            var calls = 0;
            var withReply = table.Pick(SectorEntered.SectorSlot, WithFaction("veil"), n =>
            {
                calls++;
                return 0;
            }, true, _ => false);
            Assert.AreEqual(2, calls);
            Assert.AreEqual(LineTable.CompanionSpeaker, withReply[0].Speaker);
            Assert.AreEqual("companion", withReply[0].Text);
            Assert.AreEqual("Elite", withReply[1].Speaker);
            Assert.AreEqual("elite", withReply[1].Text);

            calls = 0;
            var eliteOpens = table.Pick(SectorEntered.SectorSlot, WithFaction("veil"), n =>
            {
                calls++;
                return calls == 1 ? 1 : 0;
            }, true, _ => false);
            Assert.AreEqual(1, calls);
            Assert.AreEqual(1, eliteOpens.Count);
            Assert.AreEqual("Elite", eliteOpens[0].Speaker);
            Assert.AreEqual("elite", eliteOpens[0].Text);
        }

        [Test]
        public void Pick_OnlyAnotherSpeakerOfTheMomentsFactionReplies()
        {
            var table = LineTable.Parse(Table(
                Row("E", SectorEntered.SectorSlot, "", "Enemy", "", "open", "In game"),
                Row("Self", SectorEntered.SectorSlot, "", "Enemy", "either", "same speaker", "In game"),
                Row("V", SectorEntered.SectorSlot, "veil", LineTable.CompanionSpeaker, "any", "veil reply", "In game"),
                Row("S", SectorEntered.SectorSlot, "shoal", LineTable.CompanionSpeaker, "any", "shoal reply", "In game")),
                LineSlots(SectorEntered.SectorSlot));

            var choices = new List<int>();
            var picked = table.Pick(SectorEntered.SectorSlot, WithFaction("shoal"), n =>
            {
                choices.Add(n);
                return 0;
            }, true, _ => false);

            Assert.AreEqual("shoal reply", picked[1].Text);
            Assert.AreEqual(1, choices[1], "no other row may answer the opener");
        }

        [Test]
        public void Pick_SkipsHeardRows()
        {
            var table = LineTable.Parse(Table(
                Row("E1", SectorEntered.SectorSlot, "veil", "Enemy", "", "heard open", "In game"),
                Row("E2", SectorEntered.SectorSlot, "veil", "Enemy", "", "fresh open", "In game"),
                Row("C1", SectorEntered.SectorSlot, "veil", LineTable.CompanionSpeaker, "any", "heard reply", "In game"),
                Row("C2", SectorEntered.SectorSlot, "veil", LineTable.CompanionSpeaker, "any", "fresh reply", "In game")),
                LineSlots(SectorEntered.SectorSlot));

            var picked = table.Pick(SectorEntered.SectorSlot, WithFaction("veil"), n => 0, true,
                id => id == "E1" || id == "C1");

            Assert.AreEqual(2, picked.Count);
            Assert.AreEqual("E2", picked[0].Id);
            Assert.AreEqual("fresh open", picked[0].Text);
            Assert.AreEqual("C2", picked[1].Id);
            Assert.AreEqual("fresh reply", picked[1].Text);
        }

        [Test]
        public void ShippedLineFile_Loads()
        {
            var shipped = AssetDatabase.LoadAssetAtPath<CompanionLineSheet>(SheetPath);
            Assert.IsTrue(shipped, "the line sheet ships");

            var lines = shipped.LoadLines();
            foreach (var faction in new[] { "shoal", "veil", "bastion" })
                Assert.IsNotEmpty(lines.Pick(SectorEntered.SectorSlot, WithFaction(faction), n => 0, false, _ => false), faction);
        }

        [Test]
        public void ShippedLineFile_NamesOnlyRealFactions()
        {
            var shipped = AssetDatabase.LoadAssetAtPath<CompanionLineSheet>(SheetPath);
            var ids = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Faction"))
                ids.Add(AssetDatabase.LoadAssetAtPath<Faction>(AssetDatabase.GUIDToAssetPath(guid)).id);

            foreach (var faction in shipped.LoadLines().Factions)
                Assert.That(ids, Does.Contain(faction));
        }

        private void AssertFormat(string csv, string fragment)
        {
            var slots = LineSlots(SectorEntered.SectorSlot, PlayerDied.DeathSlot);
            var error = Assert.Throws<FormatException>(() => LineTable.Parse(csv, slots));
            Assert.That(error.Message, Does.Contain(fragment));
        }

        private static string Table(params string[] rows)
        {
            var text = new StringBuilder(Header);
            foreach (var row in rows)
                text.Append('\n').Append(row);
            return text.ToString();
        }

        private static string Row(string id, string moment, string faction, string speaker, string after, string line,
            string status) =>
            string.Join(",", Field(id), Field(moment), Field(faction), Field(speaker), Field(after), Field(line),
                Field(status));

        private static string Field(string value)
        {
            if (value.IndexOf(',') < 0 && value.IndexOf('"') < 0) return value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private static IReadOnlyDictionary<string, string> WithFaction(string faction) =>
            new Dictionary<string, string> { ["faction"] = faction };

        private IReadOnlyList<LineSlot> LineSlots(params string[] moments)
        {
            if (sheet) Object.DestroyImmediate(sheet);
            sheet = ScriptableObject.CreateInstance<CompanionLineSheet>();
            using (var serialized = new SerializedObject(sheet))
            {
                var list = serialized.FindProperty("slots");
                list.arraySize = moments.Length;
                for (var i = 0; i < moments.Length; i++)
                    list.GetArrayElementAtIndex(i).FindPropertyRelative("moment").stringValue = moments[i];

                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            return sheet.Slots;
        }
    }
}
