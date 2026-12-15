using System;
using Asteroids;
using Ships;
using Substrate;
using UnityEngine;
using Utils;

namespace Combat.Projectiles
{
    /// <summary>
    /// A charged node stuck to a ship or asteroid by an Arc Web hit. The firing weapon owns the set of live
    /// nodes and arcs lightning between them; the node only follows its anchor and tracks its own lifetime.
    /// </summary>
    public sealed class ArcWebNode : MonoBehaviour, IReleasable
    {
        private Transform anchor;
        private Vector3 localOffset;
        private AsteroidDamage rock;
        private int rockEpoch;
        private float age;
        private float duration;

        public event Action Released;
        public Ship TargetShip { get; private set; }
        public Transform Anchor => anchor;
        public float Remaining => duration > 0f ? Mathf.Clamp01(1f - age / duration) : 0f;

        /// <summary>Bumps on every attach, so an owner can tell its node from a pooled reuse of the same instance.</summary>
        public int Serial { get; private set; }

        public Vector3 Position => anchor ? GamePlane.WorldPointOnPlane(anchor.TransformPoint(localOffset)) : transform.position;

        public bool Live => anchor && anchor.gameObject.activeInHierarchy && age < duration
                            && (!TargetShip || TargetShip.HealthPct > 0f)
                            && (!rock || rock.SpawnEpoch == rockEpoch);

        public void Attach(Ship ship, AsteroidDamage asteroid, Vector3 point, float seconds)
        {
            TargetShip = ship;
            rock = asteroid;
            anchor = ship ? ship.transform : asteroid.transform;
            rockEpoch = asteroid ? asteroid.SpawnEpoch : 0;
            localOffset = anchor.InverseTransformPoint(point);
            duration = seconds;
            age = 0f;
            Serial++;
            transform.position = Position;
        }

        public void Refresh(Vector3 point)
        {
            localOffset = anchor.InverseTransformPoint(point);
            age = 0f;
        }

        public void Tick(float dt)
        {
            age += dt;
            transform.position = Position;
        }

        private void LateUpdate()
        {
            if (anchor) transform.position = Position;
        }

        public void ReturnToPoolImmediate()
        {
            if (!gameObject.activeSelf) return;
            Released?.Invoke();
            anchor = null;
            rock = null;
            TargetShip = null;
            age = duration = 0f;
            SimplePool<ArcWebNode>.Release(this);
        }
    }
}
