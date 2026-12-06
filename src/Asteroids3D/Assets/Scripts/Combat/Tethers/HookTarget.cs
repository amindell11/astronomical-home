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
        private readonly AsteroidDamage asteroid;
        private readonly int epoch;

        public HookTarget(Rigidbody body, AsteroidDamage asteroid = null, Ship ship = null)
        {
            Body = body;
            Ship = ship;
            this.asteroid = asteroid;
            epoch = asteroid ? asteroid.SpawnEpoch : 0;
        }

        public bool Alive => Body && Body.gameObject.activeInHierarchy && (!asteroid || asteroid.SpawnEpoch == epoch);

        public Vector3 WorldPoint(Vector3 localPoint) => GamePlane.WorldPointOnPlane(Body.transform.TransformPoint(localPoint));

        public Vector3 CenterOfMass => GamePlane.WorldPointOnPlane(Body.worldCenterOfMass);
    }
}
