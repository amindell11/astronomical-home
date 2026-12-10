using Asteroids;
using Ships;
using Substrate;
using UnityEngine;

namespace Combat.Tethers
{
    public readonly struct HookTarget
    {
        public readonly Rigidbody Body;
        public readonly Ship Ship;
        public readonly bool IsAsteroid;
        public readonly float Radius;
        private readonly AsteroidDamage asteroid;
        private readonly int epoch;

        public HookTarget(Rigidbody body, AsteroidDamage asteroid = null, Ship ship = null, float radius = 0f)
        {
            Body = body;
            Ship = ship;
            this.asteroid = asteroid;
            epoch = asteroid ? asteroid.SpawnEpoch : 0;
            IsAsteroid = asteroid || (body && body.gameObject.layer == LayerIds.Asteroid);
            Radius = asteroid ? asteroid.Radius : Mathf.Max(0f, radius);
        }

        /// <summary>A rock that breaks under fire, as opposed to a ship or indestructible cover.</summary>
        public bool Breakable => asteroid;

        public AsteroidDamage Asteroid => asteroid;

        public bool Alive => Body && Body.gameObject.activeInHierarchy && (!asteroid || asteroid.SpawnEpoch == epoch);

        public Vector3 WorldPoint(Vector3 localPoint) => GamePlane.WorldPointOnPlane(Body.transform.TransformPoint(localPoint));

        public Vector3 CenterOfMass => GamePlane.WorldPointOnPlane(Body.worldCenterOfMass);
    }
}
