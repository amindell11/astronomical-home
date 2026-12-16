#if UNITY_EDITOR
using Asteroids;
using Asteroids.Spawning;
using NUnit.Framework;
using UnityEngine;

namespace Tests.EditMode
{
    [Category("Asteroids")]
    public class AsteroidRadiusEditModeTests
    {
        private static Mesh PrimitiveMesh(PrimitiveType type)
        {
            var go = GameObject.CreatePrimitive(type);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(go);
            return mesh;
        }

        [Test]
        public void RadiusFromVolume_UnitSphereVolume_IsUnitRadius()
        {
            Assert.That(AsteroidGeometry.RadiusFromVolume(4f / 3f * Mathf.PI),
                Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void MeshVolume_UnitCube_IsOne()
        {
            var mesh = PrimitiveMesh(PrimitiveType.Cube);
            Assert.That(AsteroidMeshVolume.TryCompute(mesh, out var volume, out var centroid), Is.True);
            Assert.That(volume, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(centroid.magnitude, Is.LessThan(1e-4f));
        }

        [Test]
        public void ShippedSettings_PassTheBuildGate()
        {
            Assert.DoesNotThrow(AsteroidGeometryBuildGate.Validate);
        }
    }
}
#endif
