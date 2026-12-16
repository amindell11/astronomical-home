using System.Collections.Generic;
using NUnit.Framework;
using UI.Hangar;
using UnityEngine;

namespace Tests.EditMode.Hangar
{
    [Category("UI")]
    public class HangarPreviewFramingEditModeTests
    {
        private const float FovDeg = 30f;
        private static readonly Vector3 CameraDirection = new Vector3(0f, 0.55f, -1f).normalized;

        private static IEnumerable<TestCaseData> Hulls()
        {
            var stage = new Vector3(0f, -1000f, 0f);
            yield return new TestCaseData(new Bounds(Vector3.zero, new Vector3(8f, 1.2f, 3f)), Vector3.zero)
                .SetName("{m}(Elongated)");
            yield return new TestCaseData(
                new Bounds(stage + new Vector3(0.6f, 0.4f, -0.5f), new Vector3(6.4f, 1f, 2.4f)), stage)
                .SetName("{m}(OffCentre)");
            yield return new TestCaseData(new Bounds(Vector3.zero, Vector3.one * 0.2f), Vector3.zero)
                .SetName("{m}(Tiny)");
        }

        [TestCaseSource(nameof(Hulls))]
        [Category("Smoke")]
        public void Hull_StaysInFrustum_WhileBanking(Bounds bounds, Vector3 anchor)
        {
            AssertSweptBoundsInFrustum(bounds, anchor);
        }

        [Test]
        public void ElongatedHull_FillsTheSameShareOfTheFrame_AtAnyAuthoredScale()
        {
            float Share(float scale) => MaxProjectedFrustumRatio(
                new Bounds(Vector3.zero, new Vector3(8f, 1.2f, 3f) * scale), Vector3.zero);

            Assert.GreaterOrEqual(Share(1f), 0.5f, "framing is far looser than the swept bounds require");
            Assert.That(Share(2f), Is.EqualTo(Share(1f)).Within(0.01f), "a ship authored twice as big looks no closer");
        }

        private static void AssertSweptBoundsInFrustum(Bounds bounds, Vector3 anchor)
        {
            ForEachBankedCorner(bounds, anchor, (local, limit, label) =>
            {
                Assert.Greater(local.z, 0f, label);
                Assert.LessOrEqual(Mathf.Abs(local.x), limit, label);
                Assert.LessOrEqual(Mathf.Abs(local.y), limit, label);
            });
        }

        private static float MaxProjectedFrustumRatio(Bounds bounds, Vector3 anchor)
        {
            var maxRatio = 0f;
            ForEachBankedCorner(bounds, anchor, (local, limit, _) =>
                maxRatio = Mathf.Max(maxRatio, Mathf.Max(Mathf.Abs(local.x), Mathf.Abs(local.y)) / limit));
            return maxRatio;
        }

        private delegate void CornerAssertion(Vector3 cameraLocal, float frustumHalfWidth, string label);

        private static void ForEachBankedCorner(Bounds bounds, Vector3 anchor, CornerAssertion assert)
        {
            var (focus, distance) = HangarPreviewStage.SolveFraming(bounds, anchor, FovDeg);
            var cameraPosition = focus + CameraDirection * distance;
            var worldToCamera = Quaternion.Inverse(Quaternion.LookRotation(focus - cameraPosition));
            var tanHalfFov = Mathf.Tan(FovDeg * 0.5f * Mathf.Deg2Rad);

            for (var angle = 0f; angle < 360f; angle += 5f)
            for (var bank = -60f; bank <= 60f; bank += 15f)
            for (var pitch = -20f; pitch <= 20f; pitch += 20f)
            {
                var rotation = Quaternion.Euler(pitch, angle, bank);
                var drift = new Vector3(.018f, .022f, 0f) * bounds.extents.magnitude;
                for (var i = 0; i < 8; i++)
                {
                    var sign = new Vector3((i & 1) * 2 - 1, ((i >> 1) & 1) * 2 - 1, ((i >> 2) & 1) * 2 - 1);
                    var corner = bounds.center + Vector3.Scale(bounds.extents, sign);
                    var posed = anchor + rotation * (corner - anchor) + drift;
                    var local = worldToCamera * (posed - cameraPosition);
                    assert(local, local.z * tanHalfFov, $"corner {i} at yaw {angle:F0}°, bank {bank:F0}°, pitch {pitch:F0}°");
                }
            }
        }
    }
}
