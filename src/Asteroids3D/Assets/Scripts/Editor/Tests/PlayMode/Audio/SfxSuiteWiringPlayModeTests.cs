#if UNITY_EDITOR && ASTRO_FMOD
using System.Collections;
using Combat.Targeting;
using Movement;
using NUnit.Framework;
using Ships.Audio;
using Ships.Keystones;
using Ships.Keystones.Kits;
using Ships.Presentation;
using Ships.Registry;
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
        private const string BulwarkDashPath = "Assets/Prefabs/Keystones/Bulwark_Dash.prefab";

        private const string CollisionEvent = "event:/Ships/Collision";
        private const string RamHitEvent = "event:/Ships/RamHit";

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

    }
}
#endif
