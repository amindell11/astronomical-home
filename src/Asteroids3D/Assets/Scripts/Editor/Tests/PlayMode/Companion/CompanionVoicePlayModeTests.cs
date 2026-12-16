#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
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

        private void BuildVoice(params (string moment, bool mustSay, string[] lines)[] slots) =>
            BuildVoice(string.Empty, slots);

        private void BuildVoice(string replyRow, params (string moment, bool mustSay, string[] lines)[] slots)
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

                csv.Append(replyRow);
                lineFile = new TextAsset(csv.ToString());
                serialized.FindProperty("lineFile").objectReferenceValue = lineFile;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            voice = CompanionVoice.Create(hud.transform, sheet, feel, display, () => true, false);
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
        public IEnumerator EmptyLineSlots_ShowNothing_AndLeaveTheNextLineFree()
        {
            BuildVoice(RunStarted.AllSlots.Append(PlayerDied.DeathSlot)
                .Select(slot => (slot, true, Array.Empty<string>()))
                .Append((SectorEntered.SectorSlot, false, new[] { "Veil territory." })).ToArray());

            moments.Raise(new RunStarted(PastRuns.FromRuns(null)));
            moments.Raise(new PlayerDied(1, DamageKind.Laser, ""));
            yield return null;

            Assert.IsFalse(display.Speaking, "an empty line slot stays silent");
            Assert.AreEqual(string.Empty, display.Line);

            moments.Raise(new SectorEntered(1, "veil"));
            StringAssert.EndsWith("Veil territory.", display.Line);
        }

        [UnityTest]
        public IEnumerator PausingTheCommLine_PreservesItsReadingTime()
        {
            display.Show(new CommMessage("Companion", Color.white, "Veil territory."), .04f, .02f);
            display.SetPaused(true);
            var paused = display.PlaybackTime;
            yield return new WaitForSecondsRealtime(.1f);
            Assert.AreEqual(paused, display.PlaybackTime);
            Assert.IsFalse(display.Speaking);
            display.SetPaused(false);
            Assert.IsTrue(display.Speaking);
            StringAssert.EndsWith("Veil territory.", display.Line);
        }

        [UnityTest]
        public IEnumerator AReplyStillDue_SoundsInTheRun_AndNeverAfterThePlayerLeavesIt([Values] bool runLeft)
        {
            using (var serialized = new SerializedObject(feel))
            {
                serialized.FindProperty("holdSeconds").floatValue = .1f;
                serialized.FindProperty("readingCharactersPerSecond").floatValue = 1000f;
                serialized.FindProperty("replyChance").floatValue = 1f;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            BuildVoice($"\nR1,{SectorEntered.SectorSlot},,Enemy,any,Turn back.,In game",
                (SectorEntered.SectorSlot, true, new[] { "Veil territory." }));
            moments.Raise(new SectorEntered(1, "veil"));
            StringAssert.EndsWith("Veil territory.", display.Line, "test premise: the opening line is up");
            var replied = false;
            display.Shown += () => replied = true;

            // Parking the player clears the run's comm line.
            if (runLeft) display.Clear();
            var pastDue = display.PlaybackTime + 4f * feel.HoldFor("Veil territory.");
            while (!replied && display.PlaybackTime < pastDue) yield return null;

            Assert.AreEqual(!runLeft, replied);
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
    }
}
#endif
