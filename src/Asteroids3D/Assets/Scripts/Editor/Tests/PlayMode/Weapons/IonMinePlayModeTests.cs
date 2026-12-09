#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using Combat.Projectiles;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Combat.Weapons.Conditions;
using Combat.Weapons.Mods;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Status;
using Substrate;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Weapons
{
    [Category("Weapons")]
    public class IonMinePlayModeTests : PlayModeWorldFixture
    {
        private const string PrefabPath = "Assets/Prefabs/Weapons/IonMines.prefab";
        private const string VirusModPath = "Assets/Settings/Weapons/Mods/Behaviours/Virus.asset";
        private const string FieldModPath = "Assets/Settings/Weapons/Mods/Behaviours/StaticField.asset";
        private const string MissilesPath = "Assets/Prefabs/Weapons/Missiles.prefab";
        private const string GrenadesPath = "Assets/Prefabs/Weapons/Grenades.prefab";
        private const string RailgunPath = "Assets/Prefabs/Weapons/Railgun.prefab";
        private const float Pad = 0.25f;
        private const float SettleTolerance = 0.15f;

        private readonly List<Ship> ships = new();
        private readonly List<Action> unsubscribes = new();

        private void OnSpawned(ITransientSpawner spawner, Action<MonoBehaviour, Action> handler)
        {
            spawner.Spawned += handler;
            unsubscribes.Add(() => spawner.Spawned -= handler);
        }

        public override void TearDown()
        {
            // Pooled mines and charges outlive a test; their handlers must not.
            foreach (var unsubscribe in unsubscribes) unsubscribe();
            unsubscribes.Clear();
            foreach (var ship in ships)
                if (ship) Object.DestroyImmediate(ship.gameObject);
            ships.Clear();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator Drop_FromAMovingCarrier_StartsAtTheRear_ThenSettlesAtRest()
        {
            var (carrier, mines) = Arm(moving: true);
            var forward = mines.FireDirection;
            Assert.That(Vector3.Dot(forward, carrier.transform.up), Is.GreaterThan(0.99f));
            carrier.Rigidbody.linearVelocity = forward * 12f;
            var origin = carrier.transform.position;
            var mine = Fire(mines);
            var body = mine.GetComponent<Rigidbody>();
            body.interpolation = RigidbodyInterpolation.None;
            var rear = GamePlane.WorldPointOnPlane(origin - forward * carrier.ShipRadius);
            Assert.That(Vector3.Distance(mine.transform.position, rear), Is.LessThan(0.05f));
            Assert.That(Vector3.Dot(body.linearVelocity, forward), Is.LessThan(0f));
            var settle = Drop(carrier, mines, forward);
            yield return UntilSettled(mine);
            Assert.That(body.linearVelocity.magnitude, Is.LessThan(0.01f));
            Assert.That(Vector3.Distance(mine.transform.position, settle), Is.LessThan(SettleTolerance));
            var rested = mine.transform.position;
            for (var i = 0; i < 8; i++)
                yield return new WaitForFixedUpdate();
            Assert.That(Vector3.Distance(mine.transform.position, rested), Is.LessThan(0.05f));
            Assert.That(body.linearVelocity.magnitude, Is.LessThan(0.01f));
            Assert.That(Vector3.Distance(mine.transform.position, settle), Is.LessThan(SettleTolerance));
            Assert.That(Vector3.Dot(carrier.transform.position - origin, forward), Is.GreaterThan(0.2f));
        }

        [Test]
        public void LaunchVelocity_IsTheSameFromAParkedOrMovingCarrier_AndPointsBackward()
        {
            var (_, parkedMines) = Arm();
            var (moving, movingMines) = Arm(moving: true);
            var apart = GamePlane.Right * 80f;
            moving.transform.position = apart;
            moving.Rigidbody.position = apart;
            var forward = moving.transform.up;
            moving.Rigidbody.linearVelocity = forward * 12f;
            var parkedVelocity = Fire(parkedMines).GetComponent<Rigidbody>().linearVelocity;
            var movingVelocity = Fire(movingMines).GetComponent<Rigidbody>().linearVelocity;
            Assert.That(Vector3.Distance(parkedVelocity, movingVelocity), Is.LessThan(0.01f));
            Assert.That(Vector3.Dot(movingVelocity, forward), Is.LessThan(0f));
        }

        [Test]
        public void Drop_WithTheMuzzleAimedBackward_StartsAtTheHullsRear()
        {
            var (carrier, mines) = Arm();
            var heading = carrier.transform.up;
            mines.transform.rotation = Quaternion.AngleAxis(180f, GamePlane.Normal) * mines.transform.rotation;
            Assert.That(Vector3.Dot(mines.FireDirection, heading), Is.LessThan(-0.99f));
            var mine = Fire(mines);
            var rear = GamePlane.WorldPointOnPlane(carrier.transform.position - heading * carrier.ShipRadius);
            Assert.That(Vector3.Distance(mine.transform.position, rear), Is.LessThan(0.05f));
        }

        [Test]
        public void DamageMods_DoNotFitTheMine()
        {
            var (_, mines) = Arm();
            Assert.IsFalse(mines.Supports(Combat.Weapons.Mods.WeaponModField.Damage));
        }

        [UnityTest]
        public IEnumerator SecondFire_WhileTheMineIsLive_SpendsNothing_AndFiresAgainOnceItIsGone()
        {
            var (_, mines) = Arm();
            var before = mines.Rounds.AmmoCount;
            var mine = Fire(mines);
            Assert.That(mines.Rounds.AmmoCount, Is.EqualTo(before - 1));
            Assert.IsNull(mines.Fire(Vector3.zero, Projectiles));
            Assert.That(mines.Rounds.AmmoCount, Is.EqualTo(before - 1));
            var cooldown = mines.GetComponent<Cooldown>();
            var budget = Mathf.CeilToInt((mine.FuseTime + cooldown.SecondsBetweenShots) / Time.fixedDeltaTime) + 5;
            yield return Until(() => !mine.gameObject.activeSelf, budget);
            Assert.IsFalse(mine.gameObject.activeSelf);
            yield return Until(() => mines.CanFire(), budget);
            Assert.IsNotNull(mines.Fire(Vector3.zero, Projectiles));
        }

        [Test]
        public void HoldTrigger_RefusesATargetBeyondTheLayRange()
        {
            var (_, mines) = Arm();
            Assert.IsTrue(mines.HoldTrigger(Target(mines.LayRange)));
            Assert.IsFalse(mines.HoldTrigger(Target(mines.LayRange + 1f)));
        }

        [UnityTest]
        public IEnumerator HoldTrigger_RefusesWhileAMineIsLive_EvenOffCooldown()
        {
            var (_, mines) = Arm();
            var mine = Fire(mines);
            var cooldown = mines.GetComponent<Cooldown>();
            yield return Until(() => cooldown.CanFire(), Mathf.CeilToInt(cooldown.SecondsBetweenShots / Time.fixedDeltaTime) + 5);
            Assert.IsTrue(mine.gameObject.activeSelf, "test premise: the cooldown ends before the fuse");
            Assert.IsTrue(mines.Live);
            Assert.IsFalse(mines.HoldTrigger(Target(mines.LayRange)), "one live mine at a time");
            yield return Until(() => !mine.gameObject.activeSelf, Mathf.CeilToInt(mine.FuseTime / Time.fixedDeltaTime) + 5);
            Assert.IsFalse(mines.Live);
            Assert.IsTrue(mines.HoldTrigger(Target(mines.LayRange)));
        }

        [UnityTest]
        public IEnumerator Proximity_WaitsUntilArmed_ThenStallsTheEnemy()
        {
            var (carrier, mines) = Arm();
            var forward = mines.FireDirection;
            var spec = mines.projectilePrefab;
            var enemy = Ship(1, Drop(carrier, mines, forward) + Beside(carrier, spec));
            Physics.SyncTransforms();
            var mine = Fire(mines);
            for (var i = 0; i < StepsBefore(spec.ArmingTime); i++)
                yield return new WaitForFixedUpdate();
            Assert.IsTrue(mine.gameObject.activeSelf, "an enemy in proximity before arming does not set it off");
            Assert.IsFalse(enemy.Status.Has(StatusEffect.Stalled));
            for (var i = 0; i < 3 && mine.gameObject.activeSelf; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsFalse(mine.gameObject.activeSelf);
            yield return Until(() => enemy.Status.Has(StatusEffect.Stalled), 50);
            Assert.IsTrue(enemy.Status.Has(StatusEffect.Stalled), "the blast front reaches it");
        }

        [UnityTest]
        public IEnumerator Proximity_TravelsWithTheMine_ThenStallsTheEnemy()
        {
            var (carrier, mines) = Arm();
            var forward = carrier.transform.up;
            var behind = -forward;
            var spec = mines.projectilePrefab;
            var enemy = Ship(1, behind * 200f);
            var hull = HullAlong(enemy, behind);
            var settle = Drop(carrier, mines, forward);
            var start = GamePlane.WorldPointOnPlane(carrier.transform.position + behind * carrier.ShipRadius);
            Park(enemy, settle + behind * (spec.ProximityRadius + hull - spec.DropGap * 0.5f));
            Assert.That(Vector3.Distance(settle, enemy.transform.position) - hull, Is.LessThan(spec.ProximityRadius),
                "test premise: the hull is inside proximity of the settle point");
            Assert.That(Vector3.Distance(start, enemy.transform.position) - hull, Is.GreaterThan(spec.ProximityRadius),
                "test premise: the hull is outside proximity of the start point");
            var mine = Fire(mines);
            for (var i = 0; i < StepsBefore(spec.ArmingTime); i++)
                yield return new WaitForFixedUpdate();
            Assert.IsTrue(mine.gameObject.activeSelf, "an enemy in proximity before arming does not set it off");
            for (var i = 0; i < 3 && mine.gameObject.activeSelf; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsFalse(mine.gameObject.activeSelf);
            yield return Until(() => enemy.Status.Has(StatusEffect.Stalled), 50);
            Assert.IsTrue(enemy.Status.Has(StatusEffect.Stalled), "the blast front reaches it");
        }

        [UnityTest]
        public IEnumerator Fuse_GoesOffWithNoEnemyNear()
        {
            var (_, mines) = Arm();
            var mine = Fire(mines);
            for (var i = 0; i < StepsBefore(mine.FuseTime); i++)
                yield return new WaitForFixedUpdate();
            Assert.IsTrue(mine.gameObject.activeSelf, "it waits out the fuse");
            for (var i = 0; i < 3 && mine.gameObject.activeSelf; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsFalse(mine.gameObject.activeSelf, "it goes off at the fuse");
        }

        [UnityTest]
        public IEnumerator Blast_StallsEnemiesOnly_AndDealsNoDamage()
        {
            var (carrier, mines) = Arm();
            var forward = mines.FireDirection;
            var spec = mines.projectilePrefab;
            var drop = Drop(carrier, mines, forward);
            var beside = Beside(carrier, spec);
            Assert.That(Vector3.Distance(drop, carrier.transform.position), Is.LessThan(mines.BlastRadius));
            Assert.That(beside.magnitude, Is.LessThan(mines.BlastRadius));
            var enemy = Ship(1, drop + beside);
            var ally = Ship(0, drop - beside);
            Physics.SyncTransforms();
            var enemyHealth = enemy.Damage.Health.CurrentValue;
            var enemyShield = enemy.Damage.Shield.CurrentValue;
            var allyHealth = ally.Damage.Health.CurrentValue;
            IonBlast blast = null;
            var mine = Fire(mines);
            OnSpawned(mine, (spawned, _) => blast = spawned as IonBlast);
            yield return Until(() => blast && !blast.gameObject.activeSelf, 600);
            Assert.That(enemy.Status.Has(StatusEffect.Stalled), Is.True);
            Assert.That(carrier.Status.Has(StatusEffect.Stalled), Is.False);
            Assert.That(ally.Status.Has(StatusEffect.Stalled), Is.False);
            Assert.That(enemy.Damage.Health.CurrentValue, Is.EqualTo(enemyHealth));
            Assert.That(enemy.Damage.Shield.CurrentValue, Is.EqualTo(enemyShield));
            Assert.That(ally.Damage.Health.CurrentValue, Is.EqualTo(allyHealth));
        }

        [UnityTest]
        public IEnumerator StalledShield_DoesNotRegenerate_UntilTheStallEnds()
        {
            var (carrier, mines) = Arm();
            var enemy = Ship(1, Drop(carrier, mines, mines.FireDirection) + Beside(carrier, mines.projectilePrefab));
            Physics.SyncTransforms();
            var shield = enemy.Damage.Shield;
            Assert.That(shield.MaxValue, Is.GreaterThan(0f));
            Assert.That(enemy.Damage.shieldRegenRate, Is.GreaterThan(0f));
            shield.ApplyDamage(shield.MaxValue * 0.8f);
            var damaged = shield.CurrentValue;
            var cap = Mathf.CeilToInt((enemy.Damage.shieldRegenDelay + 1f) / Time.fixedDeltaTime) + 10;
            for (var i = 0; i < cap && shield.CurrentValue <= damaged + 0.01f; i++)
                yield return new WaitForFixedUpdate();
            Assert.That(shield.CurrentValue, Is.GreaterThan(damaged));
            Fire(mines);
            for (var i = 0; i < cap && !enemy.Status.Has(StatusEffect.Stalled); i++)
                yield return new WaitForFixedUpdate();
            Assert.IsTrue(enemy.Status.Has(StatusEffect.Stalled));
            var held = shield.CurrentValue;
            var stallSteps = Mathf.Max(1, Mathf.FloorToInt(enemy.Status.Remaining(StatusEffect.Stalled) / Time.fixedDeltaTime) - 2);
            for (var i = 0; i < stallSteps; i++)
            {
                yield return new WaitForFixedUpdate();
                Assert.That(shield.IsRegenerating, Is.False);
                Assert.That(shield.CurrentValue, Is.EqualTo(held).Within(0.001f));
            }
            for (var i = 0; i < cap && enemy.Status.Has(StatusEffect.Stalled); i++)
                yield return new WaitForFixedUpdate();
            Assert.IsFalse(enemy.Status.Has(StatusEffect.Stalled));
            var paused = shield.CurrentValue;
            for (var i = 0; i < 20; i++)
                yield return new WaitForFixedUpdate();
            Assert.That(shield.CurrentValue, Is.GreaterThan(paused));
        }

        [UnityTest]
        public IEnumerator Stall_SilencesBothSlots_DropsARailgunCharge_AndTheGunsReturnAfter()
        {
            var (carrier, mines) = Arm();
            var enemy = Ship(1, GamePlane.Right * 200f);
            enemy.Reequip(TestAssets.Load<WeaponComponent>(RailgunPath), TestAssets.Load<WeaponComponent>(MissilesPath));
            var railgun = (Railguns)enemy.Weapons.Primary;
            var weapons = enemy.Weapons.Arm(Projectiles);
            var fired = new List<WeaponSlot>();
            enemy.Weapons.Fired += fired.Add;
            var hold = new WeaponCommand { held = true, pressed = true };

            var mine = Fire(mines);
            yield return UntilSettled(mine);
            for (var i = 0; i < 5; i++)
            {
                weapons.Fire(WeaponSlot.Primary, hold);
                yield return new WaitForFixedUpdate();
            }
            Park(enemy, mine.transform.position + Beside(carrier, mines.projectilePrefab));
            var charged = 0f;
            for (var i = 0; i < 30 && !enemy.Status.Has(StatusEffect.Stalled); i++)
            {
                weapons.Fire(WeaponSlot.Primary, hold);
                charged = railgun.Charge.ChargePct;
                yield return new WaitForFixedUpdate();
            }
            Assert.IsTrue(enemy.Status.Has(StatusEffect.Stalled), "the blast stalls it");
            Assert.That(charged, Is.GreaterThan(0f).And.LessThan(1f), "test premise: the stall lands mid-charge");
            Assert.IsEmpty(fired, "test premise: nothing fired before the stall");

            var stallSteps = Mathf.FloorToInt(enemy.Status.Remaining(StatusEffect.Stalled) / Time.fixedDeltaTime) - 2;
            for (var i = 0; i < stallSteps; i++)
            {
                weapons.Fire(WeaponSlot.Primary, hold);
                weapons.Fire(WeaponSlot.Secondary, hold);
                Assert.That(railgun.Charge.ChargePct, Is.Zero, "the charge drops and does not build");
                Assert.IsFalse(enemy.Weapons.EnginesCut, "a dropped charge no longer cuts the engines");
                yield return new WaitForFixedUpdate();
            }
            Assert.IsTrue(enemy.Status.Has(StatusEffect.Stalled), "test premise: still stalled");
            Assert.IsEmpty(fired, "neither slot fires while stalled");

            yield return Until(() => !enemy.Status.Has(StatusEffect.Stalled), 10);
            Assert.IsFalse(enemy.Status.Has(StatusEffect.Stalled), "the stall wears off");
            weapons.Fire(WeaponSlot.Secondary, hold);
            var chargeSteps = Mathf.CeilToInt(railgun.Charge.FullChargeTime / Time.fixedDeltaTime) + 5;
            for (var i = 0; i < chargeSteps && !fired.Contains(WeaponSlot.Primary); i++)
            {
                weapons.Fire(WeaponSlot.Primary, hold);
                yield return new WaitForFixedUpdate();
            }
            Assert.That(fired, Is.EqualTo(new[] { WeaponSlot.Secondary, WeaponSlot.Primary }),
                "the ordnance fires and the railgun charges from empty to a shot");
        }

        [UnityTest]
        public IEnumerator RepeatStall_WithinTheWindow_IsShorter(
            [Values(false, true)] bool elite, [Values(false, true)] bool staticField)
        {
            var (carrier, mines) = Arm();
            if (staticField) Hold(mines, FieldModPath);
            var spec = mines.projectilePrefab;
            var blast = spec.BlastPrefab;
            var cooldown = mines.GetComponent<Cooldown>().SecondsBetweenShots;
            Assert.That(Mathf.Max(blast.StallSeconds, cooldown) + spec.ArmingTime, Is.LessThan(blast.RepeatWindow));
            var enemy = Ship(1, Drop(carrier, mines, mines.FireDirection) + Beside(carrier, spec), elite: elite);
            var expected = blast.StallSeconds * (elite ? 0.5f : 1f);
            Physics.SyncTransforms();
            Fire(mines);
            yield return Until(() => enemy.Status.Has(StatusEffect.Stalled), 300);
            Assert.That(enemy.Status.Remaining(StatusEffect.Stalled), Is.EqualTo(expected).Within(0.15f));
            yield return Until(() => !enemy.Status.Has(StatusEffect.Stalled), 400);
            yield return Until(() => mines.CanFire(), 400);
            Fire(mines);
            yield return Until(() => enemy.Status.Has(StatusEffect.Stalled), 300);
            Assert.That(enemy.Status.Remaining(StatusEffect.Stalled),
                Is.EqualTo(expected * blast.RepeatScale).Within(0.15f));
        }

        [UnityTest]
        public IEnumerator Virus_PassesTheStallToAnAllyOutsideTheBlast_AndSkipsTheCarriersTeam()
        {
            var (carrier, mines) = Arm();
            Hold(mines, VirusModPath);
            var spec = mines.projectilePrefab;
            var blast = spec.BlastPrefab;
            var virus = spec.VirusPrefab;
            var axis = GamePlane.Right;
            var source = Ship(1, axis * 200f);
            var hull = HullAlong(source, axis);
            var inside = blast.MaxRadius - hull - Pad;
            var outside = BlastReach(blast) + hull + Pad;
            Assert.That(inside - hull, Is.GreaterThan(spec.ProximityRadius),
                "test premise: the stalled ship is outside proximity");
            Assert.That(outside - inside - hull, Is.LessThan(virus.SpreadRadius),
                "test premise: spread reaches an ally parked outside the blast");

            var ally = Ship(1, axis * 220f);
            var friend = Ship(0, axis * 240f);
            var mine = Fire(mines);
            yield return UntilSettled(mine);
            var origin = mine.transform.position;
            var sourceAt = origin + axis * inside;
            var allyAt = origin + axis * outside;
            var friendAt = allyAt + Vector3.Cross(axis, GamePlane.Normal).normalized * (hull + Pad);
            Park(source, sourceAt);
            Park(ally, allyAt);
            Park(friend, friendAt);
            Assert.That(Vector3.Distance(allyAt, origin) - hull, Is.GreaterThan(BlastReach(blast)));
            Assert.That(Vector3.Distance(friendAt, origin) - hull, Is.GreaterThan(BlastReach(blast)));
            Assert.That(Vector3.Distance(allyAt, sourceAt) - hull, Is.LessThan(virus.SpreadRadius));
            Assert.That(Vector3.Distance(friendAt, sourceAt) - hull, Is.LessThan(virus.SpreadRadius));

            yield return Until(() => source.Status.Has(StatusEffect.Stalled), 600);
            Assert.IsTrue(source.Status.Has(StatusEffect.Stalled), "the blast stalls the enemy");
            yield return Until(() => ally.Status.Has(StatusEffect.Stalled), 20);
            Assert.IsTrue(ally.Status.Has(StatusEffect.Stalled), "the stall passes to its ally");
            Assert.IsFalse(friend.Status.Has(StatusEffect.Stalled), "a ship of the carrier's team in that spot is never stalled");
            Assert.IsFalse(carrier.Status.Has(StatusEffect.Stalled));
        }

        [UnityTest]
        public IEnumerator Virus_StopsAtMaxShips_AndStallsNoneTwice()
        {
            var (_, mines) = Arm();
            Hold(mines, VirusModPath);
            var spec = mines.projectilePrefab;
            var blast = spec.BlastPrefab;
            var virus = spec.VirusPrefab;
            var axis = GamePlane.Right;
            var sample = Ship(1, axis * 200f);
            var hull = HullAlong(sample, axis);
            var inside = blast.MaxRadius - hull - Pad;
            var hop = virus.SpreadRadius - hull - Pad;
            Assert.That(hop, Is.GreaterThan(0f), "test premise: spread clears a hull");
            Assert.That(inside - hull, Is.GreaterThan(spec.ProximityRadius),
                "test premise: the first ship is outside proximity");
            Assert.That(inside + hop - hull, Is.GreaterThan(BlastReach(blast)),
                "test premise: the next ally is outside the blast");

            var line = new Ship[virus.MaxShips + 1];
            line[0] = sample;
            for (var i = 1; i < line.Length; i++)
                line[i] = Ship(1, axis * (220f + i * 20f));
            var mine = Fire(mines);
            yield return UntilSettled(mine);
            var origin = mine.transform.position;
            for (var i = 0; i < line.Length; i++)
                Park(line[i], origin + axis * (inside + i * hop));
            for (var i = 1; i < line.Length; i++)
                Assert.That(Vector3.Distance(line[i].transform.position, line[i - 1].transform.position) - hull,
                    Is.LessThan(virus.SpreadRadius), "test premise: each ally is inside the spread of the one before it");

            for (var i = 0; i < virus.MaxShips; i++)
            {
                yield return Until(() => line[i].Status.Has(StatusEffect.Stalled), i == 0 ? 600 : 20);
                Assert.That(line[i].Status.Remaining(StatusEffect.Stalled),
                    Is.EqualTo(blast.StallSeconds).Within(0.15f), $"ship {i} caught once");
            }
            for (var i = 0; i < 8; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsFalse(line[virus.MaxShips].Status.Has(StatusEffect.Stalled), "the cap stops the pass");
        }

        [UnityTest]
        public IEnumerator StaticField_StallsAnEnemyEnteringAfterTheBlast_AndIgnoresTheCarriersTeam(
            [Values(false, true)] bool elite)
        {
            var (_, mines) = Arm();
            Hold(mines, FieldModPath);
            var spec = mines.projectilePrefab;
            var blast = spec.BlastPrefab;
            var field = spec.FieldPrefab;
            Assert.That(blast.MaxRadius / blast.ExpandSpeed + 0.5f, Is.LessThan(field.Seconds),
                "test premise: the field outlasts the blast");

            var axis = GamePlane.Right;
            var friend = Ship(0, axis * 200f);
            var arriving = Ship(1, axis * 220f, elite: elite);
            var late = Ship(1, axis * 240f);
            var hull = HullAlong(friend, axis);
            var friendDist = hull + 1.5f;
            Assert.That(friendDist + hull, Is.LessThan(field.Radius),
                "test premise: the carrier-team ship sits inside the field");
            IonBlast wave = null;
            IonStaticField zone = null;
            var mine = Fire(mines);
            OnSpawned(mine, (spawned, _) =>
            {
                var asBlast = spawned as IonBlast;
                if (asBlast) wave = asBlast;
                var asField = spawned as IonStaticField;
                if (asField) zone = asField;
            });
            yield return UntilSettled(mine);
            var origin = mine.transform.position;
            Park(friend, origin + axis * friendDist);

            yield return Until(() => wave && !wave.gameObject.activeSelf, 600);
            Assert.That(zone && zone.gameObject.activeSelf, Is.True, "the field is still up after the blast");
            Assert.IsFalse(arriving.Status.Has(StatusEffect.Stalled));
            Assert.IsFalse(friend.Status.Has(StatusEffect.Stalled), "a carrier-team ship inside is never stalled");

            Park(arriving, origin);
            yield return Until(() => arriving.Status.Has(StatusEffect.Stalled), 15);
            Assert.IsTrue(arriving.Status.Has(StatusEffect.Stalled), "flying into the field stalls it");
            var expected = blast.StallSeconds * (elite ? 0.5f : 1f);
            Assert.That(arriving.Status.Remaining(StatusEffect.Stalled), Is.EqualTo(expected).Within(0.15f));
            if (elite)
            {
                var steps = Mathf.CeilToInt(expected / Time.fixedDeltaTime) + 3;
                for (var i = 0; i < steps; i++)
                    yield return new WaitForFixedUpdate();
                Assert.IsTrue(zone.gameObject.activeSelf, "the field outlasts the elite stall");
                Assert.IsFalse(arriving.Status.Has(StatusEffect.Stalled), "the same mine cannot stall it again");
            }
            Assert.IsFalse(friend.Status.Has(StatusEffect.Stalled), "a carrier-team ship inside is never stalled");

            var budget = Mathf.CeilToInt(field.Seconds / Time.fixedDeltaTime) + 10;
            yield return Until(() => zone && !zone.gameObject.activeSelf, budget);
            Assert.IsFalse(zone.gameObject.activeSelf, "the field ends");
            Park(late, origin);
            for (var i = 0; i < 8; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsFalse(late.Status.Has(StatusEffect.Stalled), "an enemy who enters after the field is not stalled");
        }

        [UnityTest]
        public IEnumerator StaticFieldAndVirus_AFieldStallPassesToAnAllyNearby([Values(false, true)] bool elite)
        {
            var (_, mines) = Arm();
            Hold(mines, VirusModPath, FieldModPath);
            var spec = mines.projectilePrefab;
            var blast = spec.BlastPrefab;
            var field = spec.FieldPrefab;
            var virus = spec.VirusPrefab;
            Assert.That(blast.MaxRadius / blast.ExpandSpeed + 0.5f, Is.LessThan(field.Seconds),
                "test premise: the field outlasts the blast");

            var axis = GamePlane.Right;
            var source = Ship(1, axis * 200f);
            var ally = Ship(1, axis * 220f, elite: elite);
            var allyHull = HullAlong(ally, axis);
            var hull = HullAlong(source, axis);
            var sourceDist = field.Radius - hull - Pad;
            var allyDist = field.Radius + allyHull + Pad;
            Assert.That(sourceDist, Is.GreaterThan(0f));
            Assert.That(sourceDist + hull, Is.LessThan(field.Radius));
            Assert.That(allyDist - allyHull, Is.GreaterThan(field.Radius), "the ally stays outside the field");
            Assert.That(allyDist - sourceDist - allyHull, Is.LessThan(virus.SpreadRadius),
                "test premise: the ally outside the field is inside the spread");

            IonBlast wave = null;
            IonStaticField zone = null;
            var mine = Fire(mines);
            OnSpawned(mine, (spawned, _) =>
            {
                var asBlast = spawned as IonBlast;
                if (asBlast) wave = asBlast;
                var asField = spawned as IonStaticField;
                if (asField) zone = asField;
            });
            yield return UntilSettled(mine);
            var origin = mine.transform.position;

            yield return Until(() => wave && !wave.gameObject.activeSelf, 600);
            Assert.That(zone && zone.gameObject.activeSelf, Is.True);
            Assert.IsFalse(source.Status.Has(StatusEffect.Stalled));
            Assert.IsFalse(ally.Status.Has(StatusEffect.Stalled));

            Park(source, origin + axis * sourceDist);
            Park(ally, origin + axis * allyDist);
            yield return Until(() => source.Status.Has(StatusEffect.Stalled), 15);
            Assert.IsTrue(source.Status.Has(StatusEffect.Stalled), "the field stalls the enemy");
            yield return Until(() => ally.Status.Has(StatusEffect.Stalled), 15);
            Assert.IsTrue(ally.Status.Has(StatusEffect.Stalled), "that stall passes to its ally");
            Assert.That(ally.Status.Remaining(StatusEffect.Stalled),
                Is.EqualTo(blast.StallSeconds * (elite ? 0.5f : 1f)).Within(0.15f));
        }

        [UnityTest]
        public IEnumerator WithoutEitherMod_TheMineLeavesNoFieldAndNoSpread()
        {
            var (_, mines) = Arm();
            var spec = mines.projectilePrefab;
            var blast = spec.BlastPrefab;
            var virus = spec.VirusPrefab;
            var axis = GamePlane.Right;
            var source = Ship(1, axis * 200f);
            var ally = Ship(1, axis * 220f);
            var late = Ship(1, axis * 240f);
            var hull = HullAlong(source, axis);
            var inside = blast.MaxRadius - hull - Pad;
            var outside = BlastReach(blast) + hull + 1f;
            Assert.That(inside - hull, Is.GreaterThan(spec.ProximityRadius));
            Assert.That(outside - inside - hull, Is.LessThan(virus.SpreadRadius),
                "test premise: an ally sits where the virus would pass the stall");

            var spawned = new List<MonoBehaviour>();
            IonBlast wave = null;
            var mine = Fire(mines);
            OnSpawned(mine, (child, _) =>
            {
                spawned.Add(child);
                var asBlast = child as IonBlast;
                if (asBlast) wave = asBlast;
            });
            yield return UntilSettled(mine);
            var origin = mine.transform.position;
            Park(source, origin + axis * inside);
            Park(ally, origin + axis * outside);

            yield return Until(() => source.Status.Has(StatusEffect.Stalled), 600);
            for (var i = 0; i < 8; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsFalse(ally.Status.Has(StatusEffect.Stalled), "without Virus the stall does not spread");
            Assert.That(spawned, Has.Count.EqualTo(1));
            Assert.IsNotNull(spawned[0] as IonBlast, "the mine spawns only its blast");

            yield return Until(() => wave && !wave.gameObject.activeSelf, 200);
            Park(late, origin);
            for (var i = 0; i < 8; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsFalse(late.Status.Has(StatusEffect.Stalled),
                "without Static field an enemy who arrives after the blast is not stalled");
        }

        [UnityTest]
        public IEnumerator Blast_KillsAnEnemyMissile_ItCoastsPastAShip_AndFizzles()
        {
            var (_, mines) = Arm();
            var blastSpec = mines.projectilePrefab.BlastPrefab;
            var away = -mines.FireDirection;
            var shooter = Ship(1, GamePlane.Right * 200f);
            var target = Ship(0, GamePlane.Right * 220f);
            var victim = Ship(0, GamePlane.Right * 240f);
            var launcher = MountWeapon<Missiles>(MissilesPath, shooter);
            var hull = HullAlong(victim, away);
            var detonated = false;
            Missile missile = null;
            var speed = 0f;
            var gap = 0f;
            Vector3 atDeath = Vector3.zero;

            var mine = Fire(mines);
            OnSpawned(mine, (spawned, _) =>
            {
                var blast = spawned as IonBlast;
                if (!blast) return;
                var origin = blast.transform.position;
                ParkBeside(shooter, origin, away);
                missile = launcher.Fire(origin + away * launcher.projectilePrefab.MaxDistance, Projectiles) as Missile;
                Assert.IsNotNull(missile);
                speed = missile.rb.linearVelocity.magnitude;
                gap = speed * blastSpec.FizzleSeconds * 0.4f;
                Place(missile, origin, away * speed);
                var off = Quaternion.AngleAxis(missile.seekerConeAngle * 0.25f, GamePlane.Normal) * away;
                Park(target, origin + off * missile.MaxDistance);
                Park(victim, origin + away * (hull + missile.hitboxRadius + gap));
                missile.SetTarget(target, blastSpec.FizzleSeconds);
                missile.OnDetonated += _ => detonated = true;
                missile.Killed += () => atDeath = missile.rb.linearVelocity;
            });

            yield return Until(() => missile && missile.Dead, FuseBudget(mine) + 8);
            Assert.IsNotNull(missile, "the mine went off");
            Assert.IsTrue(missile.Dead, "the blast kills it");
            Assert.That(speed, Is.GreaterThan(0f), "test premise: the missile leaves with speed");
            Assert.That(speed, Is.LessThan(blastSpec.ExpandSpeed), "test premise: the front outruns it");
            Assert.That(gap, Is.GreaterThan(speed * Time.fixedDeltaTime * 2f),
                "test premise: it cannot reach the ship before the blast");
            Assert.That(speed * blastSpec.FizzleSeconds, Is.GreaterThan(gap),
                "test premise: the coast reaches the ship before fizzle");
            Assert.That(atDeath.magnitude, Is.GreaterThan(0f));
            Assert.That(atDeath.magnitude, Is.EqualTo(speed).Within(speed));
            Assert.That(Vector3.Dot(atDeath.normalized, away), Is.GreaterThan(0.99f));

            var health = victim.Damage.Health.CurrentValue;
            var shield = victim.Damage.Shield.CurrentValue;
            var nearest = float.MaxValue;
            var coast = Mathf.CeilToInt(blastSpec.FizzleSeconds / Time.fixedDeltaTime) + 2;
            for (var i = 0; i < coast && missile.gameObject.activeSelf; i++)
            {
                var drifted = missile.rb.linearVelocity;
                Assert.That(drifted.magnitude, Is.EqualTo(atDeath.magnitude).Within(0.05f), "it keeps its speed");
                Assert.That(Vector3.Dot(drifted.normalized, atDeath.normalized), Is.GreaterThan(0.99f),
                    "it stops steering");
                nearest = Mathf.Min(nearest, Vector3.Distance(missile.transform.position, victim.transform.position));
                yield return new WaitForFixedUpdate();
            }

            Assert.That(nearest, Is.LessThan(hull + missile.hitboxRadius), "the coast carries it into the ship");
            Assert.That(victim.Damage.Health.CurrentValue, Is.EqualTo(health));
            Assert.That(victim.Damage.Shield.CurrentValue, Is.EqualTo(shield));
            Assert.IsFalse(detonated, "it does not explode");
            Assert.IsFalse(missile.gameObject.activeSelf, "it fizzles out");
        }

        [UnityTest]
        public IEnumerator Blast_KillsAnEnemyCharge_ItNeverDetonates_ThenFizzles()
        {
            var (_, mines) = Arm();
            var blastSpec = mines.projectilePrefab.BlastPrefab;
            var away = -mines.FireDirection;
            var shooter = Ship(1, GamePlane.Right * 200f);
            var launcher = MountWeapon<Grenades>(GrenadesPath, shooter);
            Assert.That(launcher.projectilePrefab.armingTime, Is.GreaterThan(Time.fixedDeltaTime * 3f),
                "test premise: the blast lands before the charge can arm");
            var waves = 0;
            var detonated = false;
            Grenade charge = null;

            var mine = Fire(mines);
            OnSpawned(mine, (spawned, _) =>
            {
                var blast = spawned as IonBlast;
                if (!blast) return;
                var origin = blast.transform.position;
                ParkBeside(shooter, origin, away);
                charge = launcher.Fire(origin + away * launcher.projectilePrefab.MaxDistance, Projectiles) as Grenade;
                Assert.IsNotNull(charge);
                Assert.That(Vector3.Distance(charge.transform.position, origin), Is.LessThan(charge.MaxDistance),
                    "test premise: moving it into the blast stays inside its travel cap");
                OnSpawned(charge, (_, _) => waves++);
                charge.OnDetonated += _ => detonated = true;
                Place(charge, origin, Vector3.zero);
            });

            yield return Until(() => charge && charge.Dead, FuseBudget(mine) + 8);
            Assert.IsNotNull(charge, "the mine went off");
            Assert.IsTrue(charge.Dead, "the blast kills it");
            Assert.AreEqual(0, waves, "it spawns no wave");
            Assert.IsFalse(detonated);
            yield return Until(() => !charge.gameObject.activeSelf, FizzleBudget(blastSpec.FizzleSeconds));
            Assert.IsFalse(charge.gameObject.activeSelf, "it fizzles out");
            Assert.AreEqual(0, waves, "it spawns no wave");
            Assert.IsFalse(detonated, "it never detonates");
        }

        [UnityTest]
        public IEnumerator Blast_KillsAnEnemyMine_ItNeverGoesOff_ThenFizzles()
        {
            var (_, mines) = Arm();
            var spec = mines.projectilePrefab;
            var blastSpec = spec.BlastPrefab;
            var away = -mines.FireDirection;
            var shooter = Ship(1, GamePlane.Right * 200f);
            var enemyMines = Mount(shooter);
            Assert.That(spec.ArmingTime, Is.GreaterThan(Time.fixedDeltaTime * 3f),
                "test premise: the blast lands before the mine can arm");
            var spawned = 0;
            var detonated = false;
            IonMine enemyMine = null;

            var mine = Fire(mines);
            OnSpawned(mine, (child, _) =>
            {
                var blast = child as IonBlast;
                if (!blast) return;
                var origin = blast.transform.position;
                ParkBeside(shooter, origin, away);
                enemyMine = Fire(enemyMines);
                var travelled = Vector3.Distance(enemyMine.transform.position, origin);
                Assert.That(travelled, Is.LessThan(enemyMine.MaxDistance),
                    "test premise: moving it into the blast stays inside its travel cap");
                OnSpawned(enemyMine, (_, _) => spawned++);
                enemyMine.OnDetonated += _ => detonated = true;
                Place(enemyMine, origin, Vector3.zero);
            });

            yield return Until(() => enemyMine && enemyMine.Dead, FuseBudget(mine) + 8);
            Assert.IsNotNull(enemyMine, "the mine went off");
            Assert.IsTrue(enemyMine.Dead, "the blast kills it");
            Assert.AreEqual(0, spawned, "it spawns no blast");
            Assert.IsFalse(detonated);
            yield return Until(() => !enemyMine.gameObject.activeSelf, FizzleBudget(blastSpec.FizzleSeconds));
            Assert.IsFalse(enemyMine.gameObject.activeSelf, "it fizzles out");
            Assert.AreEqual(0, spawned);
            Assert.IsFalse(detonated, "it never goes off");
        }

        [UnityTest]
        public IEnumerator Blast_LeavesTheCarriersOwnMissileSteering()
        {
            var (carrier, mines) = Arm();
            var blastSpec = mines.projectilePrefab.BlastPrefab;
            var away = -mines.FireDirection;
            var target = Ship(1, GamePlane.Right * 200f);
            var launcher = MountWeapon<Missiles>(MissilesPath, carrier);
            Missile missile = null;
            IonBlast blast = null;
            var speed = 0f;

            var mine = Fire(mines);
            OnSpawned(mine, (spawned, _) =>
            {
                blast = spawned as IonBlast;
                if (!blast) return;
                var origin = blast.transform.position;
                missile = launcher.Fire(origin + away * launcher.projectilePrefab.MaxDistance, Projectiles) as Missile;
                Assert.IsNotNull(missile);
                speed = missile.rb.linearVelocity.magnitude;
                Place(missile, origin, away * speed);
                var off = Quaternion.AngleAxis(missile.seekerConeAngle * 0.25f, GamePlane.Normal) * away;
                Park(target, origin + off * missile.MaxDistance);
                missile.SetTarget(target, blastSpec.FizzleSeconds);
            });

            yield return Until(() => blast && blast.Radius > 0f, FuseBudget(mine) + 8);
            Assert.IsNotNull(blast, "the mine went off");
            Assert.IsNotNull(missile, "the carrier launched");
            Assert.That(speed, Is.GreaterThan(0f));
            Assert.That(speed, Is.LessThan(blastSpec.ExpandSpeed), "test premise: the missile stays inside the front");
            yield return Until(() => blast.Radius > Vector3.Distance(missile.transform.position, blast.transform.position), 8);
            Assert.That(Vector3.Distance(missile.transform.position, blast.transform.position), Is.LessThan(blast.Radius),
                "test premise: the missile is inside the blast");
            Assert.IsFalse(missile.Dead, "a missile from the carrier's team is untouched");
            Assert.IsTrue(missile.IsTracking);

            // Pure pursuit has already lined it up; move the target so steering has to show.
            var side = Quaternion.AngleAxis(-missile.seekerConeAngle * 0.25f, GamePlane.Normal) * missile.rb.linearVelocity.normalized;
            Park(target, missile.transform.position + side * missile.MaxDistance * 0.5f);
            var before = Vector3.Dot(missile.rb.linearVelocity.normalized, Toward(missile, target));
            var turned = false;
            var steps = Mathf.CeilToInt(blastSpec.FizzleSeconds / Time.fixedDeltaTime);
            for (var i = 0; i < steps && missile.gameObject.activeSelf && !turned; i++)
            {
                yield return new WaitForFixedUpdate();
                var now = Vector3.Dot(missile.rb.linearVelocity.normalized, Toward(missile, target));
                turned = now > before + 0.02f;
            }

            Assert.IsTrue(missile.gameObject.activeSelf);
            Assert.IsFalse(missile.Dead);
            Assert.IsTrue(turned, "it keeps steering toward its target");
        }

        [UnityTest]
        public IEnumerator StaticField_KillsAnEnemyMissileThatFliesInAfterTheBlast()
        {
            var (_, mines) = Arm();
            Hold(mines, FieldModPath);
            var spec = mines.projectilePrefab;
            var blastSpec = spec.BlastPrefab;
            var field = spec.FieldPrefab;
            var shooter = Ship(1, GamePlane.Right * 200f);
            var launcher = MountWeapon<Missiles>(MissilesPath, shooter);
            IonBlast wave = null;
            IonStaticField zone = null;
            var mine = Fire(mines);
            OnSpawned(mine, (spawned, _) =>
            {
                var asBlast = spawned as IonBlast;
                if (asBlast) wave = asBlast;
                var asField = spawned as IonStaticField;
                if (asField) zone = asField;
            });

            yield return Until(() => wave && !wave.gameObject.activeSelf, FuseBudget(mine) + BlastBudget(blastSpec));
            Assert.That(zone && zone.gameObject.activeSelf, Is.True, "the field is still up after the blast");

            var missile = launcher.Fire(zone.transform.position, Projectiles) as Missile;
            Assert.IsNotNull(missile);
            var speed = missile.rb.linearVelocity.magnitude;
            var closing = missile.hitboxRadius + Pad;
            Assert.That(speed, Is.GreaterThan(0f));
            Assert.That(blastSpec.MaxRadius / blastSpec.ExpandSpeed + closing / speed, Is.LessThan(field.Seconds),
                "test premise: the missile enters before the field ends");

            var axis = GamePlane.Right;
            var origin = zone.transform.position;
            Place(missile, origin + axis * (field.Radius + closing), -axis * speed);
            var detonated = false;
            missile.OnDetonated += _ => detonated = true;
            Assert.IsFalse(missile.Dead, "it is alive until it enters");

            var steps = Mathf.CeilToInt(closing / (speed * Time.fixedDeltaTime)) + 5;
            yield return Until(() => missile.Dead, steps);
            Assert.IsTrue(missile.Dead, "the field kills it");
            Assert.IsFalse(detonated);
            Assert.That(zone.gameObject.activeSelf, Is.True, "the field is still up");
        }

        private (Ship carrier, IonMines mines) Arm(bool moving = false)
        {
            var carrier = Ship(0, Vector3.zero, moving);
            return (carrier, Mount(carrier));
        }

        private Ship Ship(int team, Vector3 at, bool moving = false, bool elite = false)
        {
            var prefab = elite ? TestAssets.Load<Ship>("Assets/Prefabs/Ships/ValisElite.prefab") : TestAssets.LoadCrimsonPrefab();
            var ship = ShipTestFactory.CreateShip(prefab, null, Projectiles, team, at, GamePlane.Rotation);
            ships.Add(ship);
            ship.Rigidbody.interpolation = RigidbodyInterpolation.None;
            ship.Movement.enabled = false;
            if (moving) return ship;
            ship.Rigidbody.linearVelocity = Vector3.zero;
            ship.Rigidbody.constraints |= RigidbodyConstraints.FreezePosition;
            return ship;
        }

        private static IonMines Mount(Ship carrier)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<IonMines>(PrefabPath);
            Assert.IsNotNull(prefab, PrefabPath);
            var mines = Object.Instantiate(prefab, carrier.transform);
            mines.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            Assert.IsNotNull(mines.projectilePrefab);
            Assert.IsNotNull(mines.projectilePrefab.BlastPrefab);
            Assert.IsNotNull(mines.projectilePrefab.VirusPrefab);
            Assert.IsNotNull(mines.projectilePrefab.FieldPrefab);
            Assert.IsNotNull(mines.Rounds);
            return mines;
        }

        private static void Hold(IonMines mines, params string[] paths)
        {
            var mods = new WeaponBehaviourMod[paths.Length];
            for (var i = 0; i < paths.Length; i++)
            {
                mods[i] = TestAssets.Load<WeaponBehaviourMod>(paths[i]);
                Assert.IsNotNull(mods[i], paths[i]);
            }
            mines.Behaviours.Set(mods);
        }

        private static void Park(Ship ship, Vector3 at)
        {
            var onPlane = GamePlane.WorldPointOnPlane(at);
            ship.transform.position = onPlane;
            ship.Rigidbody.position = onPlane;
            ship.Rigidbody.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }

        private static float HullAlong(Ship ship, Vector3 axis)
        {
            var reach = 0f;
            foreach (var collider in ship.Colliders)
            {
                if (!collider || collider.gameObject.layer != LayerIds.Ship) continue;
                var bounds = collider.bounds;
                var along = Vector3.Dot(bounds.center - ship.transform.position, axis);
                var extent = bounds.extents.x * Mathf.Abs(axis.x)
                    + bounds.extents.y * Mathf.Abs(axis.y)
                    + bounds.extents.z * Mathf.Abs(axis.z);
                reach = Mathf.Max(reach, along + extent, extent - along);
            }
            Assert.That(reach, Is.GreaterThan(0f), "test premise: the ship has a hull on the ship layer");
            return reach;
        }

        private static float BlastReach(IonBlast blast)
        {
            var step = blast.ExpandSpeed * Time.fixedDeltaTime;
            var sweeps = Mathf.Max(1, Mathf.CeilToInt(blast.MaxRadius / step - 0.0001f));
            return sweeps * step;
        }

        private IonMine Fire(IonMines mines)
        {
            var mine = (IonMine)mines.Fire(Vector3.zero, Projectiles);
            Assert.IsNotNull(mine);
            return mine;
        }

        private static TargetingContext Target(float distance) =>
            new() { distanceToTarget = distance, hasLineOfSight = true };

        private static Vector3 Drop(Ship carrier, IonMines mines, Vector3 forward) =>
            GamePlane.WorldPointOnPlane(carrier.transform.position - forward * (carrier.ShipRadius + mines.projectilePrefab.DropGap));

        private static Vector3 Beside(Ship carrier, IonMine spec)
        {
            var gap = carrier.ShipRadius + 1f;
            var distance = gap < spec.ProximityRadius ? gap : spec.ProximityRadius * 0.5f;
            return GamePlane.Right * distance;
        }

        private static int StepsBefore(float seconds) =>
            Mathf.FloorToInt(seconds / Time.fixedDeltaTime - 0.001f);

        private static int FuseBudget(IonMine mine) =>
            Mathf.CeilToInt(mine.FuseTime / Time.fixedDeltaTime) + 5;

        private static int BlastBudget(IonBlast blast) =>
            Mathf.CeilToInt(blast.MaxRadius / (blast.ExpandSpeed * Time.fixedDeltaTime)) + 5;

        private static int FizzleBudget(float fizzleSeconds) =>
            Mathf.CeilToInt(fizzleSeconds / Time.fixedDeltaTime) + 2;

        private static T MountWeapon<T>(string path, Ship shooter) where T : WeaponComponent
        {
            var prefab = TestAssets.Load<T>(path);
            Assert.IsNotNull(prefab, path);
            var weapon = Object.Instantiate(prefab, shooter.transform);
            weapon.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            return weapon;
        }

        private static void ParkBeside(Ship shooter, Vector3 origin, Vector3 away)
        {
            var side = Vector3.Cross(away, GamePlane.Normal).normalized;
            Park(shooter, origin + side * (shooter.ShipRadius + Pad));
        }

        private static void Place(ProjectileBase ordnance, Vector3 at, Vector3 velocity)
        {
            var onPlane = GamePlane.WorldPointOnPlane(at);
            var facing = velocity.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(GamePlane.Normal, velocity)
                : ordnance.transform.rotation;
            ordnance.transform.SetPositionAndRotation(onPlane, facing);
            ordnance.rb.position = onPlane;
            ordnance.rb.rotation = facing;
            ordnance.rb.linearVelocity = velocity;
            Physics.SyncTransforms();
        }

        private static Vector3 Toward(Missile missile, Ship target) =>
            GamePlane.WorldDirOnPlane(target.transform.position - missile.transform.position).normalized;

        private static IEnumerator Until(Func<bool> done, int maxSteps)
        {
            for (var i = 0; i < maxSteps && !done(); i++)
                yield return new WaitForFixedUpdate();
        }

        private static IEnumerator UntilSettled(IonMine mine) =>
            Until(() => mine.Armed, Mathf.CeilToInt(mine.ArmingTime / Time.fixedDeltaTime) + 2);
    }
}
#endif
