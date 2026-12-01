using System.Collections.Generic;
using Asteroids.Fields.Core;
using NUnit.Framework;
using UnityEngine;

namespace Tests.EditMode
{
    [TestFixture]
    [Category("Asteroids")]
    public class AsteroidFieldDensityZoneEditModeTests
    {
        private static FieldGenerationParams RidgedBaseline(DensityZone[] zones = null) => new()
        {
            CellSize = 5f,
            AverageAsteroidsPerCell = 0.6f,
            NoiseFrequency = 0.1f,
            DensityMultiplierRange = new Vector2(0.05f, 0.76f),
            FieldRadius = 500f,
            NoiseOctaves = 4,
            NoiseLacunarity = 2.97f,
            NoisePersistence = 0.222f,
            RidgedNoise = true,
            NoiseContrast = 5.18f,
            DensityFloor = 0.238f,
            WarpStrength = 2.15f,
            WarpFrequency = 1.12f,
            DensityZones = zones,
            MeshVolumes = new[] { 1f },
            MeshDensity = 1f,
            MassScaleRange = new Vector2(1f, 1f),
            VelocityRange = Vector2.zero,
            SpinRange = Vector2.zero,
        };

        [Test]
        public void NullOrEmptyZones_MatchesBaselineBitForBit()
        {
            var baseline = new AsteroidFieldLayout(12345, RidgedBaseline(null));
            var empty = new AsteroidFieldLayout(12345, RidgedBaseline(System.Array.Empty<DensityZone>()));

            for (var cx = -10; cx <= 10; cx++)
                for (var cy = -10; cy <= 10; cy++)
                    Assert.AreEqual(baseline.DensityMultiplier(cx, cy), empty.DensityMultiplier(cx, cy));
        }

        [Test]
        public void ZeroMultiplierDisk_ClearsCore_FeathersFalloff_AndLeavesOutsideUntouched()
        {
            var zone = new DensityZone
            {
                Shape = DensityZoneShape.Disk,
                Center = Vector2.zero,
                Radius = 25f,
                Falloff = 15f,
                Multiplier = 0f,
            };

            Assert.AreEqual(0f, zone.Evaluate(new Vector2(0f, 0f)), 1e-5f);
            Assert.AreEqual(0f, zone.Evaluate(new Vector2(25f, 0f)), 1e-5f);

            var mid = zone.Evaluate(new Vector2(32.5f, 0f));
            Assert.Greater(mid, 0.2f);
            Assert.Less(mid, 0.8f);

            Assert.AreEqual(1f, zone.Evaluate(new Vector2(40f, 0f)), 1e-5f);
            Assert.AreEqual(1f, zone.Evaluate(new Vector2(90f, 0f)), 1e-5f);

            var layout = new AsteroidFieldLayout(12345, RidgedBaseline(new[] { zone }));
            for (var cx = -4; cx <= 3; cx++)
                for (var cy = -4; cy <= 3; cy++)
                {
                    var pos = new Vector2((cx + 0.5f) * 5f, (cy + 0.5f) * 5f);
                    if (pos.magnitude <= 25f)
                        Assert.AreEqual(0f, layout.DensityMultiplier(cx, cy));
                }
        }

        [Test]
        public void CapsuleZone_AppliesAlongSegment_AndClearOverridesDenseOverlap()
        {
            var denseDisk = new DensityZone
            {
                Shape = DensityZoneShape.Disk,
                Center = new Vector2(0f, 0f),
                Radius = 60f,
                Falloff = 10f,
                Multiplier = 2.2f,
            };
            var clearLane = new DensityZone
            {
                Shape = DensityZoneShape.Capsule,
                Center = new Vector2(-80f, 0f),
                End = new Vector2(80f, 0f),
                Radius = 12f,
                Falloff = 10f,
                Multiplier = 0f,
            };

            var zones = new[] { denseDisk, clearLane };
            Assert.AreEqual(0f, DensityZone.EvaluateCombined(zones, new Vector2(0f, 0f)), 1e-5f);
            Assert.AreEqual(0f, DensityZone.EvaluateCombined(zones, new Vector2(50f, 8f)), 1e-5f);
            Assert.AreEqual(2.2f, DensityZone.EvaluateCombined(zones, new Vector2(0f, 35f)), 1e-5f);
        }

        [Test]
        public void DenseZone_RaisesCellRockCounts_AndStaysDeterministic()
        {
            var dense = new DensityZone
            {
                Shape = DensityZoneShape.Disk,
                Center = Vector2.zero,
                Radius = 50f,
                Falloff = 10f,
                Multiplier = 2.0f,
            };

            var baseLayout = new AsteroidFieldLayout(777, RidgedBaseline(null));
            var denseLayoutA = new AsteroidFieldLayout(777, RidgedBaseline(new[] { dense }));
            var denseLayoutB = new AsteroidFieldLayout(777, RidgedBaseline(new[] { dense }));

            var baseTotal = 0;
            var denseTotal = 0;
            var specsA = new List<FieldAsteroidSpec>();
            var specsB = new List<FieldAsteroidSpec>();

            for (var cx = -8; cx < 8; cx++)
            {
                for (var cy = -8; cy < 8; cy++)
                {
                    baseTotal += baseLayout.CountForCell(cx, cy);
                    denseTotal += denseLayoutA.CountForCell(cx, cy);

                    specsA.Clear();
                    specsB.Clear();
                    denseLayoutA.GenerateCell(cx, cy, specsA);
                    denseLayoutB.GenerateCell(cx, cy, specsB);
                    Assert.AreEqual(specsA.Count, specsB.Count);
                    for (var i = 0; i < specsA.Count; i++)
                    {
                        Assert.AreEqual(specsA[i].Id, specsB[i].Id);
                        Assert.AreEqual(specsA[i].PlanePosition, specsB[i].PlanePosition);
                    }
                }
            }

            Assert.Greater(denseTotal, baseTotal * 1.5f, "Dense zone raises rock count across the sculpted region.");
        }
    }
}
