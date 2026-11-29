using System.Text;
using Game.Companion;
using Game.Moments;
using NUnit.Framework;
using Substrate.Sectors.Factions;
using UI.Comms;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Companion
{
    [Category("UI")]
    public class CompanionVoiceEditModeTests
    {
        private const string FontPath = "Assets/Visuals/Ui/Fonts/Rajdhani-Medium.ttf";

        private GameObject hud;
        private CompanionFeelProfile feel;
        private CompanionLineSheet sheet;
        private TextAsset lineFile;
        private CommLine display;
        private CompanionVoice voice;
        private RunMomentStream moments;
        private Faction faction;

        [SetUp]
        public void SetUp()
        {
            hud = new GameObject("Companion HUD", typeof(RectTransform), typeof(Canvas));
            feel = ScriptableObject.CreateInstance<CompanionFeelProfile>();
            display = CommLine.Create(hud.transform, AssetDatabase.LoadAssetAtPath<Font>(FontPath), null);
            faction = ScriptableObject.CreateInstance<Faction>();
            faction.id = "veil";
            faction.color = Color.cyan;
        }

        [TearDown]
        public void TearDown()
        {
            if (voice) Object.DestroyImmediate(voice.gameObject);
            if (hud) Object.DestroyImmediate(hud);
            if (feel) Object.DestroyImmediate(feel);
            if (faction) Object.DestroyImmediate(faction);
            if (sheet) Object.DestroyImmediate(sheet);
            if (lineFile) Object.DestroyImmediate(lineFile);
        }

        private void BuildVoice(bool debugLabels, string speaker, string moment, bool mustSay, bool oncePerRun,
            params string[] lines)
        {
            var spokenAs = string.IsNullOrWhiteSpace(speaker) ? LineTable.CompanionSpeaker : speaker;
            var csv = new StringBuilder("ID,Moment,Faction,Speaker,After,Line,Status");
            for (var i = 0; i < lines.Length; i++)
                csv.Append($"\nT{i + 1},{moment},,{spokenAs},,{lines[i]},In game");
            BuildVoice(csv.ToString(), debugLabels, speaker, moment, mustSay, oncePerRun);
        }

        private void BuildVoice(string csv, bool debugLabels, string speaker, string moment, bool mustSay,
            bool oncePerRun)
        {
            sheet = ScriptableObject.CreateInstance<CompanionLineSheet>();
            lineFile = new TextAsset(csv);
            using (var serialized = new SerializedObject(sheet))
            {
                var list = serialized.FindProperty("slots");
                list.arraySize = 1;
                var slot = list.GetArrayElementAtIndex(0);
                slot.FindPropertyRelative("moment").stringValue = moment;
                slot.FindPropertyRelative("speaker").stringValue = speaker;
                slot.FindPropertyRelative("mustSay").boolValue = mustSay;
                slot.FindPropertyRelative("oncePerRun").boolValue = oncePerRun;
                serialized.FindProperty("lineFile").objectReferenceValue = lineFile;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            voice = CompanionVoice.Create(hud.transform, sheet, feel, display, () => true, debugLabels);
            moments = new RunMomentStream();
            voice.Initialize(moments, new[] { faction });
        }

        [Test]
        public void NamedSpeaker_PrefixesTheOfferedLine()
        {
            BuildVoice(false, "Quartermaster", SectorEntered.SectorSlot, true, false, "in sector {sector}");

            moments.Raise(new SectorEntered(3, ""));

            Assert.AreEqual("Quartermaster: in sector 3", display.Line);
        }

        [Test]
        public void FactionFact_FillsTheLine()
        {
            BuildVoice(false, "", SectorEntered.SectorSlot, true, false, "{faction} space");

            moments.Raise(new SectorEntered(2, "veil"));

            Assert.AreEqual("Companion: veil space", display.Line);
        }

        [Test]
        public void BlankSpeaker_TagsTheLineAsTheCompanion()
        {
            BuildVoice(false, "", SectorEntered.SectorSlot, true, false, "in sector {sector}");

            moments.Raise(new SectorEntered(3, ""));

            Assert.AreEqual("Companion: in sector 3", display.Line);
        }

        [Test]
        public void NamedSpeaker_PrefixesTheDebugLabel()
        {
            BuildVoice(true, "Quartermaster", SectorEntered.SectorSlot, true, false);

            moments.Raise(new SectorEntered(3, ""));

            Assert.AreEqual("Quartermaster: [sector-entered] sector 3", display.Line);
        }

        [Test]
        public void Exchange_ShowsTheOpenerWithItsSpeaker()
        {
            var moment = SectorEntered.SectorSlot;
            var csv = new StringBuilder("ID,Moment,Faction,Speaker,After,Line,Status\n");
            csv.Append($"E1,{moment},,Enemy,,enemy line,In game\n");
            csv.Append($"C1,{moment},,{LineTable.CompanionSpeaker},any,companion line,In game");
            BuildVoice(csv.ToString(), false, "", moment, true, false);

            moments.Raise(new SectorEntered(3, ""));

            Assert.AreEqual("Enemy: enemy line", display.Line);
        }

        [Test]
        public void EnemySpeaker_TakesTheMomentsFactionColour()
        {
            var moment = SectorEntered.SectorSlot;
            var csv = new StringBuilder("ID,Moment,Faction,Speaker,After,Line,Status\n");
            csv.Append($"E1,{moment},,Enemy,,enemy line,In game");
            BuildVoice(csv.ToString(), false, "", moment, true, false);

            moments.Raise(new SectorEntered(3, faction.id));

            Assert.AreEqual(faction.color, display.SpeakerColor);
        }

        [Test]
        public void CompanionLine_TakesTheCompanionColour()
        {
            BuildVoice(false, "", SectorEntered.SectorSlot, true, false, "{faction} space");

            moments.Raise(new SectorEntered(2, faction.id));

            Assert.AreEqual(feel.CompanionColor, display.SpeakerColor);
        }

        [Test]
        public void OncePerRunSlot_SpeaksEachLineOnceAcrossRaises_ThenStaysSilent()
        {
            using (var serialized = new SerializedObject(feel))
            {
                serialized.FindProperty("minLineIntervalSeconds").floatValue = 0f;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            BuildVoice(false, "", SectorEntered.SectorSlot, true, true, "alpha {sector}", "beta {sector}");

            moments.Raise(new SectorEntered(1, ""));
            var first = display.Line;
            moments.Raise(new SectorEntered(2, ""));
            var second = display.Line;
            moments.Raise(new SectorEntered(3, ""));

            var alphaFirst = first == "Companion: alpha 1";
            Assert.IsTrue(alphaFirst || first == "Companion: beta 1", first);
            Assert.AreEqual(alphaFirst ? "Companion: beta 2" : "Companion: alpha 2", second);
            Assert.AreEqual(second, display.Line);
        }
    }
}
