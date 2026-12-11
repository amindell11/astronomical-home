using System;
using Combat.Projectiles;
using Combat.Weapons.Conditions;
using Combat.Weapons.Arsenal;
using NUnit.Framework;
using UI.Hangar.Displays.Range;
using UI.Hangar.Displays.Range.Ordnance;
using UnityEngine;

namespace Tests.EditMode.Hangar
{
    [Category("UI")]
    public sealed class RangeScenesEditModeTests : RangeSceneFixture
    {
        private const string LasersPath = "Assets/Prefabs/Weapons/Lasers.prefab";
        private const string TurboPath = "Assets/Prefabs/Weapons/TurboLasers.prefab";
        private const string RippersPath = "Assets/Prefabs/Weapons/Rippers.prefab";
        private const string MissilesPath = "Assets/Prefabs/Weapons/Missiles.prefab";
        private const string ElitePath = "Assets/Prefabs/Weapons/EliteMissiles.prefab";
        private const string GrenadesPath = "Assets/Prefabs/Weapons/Grenades.prefab";
        private const string CannonPath = "Assets/Prefabs/Weapons/Cannon.prefab";
        private const string MinesPath = "Assets/Prefabs/Weapons/IonMines.prefab";
        private const string HarpoonsPath = "Assets/Prefabs/Weapons/Harpoons.prefab";

        [Test]
        public void EachWeapon_UsesItsOwnScene()
        {
            var lane = new RangeLane(look, 786f);

            Assert.IsInstanceOf<BoltScene>(RangeScenes.For(Load(LasersPath), shooter, look, lane));
            Assert.IsInstanceOf<BoltScene>(RangeScenes.For(Load(TurboPath), shooter, look, lane));
            Assert.IsInstanceOf<BoltScene>(RangeScenes.For(Load(RippersPath), shooter, look, lane));
            Assert.IsInstanceOf<CannonScene>(RangeScenes.For(Load(CannonPath), shooter, look, lane));
            Assert.IsInstanceOf<ScattergunScene>(RangeScenes.For(Load(ScattergunPath), shooter, look, lane));
            Assert.IsInstanceOf<RailgunScene>(RangeScenes.For(Load(RailgunPath), shooter, look, lane));
            Assert.IsInstanceOf<MissilesScene>(RangeScenes.For(Load(MissilesPath), shooter, look, lane));
            Assert.IsInstanceOf<MissilesScene>(RangeScenes.For(Load(ElitePath), shooter, look, lane));
            Assert.IsInstanceOf<GrenadeScene>(RangeScenes.For(Load(GrenadesPath), shooter, look, lane));
            Assert.IsInstanceOf<IonMineScene>(RangeScenes.For(Load(MinesPath), shooter, look, lane));
            Assert.IsInstanceOf<HarpoonScene>(RangeScenes.For(Load(HarpoonsPath), shooter, look, lane));
        }

        [Test]
        public void EveryOfferedWeapon_HasARangeScene()
        {
            var offer = UnityEditor.AssetDatabase.LoadAssetAtPath<Game.GameHost>("Assets/Prefabs/Game/GameHost.prefab").hangarOffer;
            var lane = new RangeLane(look, 786f);
            foreach (var weapon in offer.weapons)
                if (weapon) Assert.IsNotNull(RangeScenes.For(weapon, shooter, look, lane), weapon.name);
        }

