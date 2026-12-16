#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Capture.Recording;
using NUnit.Framework;
using Ships.Loadout;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Recording
{
    [Category("Camera"), Category("RequiresGraphics")]
    public sealed class CapturePresetPlayModeTests
    {
        private IEpisodeCapture capture;
        private bool priorAsyncShaders;

        [SetUp]
        public void SetUp()
        {
            priorAsyncShaders = EditorSettings.asyncShaderCompilation;
            EditorSettings.asyncShaderCompilation = true;
            Time.captureDeltaTime = 0;
            capture = TestAssets.NewNativeCapture();
        }

        [TearDown]
        public void TearDown()
        {
            if (capture is Object module && module) Object.DestroyImmediate(module);
            EditorSettings.asyncShaderCompilation = priorAsyncShaders;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator NeutralLineup_ShowsEveryHullInItsOwnCell_AndRestoresTheEditor()
        {
            yield return null;
            var chassis = AssetDatabase.LoadAssetAtPath<ItemCatalog>(ItemCatalog.AssetPath).Chassis;
            var priorPresentation = CaptureViewAssertions.PresentationSnapshot();
            var priorView = CaptureViewAssertions.ViewSnapshot();
            var prepare = capture.GetType().GetMethod("PrepareLineupNeutral");
            var unrigged = chassis.Where(ship => !ship.VisualRig).Take(1).ToArray();
            Assert.Throws<TargetInvocationException>(() => prepare.Invoke(capture, new object[] { unrigged }));
            Assert.AreEqual(priorPresentation, CaptureViewAssertions.PresentationSnapshot());

            var subjects = chassis.Where(ship => ship.VisualRig).Take(5).ToArray();
            using ((IDisposable)prepare.Invoke(capture, new object[] { subjects }))
            {
                Assert.IsFalse(EditorSettings.asyncShaderCompilation, "Hulls must film in their own colours, not a loading placeholder.");
                var prepared = CaptureViewAssertions.PresentationSnapshot();
                using var recording = capture.Prepare(new CaptureRequest("results/capture", "lineup-neutral",
                    TestAssets.CaptureCommit(), 1024, 256, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")));
                yield return recording.Ready;
                yield return null;
                recording.Start();
                for (var frame = 0; frame < 6; frame++) yield return null;
                var result = recording.Finish();
                Assert.AreEqual(prepared, CaptureViewAssertions.PresentationSnapshot(), "recording cleanup preserves the prepared view's settings");
                AssertEveryCellHoldsAHull(Directory.GetFiles(result.FrameDirectory, "*.png").Max(), subjects.Length);
                Debug.Log("[Capture] neutral lineup -> " + result.FrameDirectory);
            }
            yield return CaptureViewAssertions.Restored(priorPresentation, priorView);
        }

        private static void AssertEveryCellHoldsAHull(string file, int cells)
        {
            var image = new Texture2D(2, 2);
            try
            {
                Assert.IsTrue(ImageConversion.LoadImage(image, File.ReadAllBytes(file)));
                var pixels = image.GetPixels32();
                var hullPixels = new int[cells];
                for (var i = 0; i < pixels.Length; i++)
                    if (Math.Max(pixels[i].r, Math.Max(pixels[i].g, pixels[i].b)) > 80)
                        hullPixels[i % image.width * cells / image.width]++;
                Assert.That(hullPixels, Is.All.GreaterThan(100), "every chassis occupies visible pixels in the row");
            }
            finally { Object.DestroyImmediate(image); }
        }
    }
}
#endif
