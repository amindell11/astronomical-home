using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Preview;
using Game.Travel;
using NUnit.Framework;
using UI.Recap;
using UI.Projection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Preview
{
    [Category("Bootstrap")]
    public sealed class FeelSnapshotEditModeTests
    {
        private string folder;
        private FeelSnapshot snapshot;
        private RecapFeelProfile recap;
        private SectorJumpProfile jump;
        private CanopyProjectionProfile canopy;

        // Copying the assets costs about half a second, so the tests share one set.
        [OneTimeSetUp]
        public void CopyTheShippedFeels()
        {
            folder = AssetDatabase.GUIDToAssetPath(
                AssetDatabase.CreateFolder("Assets", "FeelSnapshotTest-" + Guid.NewGuid().ToString("N")));
            recap = CopyOfShipped<RecapFeelProfile>("Assets/Settings/UI/RecapFeel.asset");
            jump = CopyOfShipped<SectorJumpProfile>("Assets/Settings/Game/SectorJumpTuning.asset");
            canopy = CopyOfShipped<CanopyProjectionProfile>("Assets/Settings/UI/CanopyProjection.asset");
            snapshot = FeelSnapshot.instance;
        }

        [OneTimeTearDown]
        public void DeleteTheCopies() => AssetDatabase.DeleteAsset(folder);

        [TearDown]
        public void TearDown()
        {
            snapshot.Resolve(_ => false);
            snapshot.Close();
            foreach (var asset in new Object[] { recap, jump, canopy }) EditorUtility.ClearDirty(asset);
        }

        [Test]
        public void ProjectSave_SkipsASnapshottedAsset_SoADiscardedEditNeverReachesTheFile()
        {
            // RecapFeel.asset is not in the serializer's own form, so any write of it changes its bytes.
            var path = AssetDatabase.GetAssetPath(recap);
            var before = File.ReadAllBytes(path);
            var saved = recap.BannerInSeconds;
            snapshot.Take(recap);

            Edit(recap, "bannerInSeconds", saved + 1f);
            Assert.That(recap.BannerInSeconds, Is.EqualTo(saved + 1f), "the edit lands on the asset live");
            AssetDatabase.SaveAssets();
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(before), "only Save writes a snapshotted asset");

            snapshot.Discard(recap);
            snapshot.Close();
            Assert.That(recap.BannerInSeconds, Is.EqualTo(saved));
            Assert.IsFalse(EditorUtility.IsDirty(recap));
            AssetDatabase.SaveAssets();
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(before), "the discarded edit never reaches the file");
        }

        [Test]
        public void Save_WritesExactlyTheEditedKnob_AndALaterDiscardRestoresTheSavedValue()
        {
            var path = AssetDatabase.GetAssetPath(jump);
            var before = File.ReadAllLines(path);
            Assume.That(jump.streakFan, Is.Not.EqualTo(7.25f));
            snapshot.Take(jump);

            Edit(jump, "streakFan", 7.25f);
            snapshot.Save(jump);

            var after = File.ReadAllLines(path);
            Assert.IsFalse(EditorUtility.IsDirty(jump), "Save writes the asset to disk");
            Assert.IsFalse(snapshot.HasUnsavedEdits(jump));
            Assert.That(after.Length, Is.EqualTo(before.Length));
            var changed = Enumerable.Range(0, before.Length).Where(line => before[line] != after[line]);
            Assert.That(changed.Select(line => after[line].Trim()), Is.EqualTo(new[] { "streakFan: 7.25" }));

            Edit(jump, "streakFan", 9f);
            var revision = jump.Revision;
            snapshot.Discard(jump);
            Assert.That(jump.Revision, Is.GreaterThan(revision), "a Discard reaches a live jump like an edit");
            Assert.That(jump.streakFan, Is.EqualTo(7.25f), "Discard restores the last save");
            Assert.IsFalse(EditorUtility.IsDirty(jump));
            Assert.That(File.ReadAllLines(path), Is.EqualTo(after));
        }

        [Test]
        public void Discard_LeavesAnAssetDirtyThatWasDirtyBeforeThePreview()
        {
            EditorUtility.SetDirty(jump);
            snapshot.Take(jump);

            Edit(jump, "streakFan", jump.streakFan + 3f);
            snapshot.Discard(jump);

            Assert.IsTrue(EditorUtility.IsDirty(jump), "edits from before the preview still reach the next save");
        }

        [Test]
        public void CanopyNestedEditsAndImport_ApplyInPlace_AndDiscardRestoresTheSavedBlock()
        {
            var path = AssetDatabase.GetAssetPath(canopy);
            var before = File.ReadAllBytes(path);
            snapshot.Take(canopy);
            Edit(canopy, "lowHull.settings.glow", 1.7f);
            using (var serialized = new SerializedObject(canopy))
            {
                serialized.FindProperty("lowHull.fields").intValue = (int)CanopyFields.Glow;
                serialized.ApplyModifiedProperties();
            }
            Assert.That(canopy.Resolve(CanopyState.LowHull).glow, Is.EqualTo(1.7f), "nested edits apply live");
            Assert.That(snapshot.HasUnsavedEdits(canopy), Is.True);
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(before), "nothing reaches the file before Save");

            snapshot.Save(canopy);
            var export = AssetDatabase.LoadAssetAtPath<TextAsset>(
                "Assets/Scripts/Editor/Tests/EditMode/Rendering/Projection/OwnerSettings.json").text;
            CanopyTunerSettings.Parse(export).Apply(canopy, CanopyState.LowHull);
            Assert.That(canopy.lowHull.fields, Is.EqualTo(CanopyFields.Glow | CanopyTunerSettings.Fields));
            Assert.That(snapshot.HasUnsavedEdits(canopy), Is.True, "an import is an unsaved edit");
            snapshot.Discard(canopy);
            Assert.That(canopy.Resolve(CanopyState.LowHull).glow, Is.EqualTo(1.7f));
            Assert.That(canopy.lowHull.fields, Is.EqualTo(CanopyFields.Glow));
            Assert.That(snapshot.HasUnsavedEdits(canopy), Is.False);
        }

        [Test]
        public void Resolve_AsksOnlyForEditedAssets_AndAnEditSetBackEndsClean()
        {
            snapshot.Take(recap, jump);
            var asked = new List<IReadOnlyList<string>>();

            snapshot.Resolve(names =>
            {
                asked.Add(names);
                return false;
            });
            Assert.That(asked, Is.Empty, "untouched assets never ask");

            var saved = recap.BannerInSeconds;
            Edit(recap, "bannerInSeconds", saved + 1f);
            Edit(recap, "bannerInSeconds", saved);
            Assert.IsFalse(snapshot.HasUnsavedEdits(recap), "an edit set back to the saved value is no unsaved edit");
            Assert.IsTrue(EditorUtility.IsDirty(recap));

            Edit(jump, "streakFan", jump.streakFan + 3f);
            snapshot.Resolve(names =>
            {
                asked.Add(names);
                return true;
            });
            Assert.That(asked.Single(), Is.EqualTo(new[] { jump.name }));
            Assert.IsFalse(snapshot.HasUnsavedEdits(jump), "Save leaves nothing unsaved");
            Assert.IsFalse(EditorUtility.IsDirty(jump), "Save wrote the edited asset");
            Assert.IsFalse(EditorUtility.IsDirty(recap), "the set-back asset ends as clean as it started");
        }

        private T CopyOfShipped<T>(string shipped) where T : ScriptableObject
        {
            var path = $"{folder}/{Path.GetFileName(shipped)}";
            Assert.IsTrue(AssetDatabase.CopyAsset(shipped, path));
            return AssetDatabase.LoadAssetAtPath<T>(path);
        }

        // The panel's own edit path.
        private static void Edit(Object asset, string knob, float value)
        {
            using var serialized = new SerializedObject(asset);
            serialized.FindProperty(knob).floatValue = value;
            serialized.ApplyModifiedProperties();
        }
    }
}
