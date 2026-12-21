using Substrate.Presentation;
using UnityEngine;

namespace Combat.Projectiles.Visual
{
    [RequireComponent(typeof(Laser))]
    public class LaserVisual : MonoBehaviour, IPresentationPart
    {
        // Written to both common main-color names so one block serves either shader family; the unused id is ignored.
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private static readonly int PhaseId = Shader.PropertyToID("_Phase");
        private static readonly int CutoffId = Shader.PropertyToID("_Cutoff");
        private const string AlphaTestKeyword = "_ALPHATEST_ON";

        // The bolt can hit until despawn at range end, so it never fades fully.
        internal const float AlphaAtRangeEnd = 0.4f;

        [Header("Fade Settings")]
        [SerializeField] private AnimationCurve fadeCurve = new(
            new Keyframe(0f, 0f),
            new Keyframe(0.7f, 0f),
            new Keyframe(1f, 1f)
        );

        [Tooltip("Multiplies the bolt's colour once it has banked off a rock.")]
        [SerializeField] private Color bankedTint = new(1f, 0.35f, 1f, 1f);

        private Laser laser;
        private Renderer[] renderers;
        private Color[] originalColors;
        private float[] originalCutoffs;
        private MaterialPropertyBlock block;
        private float cracklePhase;

        private void Awake()
        {
            laser = GetComponent<Laser>();
            renderers = GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();

            var count = renderers.Length;
            originalColors = new Color[count];
            originalCutoffs = new float[count];
            for (var i = 0; i < count; i++)
            {
                var material = renderers[i].sharedMaterial;
                if (!material) continue;
                originalColors[i] = material.color;
                if (material.IsKeywordEnabled(AlphaTestKeyword))
                    originalCutoffs[i] = material.GetFloat(CutoffId);
            }
        }

        private void OnEnable()
        {
            cracklePhase = Random.value;
            ResetColors();
        }

        private void OnDisable() => ResetColors();

        public void ApplyPresentation(bool visible) => enabled = visible;

        internal static float RangeAlpha(Laser laser, AnimationCurve fadeCurve) =>
            Mathf.Lerp(1f, AlphaAtRangeEnd, fadeCurve.Evaluate(Mathf.Clamp01(laser.DistanceTraveled / laser.MaxDistance)));

        private void Update()
        {
            var alphaFactor = RangeAlpha(laser, fadeCurve);
            block.SetFloat(PhaseId, cracklePhase);
            var tint = laser.HasBanked ? bankedTint : laser.Tint ?? Color.white;
            for (var i = 0; i < renderers.Length; i++)
            {
                var color = originalColors[i] * tint;
                color.a *= alphaFactor;
                block.SetColor(BaseColorId, color);
                block.SetColor(ColorId, color);
                // A fixed cutoff would clip the whole faded bolt; scaling it keeps the clipped silhouette.
                block.SetFloat(CutoffId, originalCutoffs[i] * tint.a * alphaFactor);
                renderers[i].SetPropertyBlock(block);
            }
        }

        private void ResetColors()
        {
            foreach (var renderer in renderers)
                renderer.SetPropertyBlock(null);
        }
    }
}
