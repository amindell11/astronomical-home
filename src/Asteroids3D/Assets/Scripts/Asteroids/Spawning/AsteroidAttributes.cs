using UnityEngine;
using Utils;

namespace Asteroids.Spawning
{
    /// <summary>
    /// Everything that defines an asteroid's identity apart from its pose:
    /// mesh, mass, scale and initial kinematics. Orientation travels on the
    /// spawn <see cref="Pose"/>; the deterministic field generates both from
    /// one seeded stream (<see cref="Fields.Core.FieldAsteroidSpec"/>).
    /// </summary>
    public readonly struct AsteroidAttributes
    {
        public readonly AsteroidSpawnSettings.MeshInfo MeshInfo;
        public readonly int MeshIndex;
        public readonly float Mass;
        public readonly float Scale;
        public readonly Vector3 Velocity;
        public readonly Vector3 AngularVelocity;

        public AsteroidAttributes(
            AsteroidSpawnSettings.MeshInfo meshInfo,
            int meshIndex,
            float mass,
            float scale,
            Vector3 velocity,
            Vector3 angularVelocity)
        {
            MeshInfo = meshInfo;
            MeshIndex = meshIndex;
            Mass = mass;
            Scale = scale;
            Velocity = velocity;
            AngularVelocity = angularVelocity;
        }

        /// <summary>A fragment: the mesh pick draws from its parent's break stream, so it replays with its lineage.</summary>
        public static AsteroidAttributes RollForMass(AsteroidSpawnSettings settings, float mass, Vector3 velocity,
            Vector3 angularVelocity, ref DeterministicRandom rng)
        {
            var meshIndex = rng.RangeInt(settings.meshInfos.Length);
            var meshInfo = settings.meshInfos[meshIndex];
            var baseMass = meshInfo.cachedVolume * settings.density;
            var scale = Mathf.Pow(mass / baseMass, 1f / 3f);
            return new AsteroidAttributes(meshInfo, meshIndex, mass, scale, velocity, angularVelocity);
        }
    }
}
