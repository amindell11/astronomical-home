#if UNITY_EDITOR && ASTRO_FMOD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Combat.Targeting;
using Combat.Weapons.Conditions;
using Damage;
using Ships;
using Ships.Damage;
using Ships.Registry;
using Tests.PlayMode.Common;
using FMOD.Studio;
using Movement;
using NUnit.Framework;
using Ships.Command;
using Substrate.Services;
using Substrate.Services.Objectives;
using Substrate.Services.Units;
using Substrate.Sessions;
using UI.Audio;
using UI.PlayerState.Alerts;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Audio
{
    [Category("Audio")]
    public class HudAudioPlayModeTests : FmodEvidenceFixture
    {
        private const string OverlayPrefabPath = "Assets/Prefabs/UI/UIOverlay.prefab";
        private const string RigPrefabPath = "Assets/Prefabs/MiscObjects/PlayerRig.prefab";
        private const string LowHealthEvent = "event:/HUD/LowHealth";
        private const string ShieldDepletedEvent = "event:/HUD/ShieldDepleted";
        private const string LockingEvent = "event:/HUD/LockOn/Locking";
        private const string LockedEvent = "event:/HUD/LockOn/Locked";
        private const string OverheatEvent = "event:/HUD/Overheat";
        private const string BoostReadyEvent = "event:/HUD/BoostReady";
        private const string IncomingMissileEvent = "event:/HUD/IncomingMissile";

        private sealed class FakeDamage : IDamageEvents
        {
            public event Action<AppliedDamage> OnDamaged { add { } remove { } }
            public event Action<ShipId, DamageInfo> OnDeath { add { } remove { } }
            public Resource Health { get; } = new Resource(100f);
            public RegenResource Shield { get; } = new RegenResource(100f, 0f, 999f);
        }

        private sealed class FakeLock : ILockStateSource
        {
            public LockState State { get; private set; } = LockState.Idle;
            public event Action<LockState, LockState> OnStateChanged;

            public void Set(LockState next)
            {
                var previous = State;
                State = next;
                OnStateChanged?.Invoke(previous, next);
            }
        }

        private sealed class FakeHeat : IHeatReadout
        {
            public float HeatPct => 0f;
            public bool Overheated => false;
            public event Action<float, float> OnHeatChanged { add { } remove { } }
            public event Action OnOverheat;
            public event Action OnCooldownStart { add { } remove { } }
            public void Overheat() => OnOverheat?.Invoke();
        }

        private sealed class FakeMissile : ITrackingMissile
        {
            public Homing Homing => default;
            public Kinematics Kinematics => default;
        }

        private sealed class FakeStatus : IShipStatus
        {
            public readonly List<ITrackingMissile> Trackers = new();
            public ShipId Id => default;
            public Transform Transform => null;
            public Kinematics Kinematics => default;
            public Dynamics Dynamics => default;
            public float HealthPct { get; set; } = 1f;
            public float ShieldPct => 1f;
            public bool BoostAvailable { get; set; }
            public float BoostCooldownRemaining => 0f;
            public float BoostCooldownPct => 0f;
            public float MaxSpeed => 0f;
            public float MaxYawRate => 0f;
            public IReadOnlyList<ITrackingMissile> TrackingMissiles => Trackers;
        }

        private GameObject host;
        private UnitService units;
        private Game.PlayerRig rig;

        [TearDown]
        public override void TearDown()
        {
            if (rig) rig.Teardown();
            if (units) units.Clear();
            if (host) Object.DestroyImmediate(host);
            base.TearDown();
        }

        // The overlay prefab's authored values on a lone component, so each test binds one cue's fake.
        private T NewAuthored<T>() where T : MonoBehaviour
        {
            var authored = AssetDatabase.LoadAssetAtPath<GameObject>(OverlayPrefabPath).GetComponentInChildren<T>(true);
            Assert.IsNotNull(authored, $"the overlay prefab carries {typeof(T).Name}");
            host = new GameObject(typeof(T).Name);
            var component = host.AddComponent<T>();
            ComponentUtility.CopyComponent(authored);
            ComponentUtility.PasteComponentValues(component);
            return component;
        }

        private void NewHealthAudio(FakeDamage damage)
        {
            var audio = NewAuthored<UIHealthAudio>();
            audio.Initialize(damage, audio.transform);
        }

        private static int Sounding(EventDescription description) =>
            Instances(description).Count(i => State(i) is PLAYBACK_STATE.PLAYING or PLAYBACK_STATE.STARTING);

        [UnityTest]
        public IEnumerator LowHealth_SoundsExactlyWhileTheRuleHolds_AndStopsOnRecovery()
        {
            var alarm = Fresh(LowHealthEvent);
            var damage = new FakeDamage();
            NewHealthAudio(damage);

            damage.Shield.ApplyDamage(95f);
            yield return null;
            yield return Flush();
            Assert.AreEqual(0, Sounding(alarm), "a critical shield alone leaves the alarm off");

            damage.Health.ApplyDamage(80f);
            yield return null;
            yield return Flush();
            Debug.Log($"[FMOD] {LowHealthEvent} sounding at health 20% shield 5% = {Sounding(alarm)}");
            Assert.AreEqual(1, Sounding(alarm), "health and shield both critical sound one alarm");

            damage.Health.ApplyDamage(5f);
            yield return null;
            yield return Flush();
            Assert.AreEqual(1, Instances(alarm).Length, "more damage inside the rule keeps the one alarm");

            damage.Health.RestoreFraction(0.5f);
            yield return null;
            yield return Flush();
            Debug.Log($"[FMOD] {LowHealthEvent} sounding after recovery to 65% = {Sounding(alarm)}");
            Assert.AreEqual(0, Sounding(alarm), "recovering past the threshold stops the alarm");
        }

        [UnityTest]
        public IEnumerator LowHealth_StopsOnDeath()
        {
            var alarm = Fresh(LowHealthEvent);
            var damage = new FakeDamage();
            NewHealthAudio(damage);

            damage.Shield.ApplyDamage(100f);
            damage.Health.ApplyDamage(90f);
            yield return null;
            yield return Flush();
            Assert.AreEqual(1, Sounding(alarm), "the alarm sounds before the death");

            damage.Health.ApplyDamage(10f);
            yield return null;
            yield return Flush();
            Debug.Log($"[FMOD] {LowHealthEvent} sounding after death = {Sounding(alarm)}");
            Assert.AreEqual(0, Sounding(alarm), "death stops the alarm");
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator LowHealth_StopsWhenALosingRunIsLeftForTheTitle()
        {
            var alarm = Fresh(LowHealthEvent);
            host = new GameObject("TestServices");
            units = host.AddComponent<UnitService>();
            var objectives = host.AddComponent<ObjectiveService>();
            ShipServices.Compose(units, host.transform, presentationEnabled: true);
            var observer = TestAssets.NewObserverCam();
            observer.transform.SetParent(host.transform, false);
            rig = Object.Instantiate(TestAssets.Load<Game.PlayerRig>(RigPrefabPath), host.transform);
            yield return rig.Build(units, objectives, presentationEnabled: true, observer, host.transform,
                new SessionFrame(Vector2.zero), onPlayerDeath: null);
            rig.ApplyLoadout();

            var damage = rig.Player.Damage;
            damage.Shield.ApplyDamage(damage.Shield.MaxValue);
            damage.Health.SetFraction(HullCritical.HullThreshold);
            yield return null;
            yield return Flush();
            Assert.AreEqual(1, Sounding(alarm), "the alarm sounds in the losing fight");

            rig.Park();
            yield return null;
            yield return Flush();
            Debug.Log($"[FMOD] {LowHealthEvent} sounding after the run is left = {Sounding(alarm)}");
            Assert.AreEqual(0, Sounding(alarm), "no alarm follows the player out of the run");
        }

        [UnityTest]
        public IEnumerator ShieldDepleted_PlaysOncePerDepletion()
        {
            var depleted = Fresh(ShieldDepletedEvent);
            var damage = new FakeDamage();
            NewHealthAudio(damage);

            damage.Shield.ApplyDamage(60f);
            yield return Flush();
            Assert.AreEqual(0, Instances(depleted).Length, "a shield hit short of zero plays nothing");

            damage.Shield.ApplyDamage(60f);
            yield return Flush();
            var first = Instances(depleted).Length;
            Debug.Log($"[FMOD] {ShieldDepletedEvent} instances after the first depletion = {first}");
            Assert.AreEqual(1, first, "one cue when the shield reaches zero");

            depleted = Fresh(ShieldDepletedEvent);
            damage.Shield.ApplyDamage(10f);
            damage.Shield.RestoreFraction(0.3f);
            yield return Flush();
            Assert.AreEqual(0, Instances(depleted).Length, "damage at zero and a recharge play nothing");

            damage.Shield.ApplyDamage(100f);
            yield return Flush();
            var second = Instances(depleted).Length;
            Debug.Log($"[FMOD] {ShieldDepletedEvent} instances after the second depletion = {second}");
            Assert.AreEqual(1, second, "one cue for the second depletion");
        }

        [UnityTest]
        public IEnumerator LockOn_LockingHoldsTheLoop_LockedStopsItAndPlaysOneLocked()
        {
            var locking = Fresh(LockingEvent);
            var locked = Fresh(LockedEvent);
            var source = new FakeLock();
            NewAuthored<UILockOnAudio>().Initialize(source);
            yield return Flush();
            Assert.AreEqual(0, Instances(locking).Length, "an idle lock plays nothing");

            source.Set(LockState.Locking);
            yield return Flush();
            yield return Flush();
            yield return Flush();
            Debug.Log($"[FMOD] {LockingEvent} sounding through Locking = {Sounding(locking)} of {Instances(locking).Length}");
            Assert.AreEqual(1, Instances(locking).Length, "one locking loop");
            Assert.AreEqual(1, Sounding(locking), "the locking loop sounds through Locking");

            source.Set(LockState.Locked);
            yield return Flush();
            var lockedCount = Instances(locked).Length;
            Debug.Log($"[FMOD] at Locked: {LockingEvent} sounding = {Sounding(locking)}, {LockedEvent} instances = {lockedCount}");
            Assert.AreEqual(0, Sounding(locking), "Locked stops the locking loop");
            Assert.AreEqual(1, lockedCount, "Locked plays one cue");

            source.Set(LockState.Cooldown);
            source.Set(LockState.Idle);
            source.Set(LockState.Locking);
            yield return Flush();
            Assert.AreEqual(1, Sounding(locking), "a new lock sounds the loop again");

            source.Set(LockState.Idle);
            yield return Flush();
            Assert.AreEqual(0, Sounding(locking), "a lock dropped to Idle stops the loop");
        }

        [UnityTest]
        public IEnumerator LockingLoop_StopsWhenTheLockingShipDies()
        {
            var locking = Fresh(LockingEvent);
            var audio = NewAuthored<UILockOnAudio>();
            var registry = new ShipRegistry();
            Ship shooter = null;
            Ship target = null;
            try
            {
                var prefab = TestAssets.Load<Ship>("Assets/Prefabs/Ships/Vanguard.prefab");
                Assert.IsNotNull(prefab, "Vanguard prefab loads");
                shooter = Factory.CreateShip(prefab, null, team: 0, decisionSeed: 0, Projectiles,
                    Vector3.zero, Quaternion.identity);
                target = Factory.CreateShip(prefab, null, team: 1, decisionSeed: 0, Projectiles,
                    shooter.transform.position + shooter.transform.up * 8f, Quaternion.identity);
                registry.ActiveShips.Add(shooter);
                registry.ActiveShips.Add(target);

                var sensor = shooter.Targeting;
                Assert.IsNotNull(sensor, "Vanguard mounts a lock sensor");
                sensor.SetRegistry(registry);
                audio.Initialize(sensor);

                for (var i = 0; i < 30 && sensor.State != LockState.Locking; i++)
                    yield return new WaitForFixedUpdate();
                Assert.AreEqual(LockState.Locking, sensor.State, "a target ahead starts a lock");
                yield return Flush();
                yield return Flush();
                Assert.AreEqual(1, Sounding(locking), "the locking loop is sounding");

                TestDamage.Kill(shooter);
                yield return Flush();
                Assert.AreEqual(LockState.Idle, sensor.State, "death releases the lock");
                Assert.AreEqual(0, Sounding(locking), "death stops the locking loop");
            }
            finally
            {
                if (shooter) Object.DestroyImmediate(shooter.gameObject);
                if (target) Object.DestroyImmediate(target.gameObject);
                registry.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator Overheat_PlaysOncePerOverheat()
        {
            var overheat = Fresh(OverheatEvent);
            var heat = new FakeHeat();
            NewAuthored<UILaserAudio>().Initialize(heat);
            yield return Flush();
            Assert.AreEqual(0, Instances(overheat).Length, "binding plays nothing");

            heat.Overheat();
            yield return Flush();
            var first = Instances(overheat).Length;
            Debug.Log($"[FMOD] {OverheatEvent} instances after one overheat = {first}");
            Assert.AreEqual(1, first, "one cue per overheat");

            overheat = Fresh(OverheatEvent);
            heat.Overheat();
            yield return Flush();
            Assert.AreEqual(1, Instances(overheat).Length, "one cue for the next overheat");
        }

        [UnityTest]
        public IEnumerator BoostReady_PlaysOncePerReadyEdge_AndNoneAtSpawn()
        {
            var ready = Fresh(BoostReadyEvent);
            var status = new FakeStatus { BoostAvailable = true };
            NewAuthored<UIBoostAudio>().Initialize(status);
            yield return null;
            yield return Flush();
            Debug.Log($"[FMOD] {BoostReadyEvent} instances at a spawn with boost ready = {Instances(ready).Length}");
            Assert.AreEqual(0, Instances(ready).Length, "a spawn with boost ready stays silent");

            status.BoostAvailable = false;
            yield return null;
            yield return Flush();
            Assert.AreEqual(0, Instances(ready).Length, "spending the boost plays nothing");

            status.BoostAvailable = true;
            yield return null;
            yield return Flush();
            var edge = Instances(ready).Length;
            Debug.Log($"[FMOD] {BoostReadyEvent} instances after the ready edge = {edge}");
            Assert.AreEqual(1, edge, "one cue at the ready edge");

            ready = Fresh(BoostReadyEvent);
            yield return null;
            yield return Flush();
            Assert.AreEqual(0, Instances(ready).Length, "staying ready plays no second cue");
        }

        [UnityTest]
        public IEnumerator IncomingMissile_HeldWhileTracked_StoppedWhenTheLastLeaves()
        {
            var warning = Fresh(IncomingMissileEvent);
            var status = new FakeStatus();
            NewAuthored<UIMissileWarningAudio>().Initialize(status);
            yield return null;
            yield return Flush();
            Assert.AreEqual(0, Instances(warning).Length, "no tracker, no warning");

            var first = new FakeMissile();
            var second = new FakeMissile();
            status.Trackers.Add(first);
            yield return null;
            yield return Flush();
            Debug.Log($"[FMOD] {IncomingMissileEvent} sounding with one tracker = {Sounding(warning)}");
            Assert.AreEqual(1, Sounding(warning), "a tracker sounds the warning");

            status.Trackers.Add(second);
            status.Trackers.Remove(first);
            yield return null;
            yield return Flush();
            Assert.AreEqual(1, Instances(warning).Length, "a second tracker keeps the one warning");
            Assert.AreEqual(1, Sounding(warning), "the warning holds while a tracker remains");

            status.Trackers.Remove(second);
            yield return null;
            yield return Flush();
            Debug.Log($"[FMOD] {IncomingMissileEvent} sounding after the last tracker left = {Sounding(warning)}");
            Assert.AreEqual(0, Sounding(warning), "the last tracker leaving stops the warning");
        }

        [UnityTest]
        public IEnumerator IncomingMissile_StopsWhenThePlayerDies()
        {
            var warning = Fresh(IncomingMissileEvent);
            var status = new FakeStatus();
            NewAuthored<UIMissileWarningAudio>().Initialize(status);
            status.Trackers.Add(new FakeMissile());
            yield return null;
            yield return Flush();
            Assert.AreEqual(1, Sounding(warning), "a tracker sounds the warning");

            status.HealthPct = 0f;
            yield return null;
            yield return Flush();
            Debug.Log($"[FMOD] {IncomingMissileEvent} sounding after death with a tracker left = {Sounding(warning)}");
            Assert.AreEqual(0, Sounding(warning), "death stops the warning though the tracker remains");
        }

        [UnityTest]
        public IEnumerator LockingLoop_ReleasesWhileAMenuHolds_AndFollowsTheLockAfter()
        {
            var locking = Fresh(LockingEvent);
            var source = new FakeLock();
            NewAuthored<UILockOnAudio>().Initialize(source);
            var clock = new Game.ClockStops();
            try
            {
                source.Set(LockState.Locking);
                yield return null;
                yield return Flush();
                Assert.AreEqual(1, Sounding(locking));

                var menu = clock.HoldForScreen();
                yield return null;
                yield return Flush();
                Assert.AreEqual(0, Sounding(locking), "a menu releases the locking loop");

                menu.Dispose();
                yield return null;
                yield return Flush();
                Assert.AreEqual(1, Sounding(locking), "a lock still locking relights the loop");

                menu = clock.HoldForScreen();
                yield return Flush();
                source.Set(LockState.Idle);
                menu.Dispose();
                yield return Flush();
                yield return Flush();
                Assert.AreEqual(0, Sounding(locking), "a lock dropped during the menu stays silent");
            }
            finally { clock.ReleaseAll(); }
        }

        [UnityTest]
        public IEnumerator IncomingMissile_ReleasesWhileAMenuHolds_AndFollowsTrackersAfter()
        {
            var warning = Fresh(IncomingMissileEvent);
            var status = new FakeStatus();
            NewAuthored<UIMissileWarningAudio>().Initialize(status);
            var clock = new Game.ClockStops();
            try
            {
                var missile = new FakeMissile();
                status.Trackers.Add(missile);
                yield return null;
                yield return Flush();
                Assert.AreEqual(1, Sounding(warning));

                var menu = clock.HoldForScreen();
                yield return null;
                yield return Flush();
                Assert.AreEqual(0, Sounding(warning), "a menu releases the warning");

                menu.Dispose();
                yield return null;
                yield return Flush();
                Assert.AreEqual(1, Sounding(warning), "a tracker still present relights the warning");

                menu = clock.HoldForScreen();
                yield return null;
                yield return Flush();
                status.Trackers.Remove(missile);
                menu.Dispose();
                yield return null;
                yield return Flush();
                yield return null;
                yield return Flush();
                Assert.AreEqual(0, Sounding(warning), "a tracker dropped during the menu stays silent");
            }
            finally { clock.ReleaseAll(); }
        }
    }
}
#endif