        [Test]
        public void Cannon_FiresAtItsCooldown_UntilTheRivalDiesOrLeavesReach()
        {
            var weapon = (Cannons)Load(CannonPath);
            var scene = CannonPicture(weapon);
            var slug = (Pellet)weapon.projectilePrefab;
            var interval = weapon.CooldownCondition.SecondsBetweenShots;
            var last = scene.Shots - 1;

            Assert.AreEqual(slug.MaxDistance, scene.Reach().To);
            Assert.That(scene.KickSpeed, Is.EqualTo(weapon.Recoil / shooter.mass).Within(1e-3f));
            Assert.That(scene.PushSpeed, Is.EqualTo(slug.Knockback / look.Rival.Mass).Within(1e-3f));
            Assert.That(scene.Shots, Is.GreaterThanOrEqualTo(1));
            for (var i = 0; i < last; i++)
            {
                Assert.IsTrue(scene.Landed(i), $"shot {i} lands");
                Assert.IsFalse(scene.Kills(i), $"shot {i} leaves the rival alive");
                Assert.That(scene.Fired(i + 1) - scene.Fired(i), Is.EqualTo(interval).Within(1e-4f), $"shot {i + 1}");
            }

            Assert.IsTrue(scene.Kills(last) || !scene.Landed(last),
                "the final shot either kills the rival or fires past reach");

            Assert.That(scene.Target(scene.Ends(0)),
                Is.EqualTo(Mathf.Min(look.TargetNear, slug.MaxDistance)).Within(1e-4f));
            Assert.That(scene.Dead0, Is.GreaterThan(scene.Ends(last)));
            Assert.That(scene.SimLength, Is.GreaterThanOrEqualTo(scene.Dead0));
            Assert.That(scene.SimLength, Is.GreaterThanOrEqualTo(scene.Fired(last) + interval - 1e-4f));
        }

        [Test]
        public void Cannon_EachHitShovesTheRivalDownTheRangeLane()
        {
            var scene = CannonPicture((Cannons)Load(CannonPath));

            Assert.That(scene.PushSpeed, Is.GreaterThan(0f));
            for (var i = 0; i < scene.Shots; i++)
            {
                if (!scene.Landed(i)) continue;
                var hit = scene.Ends(i);
                Assert.That(scene.Target(hit + 0.25f), Is.GreaterThan(scene.Target(hit)), $"shot {i}");
            }
        }

        [Test]
        public void Cannon_RecoilKicksTheShooter_ThenItReturnsToStation()
        {
            var gun = PictureGun<Cannons>(CannonPath);
            SetAuthored(gun, "recoil", 3000f);
            SetAuthored(gun, "thrustStall", 0.12f);
            SetAuthored(gun, "assistPause", 0.35f);
            SetAuthored(gun.GetComponent<Cooldown>(), "fireRate", 1.5f);
            var scene = CannonPicture(gun);
            var fired = scene.Fired(0);
            var drifted = StagedHull.Coast(scene.KickSpeed, shooter.Engine.linearDrag, 0.35f);

            Assert.That(scene.KickSpeed, Is.EqualTo(3000f / shooter.mass).Within(1e-3f));
            Assert.That(scene.Shooter(fired), Is.EqualTo(0f).Within(1e-4f), "on station as it fires");
            Assert.That(scene.Shooter(fired + 0.35f), Is.EqualTo(-drifted).Within(1e-3f), "drifts back unassisted");
            Assert.That(scene.Shooter(fired + 1.5f), Is.EqualTo(0f).Within(1e-3f), "home by the next shot");
            Assert.That(scene.Shooter(scene.SimLength), Is.EqualTo(0f).Within(1e-3f), "home as the loop closes");
            Assert.IsNull(scene.Caution(fired - 0.01f));
            Assert.AreEqual("RECOIL", scene.Caution(fired + 0.01f));
            Assert.IsNull(scene.Caution(fired + 0.36f));
        }

        [Test]
        public void Cannon_WithNoRecoil_HoldsStation()
        {
            var gun = PictureGun<Cannons>(CannonPath);
            SetAuthored(gun, "recoil", 0f);
            var scene = CannonPicture(gun);

            Assert.That(scene.KickSpeed, Is.EqualTo(0f).Within(1e-6f));
            for (var t = 0f; t < scene.SimLength; t += 0.05f)
            {
                Assert.That(scene.Shooter(t), Is.EqualTo(0f).Within(1e-6f), $"t={t}");
                Assert.IsNull(scene.Caution(t), $"t={t}");
            }
        }

