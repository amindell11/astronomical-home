using System;
using Substrate.Presentation;
using UnityEngine;

namespace Combat.Projectiles.Visual
{
    [RequireComponent(typeof(Laser))]
    public sealed class ScatterFlakVisual : MonoBehaviour, IPresentationPart
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int PhaseId = Shader.PropertyToID("_Phase");

        private static int nextVariant;

        [Tooltip("Transform spun about a randomized axis while the chunk is in flight. The jagged mesh sits on this pivot; the spin is tumble, not travel. Unassigned, the visual refuses to start.")]
        [SerializeField] private Transform chunkPivot;

        [Tooltip("Mesh filter whose shared mesh is swapped to the next chunk variant each time the pellet leaves the pool. Unassigned, the visual refuses to start.")]
        [SerializeField] private MeshFilter chunkMeshFilter;

        [Tooltip("The jagged chunk meshes, in cycle order. Each pellet that leaves the pool takes the next one, so an eight-pellet volley spreads evenly across the shapes. Empty, or an empty slot, and the visual refuses to start.")]
        [SerializeField] private Mesh[] chunkVariants;

        [Tooltip("Boiling wake quad whose colour and fade this visual drives. Its material tint is multiplied by the shot's tint, then faded along the range. Unassigned, the visual refuses to start.")]
        [SerializeField] private Renderer streakRenderer;

        [Tooltip("Slowest tumble of the chunk, in degrees per second. 320 is a brisk roll. Raising it makes the slowest pellets spin faster; lowering it toward 0 lets a pellet nearly hold its pose. A sensible range is 0 to 720, and this stays at or below the max.")]
        [SerializeField] private float tumbleSpeedMin = 320f;

        [Tooltip("Fastest tumble of the chunk, in degrees per second. 680 is a hard tumble. Raising it makes the fastest pellets spin faster; lowering it toward the minimum makes a volley tumble more alike. A sensible range is 0 to 1440.")]
        [SerializeField] private float tumbleSpeedMax = 680f;

        [Tooltip("Half-range of random visual-only offset along the shot axis, in world units. 0.34 breaks an eight-pellet volley out of a flat wall without changing hit detection. Raising it spreads the cloud deeper; 0 lines every chunk up evenly. Sensible range is 0 to 0.75.")]
        [SerializeField, Min(0f)] private float visualStaggerAlongShot = 0.34f;

        [Tooltip("Half-range of random visual-only sideways jitter across the shot, in world units. 0.06 breaks uniform fan spacing without drifting off the collider. Sensible range is 0 to 0.2.")]
        [SerializeField, Min(0f)] private float visualJitterAcrossShot = 0.06f;

        [Tooltip("Smallest random scale multiplier applied to the 3D chunk on launch. 0.85 lets some pieces read as smaller splinters. Sensible range is 0.5 to 1.2, staying at or below the max.")]
        [SerializeField, Min(0.1f)] private float chunkScaleMin = 0.85f;

        [Tooltip("Largest random scale multiplier applied to the 3D chunk on launch. 1.22 makes standout jagged shards pop in the cloud. Sensible range is 0.8 to 1.6.")]
        [SerializeField, Min(0.1f)] private float chunkScaleMax = 1.22f;

        [Tooltip("Shortest random length multiplier applied to the wake streak about its collar. 0.65 keeps some wakes stubby so neighbouring streaks vary. Sensible range is 0.4 to 1.2, staying at or below the max.")]
        [SerializeField, Min(0.1f)] private float streakLengthScaleMin = 0.65f;

        [Tooltip("Longest random length multiplier applied to the wake streak about its collar. 1.3 stretches standout wakes while keeping their collars behind the chunk. Sensible range is 0.8 to 1.8.")]
        [SerializeField, Min(0.1f)] private float streakLengthScaleMax = 1.3f;

        [Tooltip("Narrowest random width multiplier applied to the wake streak. 0.62 slims wakes so adjacent streaks do not fuse into a bright wall. Sensible range is 0.4 to 1.2, staying at or below the max.")]
        [SerializeField, Min(0.1f)] private float streakWidthScaleMin = 0.62f;

        [Tooltip("Widest random width multiplier applied to the wake streak. 1 keeps the authored width as the upper bound. Sensible range is 0.6 to 1.4.")]
        [SerializeField, Min(0.1f)] private float streakWidthScaleMax = 1f;

        [Tooltip("Dimmest random brightness multiplier applied to a wake streak's RGB tint. 0.78 varies glow heat across pellets. Sensible range is 0.5 to 1.1, staying at or below the max.")]
        [SerializeField, Min(0.1f)] private float streakBrightnessMin = 0.78f;

        [Tooltip("Brightest random brightness multiplier applied to a wake streak's RGB tint. 1.08 gives hotter pellets a subtle flare. Sensible range is 0.8 to 1.4.")]
        [SerializeField, Min(0.1f)] private float streakBrightnessMax = 1.08f;

        [Tooltip("Vertical UV coordinate of the streak collar (0 bottom, 1 top), written by the scattergun VFX baker so random streak length stays anchored behind the chunk.")]
        [SerializeField, Range(0f, 1f)] private float streakPivotY = 0.9738f;

        [Tooltip("How far the wake streak fades as the pellet crosses its range. The horizontal axis is distance travelled over max range, 0 at the muzzle and 1 at the end. The vertical axis is fade amount: 0 keeps full opacity, 1 fades it to 40 percent, which is as dim as a shot gets before it despawns. The default stays solid until about 65 percent of the range, then fades. Raising a key fades the streak sooner; lowering it keeps the streak brighter for longer.")]
        [SerializeField] private AnimationCurve fadeCurve = new(
            new Keyframe(0f, 0f),
            new Keyframe(0.65f, 0f),
            new Keyframe(1f, 1f));

