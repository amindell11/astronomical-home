#if UNITY_EDITOR && ASTRO_FMOD
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Combat.Projectiles;
using Combat.Targeting;
using FMOD.Studio;
using FMODUnity;
using Game.Audio;
using Movement;
using NUnit.Framework;
using Ships.Audio;
using Ships.Keystones;
using Ships.Keystones.Kits;
using Ships.Movement;
using Ships.Presentation;
using Ships.Registry;
using Ships.Visuals;
using Substrate.Presentation;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Audio
{
    [Category("Audio")]
    public class SfxSuiteWiringPlayModeTests : FmodEvidenceFixture
    {
        private const string RigPrefabPath = "Assets/Visuals/Ships/_Shared/ShipBaseRig.prefab";
        private const string BulwarkPath = "Assets/Prefabs/Ships/Bulwark.prefab";
        private const string BulwarkDashPath = "Assets/Prefabs/Keystones/Bulwark_Dash.prefab";
        private const string IonMinePath = "Assets/Prefabs/Weapons/Projectiles/IonMine.prefab";

        private const string ThrusterEvent = "event:/Ships/Thruster";
        private const string CollisionEvent = "event:/Ships/Collision";
        private const string RamHitEvent = "event:/Ships/RamHit";
        private const string IonDetonateEvent = "event:/Weapons/IonMine/Detonate";

        private static readonly Kinematics Still = new(Vector2.zero, Vector2.zero, 0f, 0f, 0f);

        private GameObject host;
        private GameObject extra;

        [TearDown]
        public override void TearDown()
        {
            if (host) Object.DestroyImmediate(host);
            if (extra) Object.DestroyImmediate(extra);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator SustainedFlightEvents_RouteThroughTheWorldBus()
        {
            var paths = new[] { ThrusterEvent, "event:/Ships/Engine", "event:/Weapons/Missile/Flight",
                "event:/Weapons/Grenade/Flight", "event:/Weapons/Grenade/Thruster" };
            extra = new GameObject("Listener");
            extra.AddComponent<StudioListener>();
            var missed = new List<string>();
            var world = RuntimeManager.GetBus(MixBuses.World);
            Assert.AreEqual(FMOD.RESULT.OK, world.lockChannelGroup());
            try
            {
                RuntimeManager.StudioSystem.flushCommands();
                foreach (var path in paths)
                {
                    var description = Fresh(path);
                    var instance = RuntimeManager.CreateInstance(path);
                    try
                    {
                        instance.set3DAttributes(Vector3.zero.To3DAttributes());
                        if (path == "event:/Ships/Engine") instance.setParameterByName("Thrust", 1f);
                        instance.start();
                        yield return new WaitForSecondsRealtime(.3f);
                        yield return Flush();
                        Assert.That(State(instance), Is.EqualTo(PLAYBACK_STATE.PLAYING).Or.EqualTo(PLAYBACK_STATE.SUSTAINING), path);
                        Assert.AreEqual(FMOD.RESULT.OK, instance.getChannelGroup(out var group), path);
                        var underWorld = false;
                        Assert.AreEqual(FMOD.RESULT.OK, world.getChannelGroup(out var worldGroup), path);
                        while (group.hasHandle())
                        {
                            if (group.handle == worldGroup.handle)
                            {
                                underWorld = true;
                                break;
                            }
                            if (group.getParentGroup(out var parent) != FMOD.RESULT.OK) break;
                            group = parent;
                        }
                        Debug.Log($"[FMOD] {path} routes through World={underWorld}");
                        if (!underWorld) missed.Add(path);
                    }
                    finally
                    {
                        instance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
                        instance.release();
                        description.releaseAllInstances();
                    }
                }
            }
            finally { world.unlockChannelGroup(); }
            Assert.That(missed, Is.Empty, "sustained world events route through the World bus, so the menu filter reaches them");
        }

        [UnityTest]
        public IEnumerator DirectionalThrusters_CreateOneInstancePerActiveSocket_AndStopWhenReleased()
        {
            var description = Fresh(ThrusterEvent);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BulwarkPath);
            host = Object.Instantiate(prefab.GetComponentInChildren<ShipVisualRig>(true).gameObject);
            var applied = default(AppliedThrust);
            var view = new ShipView(host.transform, null, null, null, false, thrust: () => applied);
            var thrusters = host.GetComponentInChildren<ThrusterVisuals>(true);
            thrusters.Bind(view);
            host.GetComponentInChildren<ThrusterAudio>(true).Bind(view);
            yield return null;
            yield return Flush();
            Assert.AreEqual(0, Instances(description).Length, "idle thrusters play nothing");

            var strafe = new AppliedThrust(new Vector2(1f, 0f), 0f, 0f);
            applied = strafe;
            yield return null;
            yield return null;
            yield return Flush();

            var firing = Instances(description);
            Debug.Log($"[FMOD] {ThrusterEvent} right-strafe instances={firing.Length}");
            Assert.AreEqual(2, firing.Length, "right strafe fires both left-side RCS sockets");
            var sockets = Enumerable.Range(0, thrusters.RcsCount).Where(thrusters.IsRcsLit)
                .Select(i => thrusters.RcsSocket(i).position).ToArray();
            Assert.AreEqual(2, sockets.Length, "right strafe lights two sockets");
            foreach (var socket in sockets)
                Assert.That(firing.Count(inst => Vector3.Distance(Position(inst), socket) < 0.01f), Is.EqualTo(1),
                    "each lit socket owns a spatially placed instance");
            Assert.That(firing.Count(Sounding), Is.EqualTo(2), "both sockets lit on the same frame sound");

            applied = default;
            while (Enumerable.Range(0, thrusters.RcsCount).Any(thrusters.IsRcsLit)) yield return null;
            yield return null;
            yield return Flush();
            var fading = new HashSet<System.IntPtr>(Instances(description).Select(inst => inst.handle));
            applied = strafe;
            yield return null;
            yield return null;
            yield return Flush();
            var relit = Instances(description).Where(inst => !fading.Contains(inst.handle)).ToArray();
            Assert.AreEqual(2, relit.Length, "a flicker starts one new instance per lit socket");
            Assert.That(relit.Count(Sounding), Is.EqualTo(2), "sockets that flicker off and back on sound again");

            applied = default;
            yield return new WaitForSecondsRealtime(0.25f);
            yield return Flush();

            var states = Instances(description).Select(State).ToArray();
            Debug.Log($"[FMOD] {ThrusterEvent} after release: {string.Join(",", states)}");
            Assert.That(states.Count(state => state is PLAYBACK_STATE.PLAYING or PLAYBACK_STATE.STARTING),
                Is.Zero, "releasing thrust fades out the thrusters");
        }

        private static bool Sounding(EventInstance instance) =>
            State(instance) is PLAYBACK_STATE.PLAYING or PLAYBACK_STATE.STARTING or PLAYBACK_STATE.SUSTAINING;

        [UnityTest]
        public IEnumerator ShipCollision_ScalesCollisionEnergyParameter_LightVsHeavy()
        {
            var description = Fresh(CollisionEvent);
            var authored = AssetDatabase.LoadAssetAtPath<GameObject>(RigPrefabPath).GetComponentInChildren<ShipCollisionAudio>(true);
            Assert.IsNotNull(authored, "ShipBaseRig carries ShipCollisionAudio");

            host = new GameObject("ShipCollisionAudioTest");
            var audio = host.AddComponent<ShipCollisionAudio>();
            ComponentUtility.CopyComponent(authored);
            ComponentUtility.PasteComponentValues(audio);
            var channel = new CollisionChannel();
            audio.Bind(new ShipView(host.transform, null, null, null, false, collisions: channel));

            channel.Raise(new ShipCollision(Vector3.zero, 500f));
            yield return Flush();
            Assert.AreEqual(0, Instances(description).Length, "sub-threshold scrape stays silent");

            channel.Raise(new ShipCollision(new Vector3(1f, 0f, 0f), 10000f));
            yield return Flush();
            var light = Instances(description);
            Assert.AreEqual(1, light.Length, "light collision plays one instance");
            var lightEnergy = Parameter(light[0], "CollisionEnergy");

            yield return new WaitForSecondsRealtime(0.12f);
            description = Fresh(CollisionEvent);
            channel.Raise(new ShipCollision(new Vector3(2f, 0f, 0f), 200000f));
            yield return Flush();
            var heavy = Instances(description);
            Assert.AreEqual(1, heavy.Length, "heavy collision plays one instance");
            var heavyEnergy = Parameter(heavy[0], "CollisionEnergy");

            Debug.Log($"[FMOD] {CollisionEvent} lightEnergy={lightEnergy:F3} heavyEnergy={heavyEnergy:F3}");
            Assert.That(lightEnergy, Is.GreaterThan(0f).And.LessThan(0.5f), "light impact sits in the lower half");
            Assert.That(heavyEnergy, Is.GreaterThan(0.95f), "heavy impact reaches the top tier");
        }

        [UnityTest]
        public IEnumerator RamImpact_PlaysRamHitWithCollisionEnergy()
        {
            var description = Fresh(RamHitEvent);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BulwarkDashPath);
            host = Object.Instantiate(prefab);
            var ram = host.GetComponent<RamDash>();
            extra = new GameObject("RamShip");
            var body = extra.AddComponent<Rigidbody>();
            body.mass = 1600f;
            body.useGravity = false;
            ram.Initialize(new KeystoneHost(null, body, 1f, new LockChannel()));

            ram.Step(Still, 1f, Time.fixedDeltaTime, out _);
            for (var step = 0; ram.Braking && step < 200; step++)
                ram.Step(Still, 0f, Time.fixedDeltaTime, out _);

            var target = new GameObject("Target");
            var targetCol = target.AddComponent<BoxCollider>();
            var targetBody = target.AddComponent<Rigidbody>();
            targetBody.mass = 800f;
            targetBody.useGravity = false;
            try
            {
                ram.OnContact(new KeystoneContact(ShipId.Invalid, 1600f, new Vector3(20f, 0f, 0f),
                    targetCol, targetBody, Vector3.right, 1f, 20f));
                yield return Flush();

                var played = Instances(description);
                Assert.AreEqual(1, played.Length, "ram contact plays one RamHit");
                var energy = Parameter(played[0], "CollisionEnergy");
                Debug.Log($"[FMOD] {RamHitEvent} instances={played.Length} CollisionEnergy={energy:F3}");
                Assert.That(energy, Is.GreaterThan(0.3f).And.LessThanOrEqualTo(1f), "ram impact energy maps cleanly");
            }
            finally
            {
                Object.DestroyImmediate(target);
            }
        }

        [UnityTest]
        public IEnumerator IonMine_PrefabPointsAtIonMineDetonateEvent()
        {
            var description = Fresh(IonDetonateEvent);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(IonMinePath);
            Assert.IsNotNull(prefab, IonMinePath);
            host = Object.Instantiate(prefab);
            var mine = host.GetComponent<IonMine>();
            Assert.IsNotNull(mine, "IonMine prefab carries IonMine");

            var detonate = typeof(IonMine).GetMethod("Detonate",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(detonate);
            detonate.Invoke(mine, null);
            yield return Flush();

            var played = Instances(description);
            Debug.Log($"[FMOD] {IonDetonateEvent} instances={played.Length}");
            Assert.AreEqual(1, played.Length, "ion mine detonation plays event:/Weapons/IonMine/Detonate");
            AssertPlaying(played[0], "ion mine detonation sounds");
        }
    }
}
#endif
