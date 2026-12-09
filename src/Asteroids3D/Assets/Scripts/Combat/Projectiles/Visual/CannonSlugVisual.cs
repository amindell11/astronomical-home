using System;
using Substrate.Presentation;
using UnityEngine;

namespace Combat.Projectiles.Visual
{
    [RequireComponent(typeof(Laser))]
    public sealed class CannonSlugVisual : MonoBehaviour, IPresentationPart
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int PhaseId = Shader.PropertyToID("_Phase");

        [Tooltip("Transform spun about its local up while the slug is in flight. The 3D mesh sits on this pivot; the spin is the slug's roll, not its travel. Unassigned, the visual refuses to start.")]
        [SerializeField] private Transform slugPivot;

        [Tooltip("Nose shock whose colour and fade this visual drives. Its material tint is multiplied by the shot's tint, then faded along the range. Unassigned, the mesh still rolls and the shock is left alone.")]
        [SerializeField] private Renderer bowShockRenderer;

        [Tooltip("Rings that play for as long as the slug is shown. They restart when the slug leaves the pool and clear, particles included, when it returns or presentation turns off. Unassigned, the slug flies with no rings.")]
        [SerializeField] private ParticleSystem pressureHoops;

        [Tooltip("Roll of the slug mesh about its flight axis, in degrees per second. 210 is a brisk tumble. Raising it spins the mesh faster; 0 holds the authored pose. A sensible range is 0 to 720.")]
        [SerializeField] private float rollDegreesPerSecond = 210f;

        [Tooltip("How far the nose shock fades as the slug crosses its range. The horizontal axis is distance travelled over max range, 0 at the muzzle and 1 at the end. The vertical axis is fade amount: 0 keeps full opacity, 1 fades it to 40 percent, which is as dim as a bolt gets before it despawns. The default stays solid until about 70 percent of the range, then fades. Raising a key fades the shock sooner; lowering it keeps the shock brighter for longer.")]
        [SerializeField] private AnimationCurve fadeCurve = new(
            new Keyframe(0f, 0f),
            new Keyframe(0.7f, 0f),
            new Keyframe(1f, 1f));

        private Laser laser;
        private MaterialPropertyBlock block;
        private Color bowShockColor = Color.white;
        private float phase;
        private float rollAngle;
        private bool presentationVisible = true;

        private void Awake()
        {
            if (!slugPivot)
                throw new InvalidOperationException("A cannon slug visual needs its slug pivot.");
            laser = GetComponent<Laser>();
            block = new MaterialPropertyBlock();
            if (bowShockRenderer && bowShockRenderer.sharedMaterial && bowShockRenderer.sharedMaterial.HasProperty(BaseColorId))
                bowShockColor = bowShockRenderer.sharedMaterial.GetColor(BaseColorId);
        }

        private void OnEnable()
        {
            phase = UnityEngine.Random.value;
            rollAngle = UnityEngine.Random.Range(0f, 360f);
            laser.ReturnedToPool += HandleReturn;
            ApplyPoseAndFade();
            if (presentationVisible && pressureHoops) pressureHoops.Play(true);
        }

        private void OnDisable()
        {
            laser.ReturnedToPool -= HandleReturn;
            ResetVisuals();
        }

        public void ApplyPresentation(bool visible)
        {
            presentationVisible = visible;
            enabled = visible;
            if (!visible)
            {
                StopHoops();
                return;
            }

            if (isActiveAndEnabled && pressureHoops) pressureHoops.Play(true);
        }

        private void Update()
        {
            rollAngle += rollDegreesPerSecond * Time.deltaTime;
            ApplyPoseAndFade();
        }

        private void ApplyPoseAndFade()
        {
            slugPivot.localRotation = Quaternion.AngleAxis(rollAngle, Vector3.up);
            if (!bowShockRenderer) return;
            var maxDistance = laser.MaxDistance;
            if (maxDistance <= 0f) return;
            var normalized = Mathf.Clamp01(laser.DistanceTraveled / maxDistance);
            var alphaFactor = Mathf.Lerp(1f, LaserVisual.AlphaAtRangeEnd, fadeCurve.Evaluate(normalized));
            block.SetFloat(PhaseId, phase);
            var tint = laser.Tint ?? Color.white;
            var color = bowShockColor * tint;
            color.a *= alphaFactor;
            block.SetColor(BaseColorId, color);
            bowShockRenderer.SetPropertyBlock(block);
        }

        private void HandleReturn() => ResetVisuals();

        private void ResetVisuals()
        {
            if (slugPivot) slugPivot.localRotation = Quaternion.identity;
            if (bowShockRenderer) bowShockRenderer.SetPropertyBlock(null);
            StopHoops();
        }

        private void StopHoops()
        {
            if (pressureHoops) pressureHoops.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
