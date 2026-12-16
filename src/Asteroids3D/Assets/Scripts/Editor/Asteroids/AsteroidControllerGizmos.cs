using Diagnostics;
using UnityEditor;
using UnityEngine;

namespace Asteroids
{
    [InitializeOnLoad]
    internal static class AsteroidControllerGizmos
    {
        static AsteroidControllerGizmos()
        {
            GizmoView.Register(typeof(AsteroidController), "velocity", "Velocity & Health",
                "yellow velocity arrow + red→green health bar", "Environment");
            GizmoView.Register(typeof(AsteroidController), "lobes", "Lobe Decomposition",
                "cyan wire-sphere lobe decomposition", "Environment");
        }

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected, typeof(AsteroidController))]
        private static void DrawLobes(AsteroidController asteroid, GizmoType gizmoType)
        {
            if (!GizmoView.IsOn(typeof(AsteroidController), "lobes") || !GizmoView.InScope(asteroid)) return;
            var lobes = asteroid.Lobes;
            if (lobes == null)
            {
                // Lobes arrive at spawn, so an edit-mode asteroid bakes its mesh's own.
                var mesh = asteroid.GetComponent<MeshFilter>().sharedMesh;
                if (!mesh) return;
                lobes = AsteroidLobeBaker.Bake(mesh, out _);
            }

            Gizmos.color = Color.cyan;
            var transform = asteroid.transform;
            foreach (var lobe in lobes)
                Gizmos.DrawWireSphere(transform.TransformPoint(lobe.center), lobe.radius * transform.lossyScale.x);
        }

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected, typeof(AsteroidController))]
        private static void DrawVelocityAndHealth(AsteroidController asteroid, GizmoType gizmoType)
        {
            if (!GizmoView.IsOn(typeof(AsteroidController), "velocity") || !GizmoView.InScope(asteroid)) return;
            var transform = asteroid.transform;
            if (asteroid.Rb)
            {
                Gizmos.color = Color.yellow;
                var velocity = asteroid.Rb.linearVelocity;
                var start = transform.position;
                var end = start + velocity.normalized * 2f;
                Gizmos.DrawLine(start, end);

                var right = Quaternion.Euler(0, 0, 30) * -velocity.normalized * 0.4f;
                var left = Quaternion.Euler(0, 0, -30) * -velocity.normalized * 0.4f;
                Gizmos.DrawLine(end, end + right);
                Gizmos.DrawLine(end, end + left);
            }

            var damage = asteroid.Damage;
            if (!Application.isPlaying || !(damage.MaxHealth > 0f)) return;
            var healthPercent = Mathf.Clamp01(damage.Health / damage.MaxHealth);
            Gizmos.color = Color.Lerp(Color.red, Color.green, healthPercent);

            var barLength = transform.localScale.x;
            var barScale = 0.05f * transform.localScale.x;
            var barSize = new Vector3(barLength * healthPercent, barScale, barScale);
            var barPosition = transform.position + Vector3.up * (transform.localScale.x * 0.6f);
            Gizmos.DrawCube(barPosition, barSize);
        }
    }
}
