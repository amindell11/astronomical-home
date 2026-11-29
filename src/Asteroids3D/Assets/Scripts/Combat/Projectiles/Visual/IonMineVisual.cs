using System;
using Substrate;
using Substrate.Presentation;
using UnityEngine;

namespace Combat.Projectiles.Visual
{
    [RequireComponent(typeof(IonMine))]
    public sealed class IonMineVisual : MonoBehaviour, IPresentationPart
    {
        private static readonly int EmissionStrengthId = Shader.PropertyToID("_EmissionStrength");

        [Tooltip("The model's spin axis is this pivot's local Y.")]
        [SerializeField] private Transform modelPivot;
        [Tooltip("The renderer whose emission is the armed light.")]
        [SerializeField] private MeshRenderer armedLights;

        [Header("Drop tumble")]
        [Tooltip("Degrees off flat at the start of the slide.")]
        [SerializeField] private float tumbleTilt = 96f;
        [Tooltip("Degrees turned about the spin axis during the slide.")]
        [SerializeField] private float tumbleSpin = 400f;

        [Header("Settled")]
        [Tooltip("Seconds per turn once settled.")]
        [SerializeField, Min(0.1f)] private float spinPeriod = 3.5f;

        [Header("Pulse")]
        [Tooltip("Seconds for one breathing pulse.")]
        [SerializeField, Min(0.1f)] private float pulsePeriod = 1.6f;
        [Tooltip("How much the model swells.")]
        [SerializeField, Range(0f, 0.2f)] private float pulseScale = 0.04f;
        [Tooltip("How far the armed light dips at the low point of the pulse.")]
        [SerializeField, Range(0f, 1f)] private float pulseDim = 0.25f;

        private IonMine mine;
        private Vector3 authoredScale;
        private Quaternion flat = Quaternion.identity;
        private MaterialPropertyBlock block;

        private void Awake()
        {
            if (!modelPivot)
                throw new InvalidOperationException("An ion mine visual needs its model pivot.");
            if (!armedLights)
                throw new InvalidOperationException("An ion mine visual needs its armed lights.");
            mine = GetComponent<IonMine>();
            authoredScale = modelPivot.localScale;
            block = new MaterialPropertyBlock();
        }

        private void OnEnable() => mine.Launched += OnLaunched;
        private void OnDisable() => mine.Launched -= OnLaunched;
        public void ApplyPresentation(bool visible) => enabled = visible;

        private void OnLaunched()
        {
            flat = Quaternion.LookRotation(mine.SlideHeading, GamePlane.Normal);
            Pose();
        }

        private void LateUpdate() => Pose();

        private void Pose()
        {
            var since = mine.SinceLaunch;
            var arming = mine.ArmingTime;
            var p = arming > 0f ? Mathf.Clamp01(since / arming) : 1f;
            var ease = 1f - (1f - p) * (1f - p);
            var settledFor = Mathf.Max(0f, since - arming);
            var spinAngle = tumbleSpin * ease + 360f / spinPeriod * settledFor;
            modelPivot.rotation = flat
                * Quaternion.AngleAxis(tumbleTilt * (1f - ease), Vector3.right)
                * Quaternion.AngleAxis(spinAngle, Vector3.up);

            var armed = mine.Armed;
            var wave = armed
                ? 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * settledFor / pulsePeriod)
                : 0f;
            modelPivot.localScale = authoredScale * (1f + (armed ? pulseScale * wave : 0f));
            block.SetFloat(EmissionStrengthId, armed ? 1f - pulseDim * wave : 0f);
            armedLights.SetPropertyBlock(block);
        }
    }
}
