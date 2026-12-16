using Damage;
using System;
using System.Collections.Generic;
using Asteroids.Fragnetics;
using Ships;
using Substrate.Presentation;
using UnityEngine;
using UnityEngine.Pool;
using Utils;

namespace Asteroids.Spawning
{
    [RequireComponent(typeof(Fragger))]
    public class AsteroidSpawner : MonoBehaviour
    {
        [SerializeField] private AsteroidSpawnSettings settings;

        public AsteroidSpawnSettings Settings => settings;

        public int ActiveCount => active.Count;

        public event Action<AsteroidController> OnFragmentSpawned;

        private readonly HashSet<AsteroidController> active = new();
        private ObjectPool<AsteroidController> pool;
        private int poolMaxSizeHint;
        private Func<Vector3?> anchorPosition;
        private Fragger fragger;
        private CollisionDamageLaw damageLaw;
        private bool presentationEnabled = true;

        // Lazy, so the owning field can pre-size it and swap settings before the first spawn.
        private ObjectPool<AsteroidController> Pool => pool ??= new ObjectPool<AsteroidController>(
            CreateAsteroid,
            ast => ast.gameObject.SetActive(true),
            ast => ast.gameObject.SetActive(false),
            Destroy,
            false,
            settings.poolCapacity,
            Mathf.Max(settings.maxPoolSize, poolMaxSizeHint));

        /// <summary>Plane-projected position every spawned asteroid LODs its mesh collider against; null when the owning field has no subject.</summary>
        public Vector3? AnchorPosition => anchorPosition?.Invoke();

        /// <summary>Stage the subject probe every asteroid reads live; the owning field decides who the subject is.</summary>
        public void SetAnchor(Func<Vector3?> anchorPosition)
        {
            this.anchorPosition = anchorPosition;
        }

        /// <summary>Session presentation policy for every later spawn; staged by the owning field before the first spawn. The pool is arena-local, so applying once per created instance covers all reuse.</summary>
        public void SetPresentation(bool enabled)
        {
            presentationEnabled = enabled;
        }

        private AsteroidController CreateAsteroid()
        {
            var ast = Instantiate(settings.asteroidPrefab, Vector3.zero, Quaternion.identity, transform);
            PresentationApplier.Apply(ast.gameObject, presentationEnabled);
            return ast;
        }

        /// <summary>Collision-damage law for every later spawn, fragments included.</summary>
        public void SetCollisionDamageLaw(CollisionDamageLaw law) => damageLaw = law;

        /// <summary>Must precede the first spawn; the pool binds to the active settings.</summary>
        public void UseSettings(AsteroidSpawnSettings rocks)
        {
            if (!rocks) throw new ArgumentNullException(nameof(rocks));
            if (rocks == settings) return;
            if (pool != null)
                throw new InvalidOperationException(
                    $"Spawner '{name}' already spawned from '{settings.name}'; it cannot switch to '{rocks.name}'.");
            settings = rocks;
        }

        /// <summary>
        /// Raises the pool's retained-object cap to the given worst-case count.
        /// Must be called before the first spawn; later calls are ignored.
        /// </summary>
        public void PreSizePool(int worstCaseCount)
        {
            if (pool != null) return;
            poolMaxSizeHint = Mathf.Max(poolMaxSizeHint, worstCaseCount);
        }

        private void Awake() => fragger = GetComponent<Fragger>();

        public void DespawnAll()
        {
            // Stop settle before release so it cannot despawn a later occupant.
            fragger.CancelPending();
            foreach (var a in new List<AsteroidController>(active)) Despawn(a);
        }

        public void Despawn(AsteroidController ast)
        {
            active.Remove(ast);
            Pool.Release(ast);
        }

        public AsteroidController Spawn(Pose pose, in AsteroidAttributes attrs, uint breakSeed)
        {
            var ast = SpawnAtPose(pose);
            ast.Initialize(this, fragger, attrs.MeshInfo, attrs.MeshIndex, attrs.Mass, attrs.Scale, attrs.Velocity, attrs.AngularVelocity, breakSeed, damageLaw);
            active.Add(ast);
            return ast;
        }

        /// <summary>The fragment's break seed is drawn from its parent's stream: seeds follow lineage, not break order.</summary>
        public (AsteroidController rock, int epoch) SpawnFragment(Frag frag, ref DeterministicRandom parentBreakStream, Ship thrower)
        {
            var pose = new Pose(frag.Position, frag.Rotation);
            var attrs = AsteroidAttributes.RollForMass(settings, frag.Mass, frag.Velocity, frag.Spin, ref parentBreakStream);
            var ast = Spawn(pose, attrs, parentBreakStream.NextUInt());
            // OnFragmentSpawned may reuse this component before it returns.
            var epoch = ast.SpawnEpoch;
            if (thrower)
                ast.Damage.ThrownBy(thrower);
            OnFragmentSpawned?.Invoke(ast);
            return (ast, epoch);
        }

        private AsteroidController SpawnAtPose(Pose pose)
        {
            var ast = Pool.Get();
            ast.transform.SetParent(transform);
            ast.transform.SetPositionAndRotation(pose.position, pose.rotation);
            return ast;
        }
    }
}
