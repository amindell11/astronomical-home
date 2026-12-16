using System.Collections.Generic;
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
        private Sprite sprite;
        private Material portraitMaterial;

        [SetUp]
        public void SetUp()
        {
            hud = new GameObject("Companion HUD", typeof(RectTransform), typeof(Canvas));
            feel = ScriptableObject.CreateInstance<CompanionFeelProfile>();
            sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.zero);
            using (var serialized = new SerializedObject(feel))
            {
                serialized.FindProperty("portrait").objectReferenceValue = sprite;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            portraitMaterial = new Material(Shader.Find("UI/Default"));
            display = CommLine.CreateRadio(hud.transform, AssetDatabase.LoadAssetAtPath<Font>(FontPath), null,
                portraitMaterial);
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
            if (sprite) Object.DestroyImmediate(sprite);
            if (portraitMaterial) Object.DestroyImmediate(portraitMaterial);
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

            Assert.AreEqual("Ellis: veil space", display.Line);
        }

        [Test]
        public void BlankSpeaker_TagsTheLineAsTheCompanion()
        {
            BuildVoice(false, "", SectorEntered.SectorSlot, true, false, "in sector {sector}");

            moments.Raise(new SectorEntered(3, ""));

            Assert.AreEqual("Ellis: in sector 3", display.Line);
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

            var alphaFirst = first == "Ellis: alpha 1";
            Assert.IsTrue(alphaFirst || first == "Ellis: beta 1", first);
            Assert.AreEqual(alphaFirst ? "Ellis: beta 2" : "Ellis: alpha 2", second);
            Assert.AreEqual(second, display.Line);
        }

        [Test]
        public void HeardMoment_ShownOnTheCommLine_HearsHowLongItHolds()
        {
            BuildVoice(false, "Repair crew", CrewMoment.CrewSlot, true, false, "out of plates");
            var moment = new CrewMoment();

            moments.Raise(moment);

            Assert.AreEqual("Repair crew: out of plates", display.Line);
            Assert.AreEqual(feel.HoldFor("Repair crew: out of plates"), moment.HeardFor);
        }

        [Test]
        public void HeardMoment_NoLongerDue_IsNeitherShownNorHeard()
        {
            BuildVoice(false, "Repair crew", CrewMoment.CrewSlot, true, false, "out of plates");
            var moment = new CrewMoment { Due = false };

            moments.Raise(moment);

            Assert.AreNotEqual("Repair crew: out of plates", display.Line);
            Assert.IsNull(moment.HeardFor);
        }

        [Test]
        public void CompanionLine_ShowsHisPortraitOnTheInternalChannel()
        {
            BuildVoice(false, "", SectorEntered.SectorSlot, true, false, "hold course");

            moments.Raise(new SectorEntered(1, ""));

            var radio = (RadioCommView)display.View;
            Assert.AreEqual(feel.Portrait, radio.Portrait);
            Assert.IsFalse(radio.AudioOnly);
            Assert.AreEqual("INT // ELLIS", radio.Header);
            Assert.AreEqual(feel.CompanionColor, radio.Accent);
            Assert.AreEqual("hold course", radio.Body);
        }

        [Test]
        public void OpeningLine_TransfersTheIconAndReplacesItsInlineToken()
        {
            BuildVoice(false, "", OpeningLine.SlotFor(OpeningCue.Destination), true, false, "See the [mod icon] marker?");
            moments.Raise(new OpeningLine(OpeningCue.Destination, () => true, () => { }, sprite, Color.yellow));

            var radio = (RadioCommView)display.View;
            Assert.AreSame(sprite, radio.InlineIcon);
            Assert.AreEqual("See the \u00A0\u00A0\u00A0\u00A0 marker?", radio.Body);
            display.Clear();
            Assert.IsNull(radio.InlineIcon);
        }

        [Test]
        public void FactionSpeaker_ShowsAudioOnlyInTheFactionColour()
        {
            var moment = SectorEntered.SectorSlot;
            var csv = new StringBuilder("ID,Moment,Faction,Speaker,After,Line,Status\n");
            csv.Append($"E1,{moment},,Enemy,,enemy line,In game");
            BuildVoice(csv.ToString(), false, "", moment, true, false);

            moments.Raise(new SectorEntered(3, faction.id));

            var radio = (RadioCommView)display.View;
            Assert.IsNull(radio.Portrait);
            Assert.IsTrue(radio.AudioOnly);
            Assert.AreEqual("EXT // ENEMY", radio.Header);
            Assert.AreEqual(faction.color, radio.Accent);
            Assert.AreEqual("enemy line", radio.Body);
        }

        [Test]
        public void RadioLink_SweepsInAndRevealsTheLine_AndAnInterruptStartsOver()
        {
            const string line = "hold course through the rock field";
            display.Show(new CommMessage("Ellis", feel.CompanionColor, line, sprite), 4f, .4f);
            var radio = (RadioCommView)display.View;
            Assert.AreEqual(0f, radio.HairlineWidth, 1e-4f);
            Assert.AreEqual(0, radio.RevealedChars);
            Assert.AreEqual(line, radio.Body);

            var revealDuration = Mathf.Min(.9f, line.Length / 90f);
            radio.Tick(1f, .1f);
            var early = radio.RevealedChars;
            Assert.Greater(early, 0);
            Assert.Less(early, line.Length);
            StringAssert.StartsWith(line.Substring(0, early), radio.RenderedBody);
            Assert.AreEqual(line, radio.Body);

            radio.Tick(1f, .18f);
            Assert.AreEqual(235f, radio.HairlineWidth, 1e-3f);
            Assert.Greater(radio.RevealedChars, early);
            Assert.Less(radio.RevealedChars, line.Length);

            radio.Tick(1f, .06f + revealDuration);
            Assert.AreEqual(radio.Body, radio.RenderedBody);

            display.Show(new CommMessage("Ellis", feel.CompanionColor, line, sprite), 4f, .4f);
            Assert.AreEqual(0f, radio.HairlineWidth, 1e-4f);
            Assert.AreEqual(0, radio.RevealedChars);
            Assert.AreEqual(line, radio.Body);
        }

        [Test]
        public void CreateRadio_WithoutPortraitMaterial_Throws()
        {
            var thrown = Assert.Throws<System.ArgumentNullException>(() =>
                CommLine.CreateRadio(hud.transform, null, null, null));
            Assert.AreEqual("portraitMaterial", thrown.ParamName);
        }

        [Test]
        public void Create_WithoutPortrait_Throws()
        {
            var bare = ScriptableObject.CreateInstance<CompanionFeelProfile>();
            var bareSheet = ScriptableObject.CreateInstance<CompanionLineSheet>();
            try
            {
                var thrown = Assert.Throws<System.ArgumentException>(() =>
                    CompanionVoice.Create(hud.transform, bareSheet, bare, display, () => true, false));
                Assert.IsFalse(thrown is System.ArgumentNullException);
                StringAssert.Contains("portrait", thrown.Message);
            }
            finally
            {
                if (bare) Object.DestroyImmediate(bare);
                if (bareSheet) Object.DestroyImmediate(bareSheet);
            }
        }

        private sealed class CrewMoment : IHeardMoment
        {
            public const string CrewSlot = "test-crew";
            public bool Due = true;
            public float? HeardFor;
            public string Slot => CrewSlot;
            public IReadOnlyDictionary<string, string> Facts { get; } = new Dictionary<string, string>();
            public bool StillDue => Due;
            public void Heard(float readSeconds) => HeardFor = readSeconds;
        }
    }
}
