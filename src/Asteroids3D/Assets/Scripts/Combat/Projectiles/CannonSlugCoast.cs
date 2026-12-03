using Substrate;
using UnityEngine;

namespace Combat.Projectiles
{
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(Pellet), typeof(Rigidbody))]
    public sealed class CannonSlugCoast : MonoBehaviour
    {
        private const float CoastSpeed = 20f;
        private const float RampSeconds = 0.35f;

        private Pellet pellet;
        private Rigidbody body;
        private Vector3 coastVelocity;
        private Vector3 velocityDrop;
        private float elapsed;
        private bool ramping;

        private void Awake()
        {
            pellet = GetComponent<Pellet>();
            body = GetComponent<Rigidbody>();
        }

        private void OnEnable() => pellet.Launched += BeginRamp;

        private void OnDisable()
        {
            pellet.Launched -= BeginRamp;
            ramping = false;
        }

        private void BeginRamp()
        {
            var direction = GamePlane.WorldDirOnPlane(transform.up);
            velocityDrop = direction * (pellet.LaserSpeed - CoastSpeed);
            coastVelocity = body.linearVelocity - velocityDrop;
            elapsed = 0f;
            ramping = true;
        }

        private void FixedUpdate()
        {
            if (!ramping) return;

            if (elapsed >= RampSeconds)
            {
                body.linearVelocity = coastVelocity;
                ramping = false;
                return;
            }

            var dt = Time.fixedDeltaTime;
            var interval = Mathf.Min(dt, RampSeconds - elapsed);
            var remainingAverage = (1f - (elapsed + interval * 0.5f) / RampSeconds) * interval / dt;
            body.linearVelocity = coastVelocity + velocityDrop * remainingAverage;
            elapsed += interval;
        }
    }
}
