#if UNITY_EDITOR
using Asteroids;
using Asteroids.Spawning;
using NUnit.Framework;
using UnityEngine;

namespace Tests.EditMode
{
    /// <summary>
    /// The multi-sphere ("lobe") decomposition baker: deterministic covering spheres
    /// along a mesh's principal axis. K=1 must reproduce the single mean-vertex circle;
    /// elongated meshes split into 2..3 lobes.
    /// </summary>
    [Category("Asteroids")]
    public class AsteroidLobeBakerEditModeTests
    {
        private static Mesh PrimitiveMesh(PrimitiveType type)
        {
            var go = GameObject.CreatePrimitive(type);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh; // built-in shared asset (not destroyed)
            Object.DestroyImmediate(go);
            return mesh;
        }

        [Test]
        public void Bake_NearSphere_IsSingleLobe_MatchingMeanVertexRadius()
        {
            var mesh = PrimitiveMesh(PrimitiveType.Sphere); // isotropic → K=1
            var lobes = AsteroidLobeBaker.Bake(mesh, out float aspect);

            Assert.That(aspect, Is.LessThan(1.3f), "isotropic sphere should classify K=1");
            Assert.That(lobes.Length, Is.EqualTo(1));
            Assert.That(lobes[0].center, Is.EqualTo(Vector3.zero));
            Assert.That(lobes[0].radius,
                Is.EqualTo(AsteroidLobeBaker.MeanVertexRadius(mesh)).Within(1e-5f));
        }

        [Test]
        public void Bake_Rod_IsTwoLobes_SeparatedAlongLongAxis_EachTighterThanSingleCircle()
        {
            // Unity's capsule is long in Y and finely tessellated, so the PCA is clean.
            var mesh = PrimitiveMesh(PrimitiveType.Capsule);
            float singleCircle = AsteroidLobeBaker.MeanVertexRadius(mesh);
            var lobes = AsteroidLobeBaker.Bake(mesh, out _);

            Assert.That(lobes.Length, Is.EqualTo(2));
            CollectionAssert.AreEqual(lobes, AsteroidLobeBaker.Bake(mesh, out _), "a rebake gives the same lobes");

            Vector3 delta = lobes[0].center - lobes[1].center;
            float sep = delta.magnitude;
            Assert.That(sep, Is.GreaterThan(0.7f), "lobe centers should be separated along the long axis");
            float maxComp = Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y), Mathf.Abs(delta.z));
            Assert.That(maxComp, Is.GreaterThan(0.9f * sep),
                "separation should be dominated by one principal axis");

            foreach (var lobe in lobes)
                Assert.That(lobe.radius, Is.LessThan(singleCircle),
                    "each split lobe should be tighter than the single mean-vertex circle");
        }
    }
}
#endif