        [Test]
        public void Cannon_DrawsEveryFrameOfItsLoop()
        {
            var scene = CannonPicture((Cannons)Load(CannonPath));
            var host = new GameObject("range ink", typeof(RangeInk));
            try
            {
                var ink = host.GetComponent<RangeInk>();
                var readouts = new RangeReadouts(ink, look, 786f);
                var shown = scene.ShownLength(scene.Compress);
                Assert.That(shown, Is.GreaterThan(0f));
                for (var tau = 0f; tau < shown; tau += 1f / 60f)
                {
                    var t = scene.ToSim(tau, scene.Compress);
                    ink.Clear();
                    readouts.ClearLabel();
                    scene.DrawLane(ink, t, tau);
                    scene.DrawReadout(readouts, t);
                    Assert.AreEqual("COOLDOWN", readouts.Name);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void Ordnance_CompressesDeadTimeAfterThePicture()
        {
            Assert.That(look.OrdnanceDeadCompress, Is.EqualTo(8f).Within(1e-4f));
            var missiles = MissilePicture();
            var grenades = GrenadePicture();
            var mines = MinePicture();
            var harpoons = HarpoonPicture();
            Assert.That(missiles.Compress, Is.EqualTo(8f).Within(1e-4f));
            Assert.That(grenades.Compress, Is.EqualTo(8f).Within(1e-4f));
            Assert.That(mines.Compress, Is.EqualTo(8f).Within(1e-4f));
            Assert.That(harpoons.Compress, Is.EqualTo(8f).Within(1e-4f));
            Assert.That(missiles.Dead0, Is.GreaterThanOrEqualTo(missiles.FlightEnd + look.HitHold - 1e-3f));
            Assert.That(missiles.ToSim(missiles.Dead0 + 1f, missiles.Compress),
                Is.EqualTo(missiles.Dead0 + 8f).Within(1e-3f));
        }

        [Test]
        public void Missiles_FollowTheLockTheReachAndTheRack()
        {
            var weapon = (Missiles)Load(MissilesPath);
            var scene = MissilePicture();
            var sensor = weapon.TargetingComputer;
            var missile = weapon.projectilePrefab;

            Assert.That(scene.LockDuration, Is.EqualTo(sensor.LockOnTime).Within(1e-4f));
            Assert.That(scene.LaunchTime,
                Is.EqualTo(scene.LockStart + sensor.LockOnTime + look.MissilePressDelay).Within(1e-4f));
            Assert.IsTrue(scene.Hit);
            Assert.That(scene.FlightEnd, Is.GreaterThan(scene.LaunchTime));
            Assert.That(scene.FlightEnd - scene.LaunchTime, Is.LessThan(missile.MaxLifetime));
            var reach = scene.Reach();
            Assert.That(reach.To, Is.EqualTo(missile.Reach).Within(1e-3f));
            Assert.That(reach.To, Is.GreaterThan(RangeLane.Units));
            Assert.AreEqual(Mathf.RoundToInt(missile.Reach).ToString(), reach.Label);
            Assert.AreEqual("SHIELD SKIPPED", scene.Caution(scene.FlightEnd + .05f));
            Assert.IsNull(scene.Caution(scene.FlightEnd - .05f));
            Assert.IsNull(scene.Caution(scene.FlightEnd + look.HitHold));
            AssertRack(scene.AmmoAt, scene.LaunchTime, weapon.Rounds);
        }

        [Test]
        public void EliteMissiles_UseTheSameSceneWithTheirOwnRack()
        {
            var stock = (Missiles)Load(MissilesPath);
            var elite = (Missiles)Load(ElitePath);
            var scene = (MissilesScene)RangeScenes.For(elite, shooter, look, new RangeLane(look, 786f));

            Assert.AreNotEqual(stock.Rounds.MaxAmmo, elite.Rounds.MaxAmmo);
            Assert.AreEqual(elite.Rounds.MaxAmmo, scene.AmmoAt(0f).Count);
            Assert.AreEqual(elite.Rounds.MaxAmmo - 1, scene.AmmoAt(scene.LaunchTime).Count);
            Assert.That(scene.Reach().To, Is.EqualTo(elite.projectilePrefab.Reach).Within(1e-3f));
        }

        [Test]
        public void Grenades_LobToTheChargeRange_AndPushWithTheWave()
        {
            var weapon = (Grenades)Load(GrenadesPath);
            var scene = GrenadePicture();
            var charge = weapon.ProjectilePrefab;
            var wave = charge.WavePrefab;
            var ahead = look.GrenadeEnemyAhead;
            var side = look.GrenadeEnemySide;
            var outDist = Mathf.Sqrt(ahead * ahead + side * side);
            var falloff = ConcussionWave.Falloff(outDist, wave.MaxRadius, wave.ImpulseFalloffPower);

            Assert.That(scene.Flight, Is.EqualTo(charge.FlightTime(weapon.Range)).Within(1e-4f));
            Assert.That(scene.Detonation,
                Is.EqualTo(scene.Press + Mathf.Max(scene.Flight, charge.armingTime)).Within(1e-4f));
            Assert.That(scene.Reach().To, Is.EqualTo(weapon.Range).Within(1e-4f));
            Assert.That(scene.PushSpeed, Is.EqualTo(wave.Impulse * falloff / look.Minion.Mass).Within(1e-3f));
            Assert.IsNull(scene.Caution(scene.Detonation));
            AssertRack(scene.AmmoAt, scene.Press, weapon.Rounds);
        }

        [Test]
        public void IonMines_StallSilencesTheGuns_AndHaveNoForwardReach()
        {
            var weapon = (IonMines)Load(MinesPath);
            var scene = MinePicture();
            var mine = weapon.ProjectilePrefab;
            var blast = mine.BlastPrefab;

            Assert.IsFalse(scene.Reach().Drawn);
            Assert.That(scene.ChaseSpeed, Is.EqualTo(look.ChaseEngine.maxSpeed).Within(1e-4f));
            Assert.That(scene.BoltSpeed, Is.EqualTo(look.PursuerGun.ProjectileSpeed).Within(1e-4f));
            Assert.That(scene.BoltInterval, Is.EqualTo(look.PursuerGun.CooldownCondition.FireRate).Within(1e-4f));
            Assert.That(scene.TripAge, Is.GreaterThanOrEqualTo(mine.ArmingTime));
            Assert.That(scene.TripAge, Is.LessThan(mine.FuseTime));
            Assert.That(scene.StallLength, Is.EqualTo(blast.StallSeconds).Within(1e-3f));
            Assert.IsFalse(scene.FiresDuringStall);
            Assert.AreEqual("NO DAMAGE", scene.Caution(scene.StallStart + .05f));
            Assert.IsNull(scene.Caution(scene.StallStart - .05f));
            Assert.IsNull(scene.Caution(scene.StallEnd));
            AssertRack(scene.AmmoAt, scene.DropTime, weapon.Rounds);
        }

        [Test]
        public void Harpoons_HookTrawlAndThrowIntoTheRock_AndFollowTheRack()
        {
            var weapon = (Harpoons)Load(HarpoonsPath);
            var scene = HarpoonPicture();
            var harpoon = weapon.ProjectilePrefab;
            var cable = weapon.TrawlSpec;
            var enemyStart = Mathf.Min(look.TargetNear, harpoon.MaxDistance);
            var throwSpeed = Mathf.Min(weapon.TrawlThrowSpeed, weapon.TrawlThrowMaxImpulse / look.Minion.Mass);

            Assert.AreEqual(HarpoonMode.Trawl, weapon.Mode);
            Assert.That(scene.Flight, Is.EqualTo(enemyStart / harpoon.LaunchSpeed).Within(1e-4f));
            Assert.That(scene.HookTime, Is.EqualTo(scene.Press + scene.Flight).Within(1e-4f));
            Assert.That(scene.ThrowTime, Is.GreaterThan(scene.HookTime));
            Assert.That(scene.ThrowTime - scene.HookTime, Is.LessThan(cable.MaxSeconds));
            Assert.That(scene.ThrowSpeed, Is.EqualTo(throwSpeed).Within(1e-3f));
            Assert.That(scene.StallEnd,
                Is.EqualTo(scene.ThrowTime + weapon.TrawlThrowEnginesOutSeconds).Within(1e-4f));
            Assert.That(scene.SlamTime, Is.GreaterThan(scene.ThrowTime));

            Assert.That(scene.EnemyAt(scene.HookTime), Is.EqualTo(enemyStart).Within(1e-4f));
            Assert.That(scene.EnemyAt(scene.ThrowTime - 1e-3f), Is.LessThan(enemyStart));
            Assert.That(scene.EnemyAt(scene.ThrowTime - 1e-3f), Is.GreaterThanOrEqualTo(cable.MinLength));
            Assert.That(scene.EnemyAt(scene.SlamTime), Is.GreaterThan(enemyStart));
            Assert.That(scene.EnemyAt(scene.SlamTime), Is.LessThan(look.TargetFar));
            Assert.That(scene.EnemyAt(scene.Dead0), Is.EqualTo(enemyStart).Within(1e-3f));
            Assert.That(scene.Dead0, Is.LessThanOrEqualTo(scene.SimLength));

            Assert.That(scene.Reach().To, Is.EqualTo(harpoon.MaxDistance).Within(1e-4f));
            Assert.IsNull(scene.Caution(scene.ThrowTime));
            AssertRack(scene.AmmoAt, scene.Press, weapon.Rounds);
        }

        [Test]
        public void Lanes_FollowTheFirePattern()
        {
            var lane = new RangeLane(look, 786f);
            var lasers = (BoltScene)RangeScenes.For(Load(LasersPath), shooter, look, lane);
            var turbo = (BoltScene)RangeScenes.For(Load(TurboPath), shooter, look, lane);
            var rippers = (BoltScene)RangeScenes.For(Load(RippersPath), shooter, look, lane);

            Assert.AreEqual(1, lasers.LaneCount);
            Assert.That(lasers.Lane(0, 0), Is.EqualTo(0f).Within(1e-4f));

            Assert.AreEqual(2, turbo.LaneCount);
            Assert.Less(turbo.Lane(0, 0), 0f);
            Assert.That(turbo.Lane(0, 0), Is.EqualTo(-turbo.Lane(0, 1)).Within(1e-4f));

            Assert.AreEqual(1, rippers.LaneCount);
            Assert.That(rippers.Lane(0, 0), Is.EqualTo(-rippers.Lane(1, 0)).Within(1e-4f));
            Assert.Less(rippers.Lane(0, 0), 0f);
        }

        [Test]
        public void Lane_AtTheDesignWidth_IsElevenAndAHalfPixelsPerUnit()
        {
            Assert.That(new RangeLane(look, 786f).Ppu, Is.EqualTo(11.5f).Within(1e-4f));
        }

        private MissilesScene MissilePicture() =>
            (MissilesScene)RangeScenes.For(Load(MissilesPath), shooter, look, new RangeLane(look, 786f));

        private GrenadeScene GrenadePicture() =>
            (GrenadeScene)RangeScenes.For(Load(GrenadesPath), shooter, look, new RangeLane(look, 786f));

        private IonMineScene MinePicture() =>
            (IonMineScene)RangeScenes.For(Load(MinesPath), shooter, look, new RangeLane(look, 786f));

        private HarpoonScene HarpoonPicture() =>
            (HarpoonScene)RangeScenes.For(Load(HarpoonsPath), shooter, look, new RangeLane(look, 786f));

        private CannonScene CannonPicture(Cannons weapon) =>
            (CannonScene)RangeScenes.For(weapon, shooter, look, new RangeLane(look, 786f));

        private static void AssertRack(Func<float, AmmoFill> ammo, float shot, Rounds rounds)
        {
            var before = ammo(0f);
            Assert.AreEqual(rounds.MaxAmmo, before.Count, "before the launch");
            Assert.That(before.Progress, Is.EqualTo(0f).Within(1e-4f));

            var launched = ammo(shot);
            Assert.AreEqual(rounds.MaxAmmo - 1, launched.Count, "at the launch");
            Assert.That(launched.Progress, Is.EqualTo(0f).Within(1e-4f));

            var partial = ammo(shot + rounds.ReloadTime * .5f);
            Assert.AreEqual(rounds.MaxAmmo - 1, partial.Count, "halfway back");
            Assert.That(partial.Progress, Is.EqualTo(.5f).Within(1e-3f));

            var restored = ammo(shot + rounds.ReloadTime);
            Assert.AreEqual(rounds.MaxAmmo, restored.Count, "the round is back");
            Assert.That(restored.Progress, Is.EqualTo(0f).Within(1e-4f));
        }
    }
}