        private Laser laser;
        private MaterialPropertyBlock block;
        private Color streakColor = Color.white;
        private Vector3 baseChunkPosition;
        private Vector3 baseChunkScale;
        private Vector3 baseStreakPosition;
        private Vector3 baseStreakScale;
        private float phase;
        private float streakBrightness = 1f;
        private Vector3 tumbleAxis = Vector3.up;
        private float tumbleSpeed;

        private void Awake()
        {
            if (!chunkPivot)
                throw new InvalidOperationException("A scatter flak visual needs its chunk pivot.");
            if (!chunkMeshFilter)
                throw new InvalidOperationException("A scatter flak visual needs its chunk mesh filter.");
            if (!streakRenderer)
                throw new InvalidOperationException("A scatter flak visual needs its streak renderer.");
            if (chunkVariants == null || chunkVariants.Length == 0)
                throw new InvalidOperationException("A scatter flak visual needs its chunk variants.");
            for (var i = 0; i < chunkVariants.Length; i++)
                if (!chunkVariants[i])
                    throw new InvalidOperationException("A scatter flak visual's chunk variants include an empty slot.");

            laser = GetComponent<Laser>();
            block = new MaterialPropertyBlock();
            baseChunkPosition = chunkPivot.localPosition;
            baseChunkScale = chunkPivot.localScale;
            var streakTransform = streakRenderer.transform;
            baseStreakPosition = streakTransform.localPosition;
            baseStreakScale = streakTransform.localScale;
            if (streakRenderer.sharedMaterial && streakRenderer.sharedMaterial.HasProperty(BaseColorId))
                streakColor = streakRenderer.sharedMaterial.GetColor(BaseColorId);
        }

        private void OnEnable()
        {
            chunkMeshFilter.sharedMesh = chunkVariants[nextVariant % chunkVariants.Length];
            nextVariant++;
            phase = UnityEngine.Random.value;
            tumbleAxis = UnityEngine.Random.onUnitSphere;
            tumbleSpeed = UnityEngine.Random.Range(tumbleSpeedMin, tumbleSpeedMax);

            var offset = new Vector3(
                UnityEngine.Random.Range(-visualJitterAcrossShot, visualJitterAcrossShot),
                UnityEngine.Random.Range(-visualStaggerAlongShot, visualStaggerAlongShot),
                0f);
            chunkPivot.localPosition = baseChunkPosition + offset;
            chunkPivot.localRotation = UnityEngine.Random.rotationUniform;
            chunkPivot.localScale = baseChunkScale * UnityEngine.Random.Range(chunkScaleMin, chunkScaleMax);

            var lengthScale = UnityEngine.Random.Range(streakLengthScaleMin, streakLengthScaleMax);
            var widthScale = UnityEngine.Random.Range(streakWidthScaleMin, streakWidthScaleMax);
            var flipX = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            streakBrightness = UnityEngine.Random.Range(streakBrightnessMin, streakBrightnessMax);

            var collarY = baseStreakPosition.y + (streakPivotY - 0.5f) * baseStreakScale.y;
            var scaledHeight = baseStreakScale.y * lengthScale;
            var streakY = collarY - (streakPivotY - 0.5f) * scaledHeight;
            var streakTransform = streakRenderer.transform;
            streakTransform.localPosition = new Vector3(baseStreakPosition.x + offset.x, streakY + offset.y, baseStreakPosition.z);
            streakTransform.localScale = new Vector3(baseStreakScale.x * widthScale * flipX, scaledHeight, baseStreakScale.z);

            laser.ReturnedToPool += HandleReturn;
            ApplyStreakFade();
        }

        private void OnDisable()
        {
            laser.ReturnedToPool -= HandleReturn;
            ResetVisuals();
        }

        public void ApplyPresentation(bool visible) => enabled = visible;

        private void Update()
        {
            chunkPivot.localRotation = Quaternion.AngleAxis(tumbleSpeed * Time.deltaTime, tumbleAxis) * chunkPivot.localRotation;
            ApplyStreakFade();
        }

        private void ApplyStreakFade()
        {
            var maxDistance = laser.MaxDistance;
            if (maxDistance <= 0f) return;
            var normalized = Mathf.Clamp01(laser.DistanceTraveled / maxDistance);
            var alphaFactor = Mathf.Lerp(1f, LaserVisual.AlphaAtRangeEnd, fadeCurve.Evaluate(normalized));
            block.SetFloat(PhaseId, phase);
            var tint = laser.Tint ?? Color.white;
            var color = streakColor * tint;
            color.r *= streakBrightness;
            color.g *= streakBrightness;
            color.b *= streakBrightness;
            color.a *= alphaFactor;
            block.SetColor(BaseColorId, color);
            streakRenderer.SetPropertyBlock(block);
        }

        private void HandleReturn()
        {
            laser.ReturnedToPool -= HandleReturn;
            ResetVisuals();
        }

        private void ResetVisuals()
        {
            chunkPivot.localPosition = baseChunkPosition;
            chunkPivot.localRotation = Quaternion.identity;
            chunkPivot.localScale = baseChunkScale;
            var streakTransform = streakRenderer.transform;
            streakTransform.localPosition = baseStreakPosition;
            streakTransform.localScale = baseStreakScale;
            streakRenderer.SetPropertyBlock(null);
        }
    }
}
