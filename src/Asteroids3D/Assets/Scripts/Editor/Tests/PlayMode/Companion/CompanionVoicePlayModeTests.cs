#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using Damage;
using Game.Companion;
using Game.Moments;
using Game.Runs;
using NUnit.Framework;
using Substrate.Sectors.Factions;
using Tests.PlayMode.Common;
using UI.Comms;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Companion
{
    [Category("UI")]
    public class CompanionVoicePlayModeTests : PlayModeWorldFixture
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
        private string dir;

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            hud = new GameObject("Companion HUD", typeof(RectTransform), typeof(Canvas));
            feel = ScriptableObject.CreateInstance<CompanionFeelProfile>();
            display = CommLine.Create(hud.transform, TestAssets.Load<Font>(FontPath), null);
            faction = ScriptableObject.CreateInstance<Faction>();
            faction.id = "veil";
            faction.color = Color.cyan;
            dir = Path.Combine(Path.GetTempPath(), "companion-voice-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public override void TearDown()
        {
            DestroyTestObject(voice);
            DestroyTestObject(hud);
            Object.Destroy(feel);
            Object.Destroy(faction);
            if (sheet) Object.Destroy(sheet);
            if (lineFile) Object.Destroy(lineFile);
            base.TearDown();
        }

        private RunStarted FirstRun() => new(PastRuns.Read(Path.Combine(dir, "run-records.jsonl")));

        private void BuildVoice(params (string moment, bool mustSay, string[] lines)[] slots) =>
            BuildVoice(false, slots);

        private void BuildVoice(bool debugLabels, params (string moment, bool mustSay, string[] lines)[] slots)
        {
            sheet = ScriptableObject.CreateInstance<CompanionLineSheet>();
            var csv = new StringBuilder("ID,Moment,Faction,Speaker,After,Line,Status");
            var id = 1;
            using (var serialized = new SerializedObject(sheet))
            {
                var list = serialized.FindProperty("slots");
                list.arraySize = slots.Length;
                for (var i = 0; i < slots.Length; i++)
                {
                    var slot = list.GetArrayElementAtIndex(i);
                    slot.FindPropertyRelative("moment").stringValue = slots[i].moment;
                    slot.FindPropertyRelative("mustSay").boolValue = slots[i].mustSay;
                    foreach (var line in slots[i].lines)
                    {
                        csv.Append(
                            $"\nT{id},{slots[i].moment},,{LineTable.CompanionSpeaker},,{line},In game");
                        id++;
                    }
                }

                lineFile = new TextAsset(csv.ToString());
                serialized.FindProperty("lineFile").objectReferenceValue = lineFile;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            voice = CompanionVoice.Create(hud.transform, sheet, feel, display, () => true, debugLabels);
            moments = new RunMomentStream();
            voice.Initialize(moments, new[] { faction });
        }

        private void SetShipSelectFeel(float chance, float gapSeconds)
        {
            using (var serialized = new SerializedObject(feel))
            {
                serialized.FindProperty("shipSelectLineChance").floatValue = chance;
                serialized.FindProperty("shipSelectLineGapSeconds").floatValue = gapSeconds;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private void BuildTwoShipLines() =>
            BuildVoice(
                (HangarShipSelected.SlotFor("Vanguard"), false, new[] { "Honest hull." }),
                (HangarShipSelected.SlotFor("Crimson"), false, new[] { "Barely a ship." }));

        private CommLine Bay() =>
            CommLine.Create(hud.transform, TestAssets.Load<Font>(FontPath), null);

        [UnityTest]
        public IEnumerator SpeakNow_PutsTheHangarLineOnTheGivenCommLine()
        {
            BuildVoice((HangarOpened.TutorialSlot, true, new[] { "Bay's yours." }));
            var bay = CommLine.Create(hud.transform, TestAssets.Load<Font>(FontPath), null);

            voice.SpeakNow(new HangarOpened(), bay);
            yield return null;

            Assert.IsTrue(bay.Speaking, "the bay's comm line speaks");
            StringAssert.EndsWith("Bay's yours.", bay.Line);
            Assert.IsFalse(display.Speaking, "the run's comm line stays quiet");
        }

        [UnityTest]
        public IEnumerator EmptyLineSlotsWithoutDebugLabels_ShowNothing()
        {
            BuildVoice(RunStarted.AllSlots.Append(PlayerDied.DeathSlot)
                .Select(slot => (slot, true, Array.Empty<string>())).ToArray());

            moments.Raise(FirstRun());
            moments.Raise(new PlayerDied(1, DamageKind.Laser, ""));
            yield return null;

            Assert.IsFalse(display.Speaking, "an empty line slot stays silent");
            Assert.AreEqual(string.Empty, display.Line);
        }

        [UnityTest]
        public IEnumerator EmptyLineSlotWithDebugLabels_SpeaksItsIdAndFactsThroughTheBudget()
        {
            BuildVoice(true, (RunStarted.FirstLaunchSlot, true, Array.Empty<string>()),
                (PlayerDied.DeathSlot, false, Array.Empty<string>()));

            moments.Raise(FirstRun());
            Assert.IsTrue(display.Speaking, "the debug label shows like a line");
            Assert.AreEqual("Companion: [run-start.first-launch] clone 1", display.Line);

            moments.Raise(new PlayerDied(2, DamageKind.Missile, ""));
            yield return null;
            Assert.AreEqual("Companion: [run-start.first-launch] clone 1", display.Line,
                "a plain slot's label waits out the nag budget like a plain line");
        }

        [UnityTest]
        public IEnumerator RaisedMoment_SpeaksItsLineWithItsFactsAtOnce()
        {
            BuildVoice((RunStarted.FirstLaunchSlot, true, new[] { "clone {clone}" }));

            moments.Raise(FirstRun());

            Assert.IsTrue(display.Speaking, "the line shows in the frame the moment is raised");
            Assert.AreEqual("Companion: clone 1", display.Line);
            yield return null;
            Assert.IsTrue(display.Speaking, "the line holds");
        }

        [UnityTest]
        public IEnumerator PlainLineRightAfterASpokenLine_IsDropped()
        {
            BuildVoice((RunStarted.FirstLaunchSlot, true, new[] { "clone {clone}" }),
                (PlayerDied.DeathSlot, false, new[] { "down in {sector}" }));

            moments.Raise(FirstRun());
            moments.Raise(new PlayerDied(1, DamageKind.Laser, ""));
            Assert.AreEqual("Companion: clone 1", display.Line, "the plain line does not replace the spoken one");

            for (var i = 0; i < 5; i++)
                yield return null;
            Assert.AreEqual("Companion: clone 1", display.Line, "the dropped line never shows");
        }

        [UnityTest]
        public IEnumerator MomentWithoutALineSlot_Throws()
        {
            BuildVoice((RunStarted.FirstLaunchSlot, true, new[] { "clone {clone}" }));

            Assert.Throws<InvalidOperationException>(() => moments.Raise(new PlayerDied(1, DamageKind.Laser, "")));
            yield return null;
        }

        [UnityTest]
        public IEnumerator OfferShipLine_SpeaksOnTheBay_AndASecondOfferForThatShipStaysSilentAfterTheBayIsCleared()
        {
            SetShipSelectFeel(1f, 0f);
            BuildTwoShipLines();
            var bay = Bay();
            var moment = new HangarShipSelected("Vanguard");

            Assert.IsTrue(voice.OfferShipLine(moment, bay));
            yield return null;
            Assert.IsTrue(bay.Speaking, "the bay's comm line speaks");
            StringAssert.EndsWith("Honest hull.", bay.Line);

            bay.Clear();
            yield return null;
            Assert.IsFalse(bay.Speaking, "test premise: the bay was cleared, so the visit gate is what refuses");
            Assert.IsFalse(voice.OfferShipLine(moment, bay));
            Assert.IsFalse(bay.Speaking);
            Assert.AreEqual(string.Empty, bay.Line);
        }

        [UnityTest]
        public IEnumerator OfferShipLine_AfterANewVisit_StaysSilentForALineAlreadyHeardThisSession()
        {
            SetShipSelectFeel(1f, 0f);
            BuildTwoShipLines();
            var bay = Bay();
            var moment = new HangarShipSelected("Vanguard");
            Assert.IsTrue(voice.OfferShipLine(moment, bay));
            bay.Clear();
            yield return null;
            voice.BeginHangarVisit();

            Assert.IsFalse(voice.OfferShipLine(moment, bay));
            Assert.IsFalse(bay.Speaking);
            Assert.AreEqual(string.Empty, bay.Line);
        }

        [UnityTest]
        public IEnumerator OfferShipLine_WithChanceZero_StaysSilent()
        {
            SetShipSelectFeel(0f, 0f);
            BuildTwoShipLines();
            var bay = Bay();

            Assert.IsFalse(voice.OfferShipLine(new HangarShipSelected("Vanguard"), bay));
            yield return null;
            Assert.IsFalse(bay.Speaking);
            Assert.AreEqual(string.Empty, bay.Line);
        }

        [UnityTest]
        public IEnumerator OfferShipLine_InsideTheGap_StaysSilentForTheNextShipAfterTheBayIsCleared()
        {
            SetShipSelectFeel(1f, 999f);
            BuildTwoShipLines();
            var bay = Bay();

            Assert.IsTrue(voice.OfferShipLine(new HangarShipSelected("Vanguard"), bay));
            bay.Clear();
            yield return null;
            Assert.IsFalse(voice.OfferShipLine(new HangarShipSelected("Crimson"), bay));
            Assert.IsFalse(bay.Speaking);
            Assert.AreEqual(string.Empty, bay.Line);
        }

        [UnityTest]
        public IEnumerator OfferShipLine_WithNoGap_SpeaksTheNextShipAfterTheBayIsCleared()
        {
            SetShipSelectFeel(1f, 0f);
            BuildTwoShipLines();
            var bay = Bay();

            Assert.IsTrue(voice.OfferShipLine(new HangarShipSelected("Vanguard"), bay));
            bay.Clear();
            yield return null;
            Assert.IsTrue(voice.OfferShipLine(new HangarShipSelected("Crimson"), bay));
            yield return null;
            Assert.IsTrue(bay.Speaking);
            StringAssert.EndsWith("Barely a ship.", bay.Line);
        }

        [UnityTest]
        public IEnumerator OfferShipLine_WhileTheBayIsAlreadySpeaking_ReturnsFalse()
        {
            SetShipSelectFeel(1f, 0f);
            BuildVoice(
                (HangarOpened.TutorialSlot, true, new[] { "Bay's yours." }),
                (HangarShipSelected.SlotFor("Vanguard"), false, new[] { "Honest hull." }),
                (HangarShipSelected.SlotFor("Crimson"), false, new[] { "Barely a ship." }));
            var bay = Bay();
            voice.SpeakNow(new HangarOpened(), bay);
            yield return null;

            Assert.IsTrue(bay.Speaking, "test premise: a line is already up");
            Assert.IsFalse(voice.OfferShipLine(new HangarShipSelected("Vanguard"), bay));
            StringAssert.EndsWith("Bay's yours.", bay.Line);
        }
    }
}
#endif
