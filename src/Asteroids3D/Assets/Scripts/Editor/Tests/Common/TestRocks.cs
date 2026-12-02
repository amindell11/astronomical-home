#if UNITY_EDITOR
using System.Reflection;
using Asteroids;
using UnityEngine;
using Substrate;

namespace Tests.Common
{
    /// <summary>Builds pool-shaped test asteroids without the spawner stack: required components plus a Rigidbody, Awake forced (EditMode runs no lifecycle).</summary>
    public static class TestRocks
    {
        private static readonly MethodInfo AwakeMethod =
            typeof(AsteroidController).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);

        public static AsteroidController Spawn(Vector2 planePos)
        {
            var go = new GameObject("TestRock");
            go.AddComponent<Rigidbody>();
            var rock = go.AddComponent<AsteroidController>();
            AwakeMethod.Invoke(rock, null);
            go.transform.position = GamePlane.PlanePointToWorld(planePos);
            return rock;
        }
    }
}
#endif
