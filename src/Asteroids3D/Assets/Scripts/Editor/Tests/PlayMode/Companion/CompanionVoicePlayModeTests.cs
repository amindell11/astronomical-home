#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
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
        private const string ShippedSheetPath = "Assets/Settings/Game/Companion/CompanionLines.asset";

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
        private string dir;

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            hud = new GameObject("Companion HUD", typeof(RectTransform), typeof(Canvas));
            feel = ScriptableObject.CreateInstance<CompanionFeelProfile>();
            sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.zero);
            using (var serialized = new SerializedObject(feel))
            {
                serialized.FindProperty("portrait").objectReferenceValue = sprite;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            portraitMaterial = new Material(Shader.Find("UI/Default"));
            display = CommLine.CreateRadio(hud.transform, TestAssets.Load<Font>(FontPath), null, portraitMaterial);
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
            if (sprite) Object.Destroy(sprite);
            if (portraitMaterial) Object.Destroy(portraitMaterial);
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

        [UnityTest]
        public IEnumerator SpeakNow_PutsTheHangarLineOnTheGivenCommLine()
        {
            BuildVoice((HangarOpened.TutorialSlot, true, new[] { "Bay's yours." }));
            var bay = CommLine.CreateInPerson(hud.transform, TestAssets.Load<Font>(FontPath), null);

            voice.SpeakNow(new HangarOpened(), bay);
            yield return null;

            Assert.IsTrue(bay.Speaking, "the bay's comm line speaks");
            StringAssert.EndsWith("Bay's yours.", bay.Line);
            Assert.IsFalse(display.Speaking, "the run's comm line stays quiet");
            var inPerson = (InPersonCommView)bay.View;
            Assert.AreEqual(feel.Portrait, inPerson.Portrait);
            StringAssert.StartsWith(
                "<color=#" + ColorUtility.ToHtmlStringRGB(feel.CompanionColor) + ">Ellis:</color>",
                inPerson.Text);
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
            BuildVoice(true, (PlayerDied.DeathSlot, true, Array.Empty<string>()),
                (SectorEntered.SectorSlot, false, Array.Empty<string>()));
            moments.Raise(new PlayerDied(2, DamageKind.Missile, ""));
            Assert.IsTrue(display.Speaking, "the debug label shows like a line");
            var label = display.Line;
            StringAssert.Contains("[death] sector 2", label);

            moments.Raise(new SectorEntered(2, "veil"));
            yield return null;
            Assert.AreEqual(label, display.Line,
                "a plain slot's label waits out the nag budget like a plain line");
        }

        [UnityTest]
        public IEnumerator EmptyRunStart_LeavesTheFirstSectorLineFreeToSpeak()
        {
            BuildVoice(true, (RunStarted.FirstLaunchSlot, true, Array.Empty<string>()),
                (SectorEntered.SectorSlot, false, new[] { "Veil territory." }));
            moments.Raise(FirstRun());
            Assert.IsFalse(display.Speaking);
            moments.Raise(new SectorEntered(1, "veil"));
            yield return null;
            StringAssert.EndsWith("Veil territory.", display.Line);
        }

        [UnityTest]
        public IEnumerator PausingTheCommLine_PreservesItsReadingTime()
        {
            display.Show(new CommMessage("Companion", Color.white, "Veil territory."), .2f, .1f);
            display.SetPaused(true);
            var paused = display.PlaybackTime;
            yield return new WaitForSecondsRealtime(.4f);
            Assert.AreEqual(paused, display.PlaybackTime);
            Assert.IsFalse(display.Speaking);
            display.SetPaused(false);
            Assert.IsTrue(display.Speaking);
            StringAssert.EndsWith("Veil territory.", display.Line);
        }

        [UnityTest]
        public IEnumerator RadioMeter_MovesWhileTheLineShows()
        {
            display.Show(new CommMessage("Companion", Color.white, "Veil territory."), 1f, .1f);
            var height = ((RadioCommView)display.View).MeterHeight(0);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.AreNotEqual(height, ((RadioCommView)display.View).MeterHeight(0));
        }

        [UnityTest]
        public IEnumerator RaisedMoment_SpeaksItsLineWithItsFactsAtOnce()
        {
            BuildVoice((RunStarted.FirstLaunchSlot, true, new[] { "clone {clone}" }));

            moments.Raise(FirstRun());

            Assert.IsTrue(display.Speaking, "the line shows in the frame the moment is raised");
            Assert.AreEqual("Ellis: clone 1", display.Line);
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
            Assert.AreEqual("Ellis: clone 1", display.Line, "the plain line does not replace the spoken one");

            for (var i = 0; i < 5; i++)
                yield return null;
            Assert.AreEqual("Ellis: clone 1", display.Line, "the dropped line never shows");
        }

        [UnityTest]
        public IEnumerator OpeningAlarm_RightBehindTheDestinationLine_Shows()
        {
            var shipped = AssetDatabase.LoadAssetAtPath<CompanionLineSheet>(ShippedSheetPath);
            voice = CompanionVoice.Create(hud.transform, shipped, feel, display, () => true, false);
            moments = new RunMomentStream();
            voice.Initialize(moments, new[] { faction }, guidedOpening: true);
            var alarm = shipped.LoadLines().Pick(OpeningLine.SlotFor(OpeningCue.Alarm),
                new Dictionary<string, string>(), _ => 0, false, _ => false)[0].Text;
            var heard = false;

            moments.Raise(new OpeningLine(OpeningCue.Destination, () => true, () => { }));
            Assert.IsTrue(display.Speaking, "test premise: the destination line is up");
            moments.Raise(new OpeningLine(OpeningCue.Alarm, () => true, () => heard = true));
            yield return null;

            StringAssert.EndsWith(alarm, display.Line, "the alarm line cuts in while the destination line still holds");
            Assert.IsTrue(heard);
        }

        [UnityTest]
        public IEnumerator MomentWithoutALineSlot_Throws()
        {
            BuildVoice((RunStarted.FirstLaunchSlot, true, new[] { "clone {clone}" }));

            Assert.Throws<InvalidOperationException>(() => moments.Raise(new PlayerDied(1, DamageKind.Laser, "")));
            yield return null;
        }
    }
}
#endif
