using Substrate;
using Substrate.Presentation;
using UnityEngine;
using Utils;

namespace Combat.Projectiles.Visual
{
    [RequireComponent(typeof(Laser))]
    public sealed class AirburstShellVisual : MonoBehaviour, IPresentationPart
    {
        [Tooltip("Line renderer that pulses amber around a shell armed for airburst.")]
        [SerializeField] private LineRenderer armingRing;
        [Tooltip("Pooled flash played at the shell's manual detonation point.")]
        [SerializeField] private PooledVFX burstFlash;

        private Laser shell;

        private void Awake()
        {
            shell = GetComponent<Laser>();
            armingRing.positionCount = 24;
            armingRing.loop = true;
        }

        private void OnEnable()
        {
            armingRing.enabled = false;
            shell.AirburstBurst += Burst;
        }

        private void OnDisable()
        {
            shell.AirburstBurst -= Burst;
            armingRing.enabled = false;
        }

        public void ApplyPresentation(bool visible)
        {
            enabled = visible;
            if (armingRing) armingRing.enabled = visible && shell && shell.AirburstArmed;
        }

        private void Update()
        {
            armingRing.enabled = shell.AirburstArmed;
            if (!shell.AirburstArmed) return;
            armingRing.DrawCircle(transform.position - GamePlane.Normal * 0.2f, 0.48f + 0.11f * Mathf.Sin(Time.time * 23f));
        }

        private void Burst() => PooledVFX.Play(burstFlash, transform.position, transform.rotation, 2.5f);
    }
}
