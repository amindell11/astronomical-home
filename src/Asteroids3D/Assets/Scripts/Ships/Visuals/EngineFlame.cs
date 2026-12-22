using System;
using Ships.Command;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ships.Visuals
{
    public sealed class EngineFlame : MonoBehaviour
    {
        private static readonly int FrameId = Shader.PropertyToID("_Frame");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static Mesh unitQuad;

        [SerializeField] private EngineFlameFeel feel;

        [Tooltip("Length of a full flame's sheet cell, in this nozzle's local units.")]
        [SerializeField] private float length;

        private MeshRenderer sheet;
        private Transform sheetTransform;
        private MaterialPropertyBlock block;
        private float current;
        private float frameTime;
        private int frame;
        // Its own generator, so drawing flames never shifts gameplay's shared Random state.
        private System.Random random;

        private Posture lastPosture;
        private float postureSeconds = float.PositiveInfinity;
        private Color blendFrom;
        private Color drawnColour;

        public Color Colour { get; set; }

        private void Awake()
        {
            if (!feel)
                throw new InvalidOperationException($"EngineFlame on '{name}' needs its feel profile.");
            if (!feel.Material)
                throw new InvalidOperationException($"EngineFlame on '{name}' needs its flame material.");
            if (feel.Frames < 1)
                throw new InvalidOperationException($"EngineFlame on '{name}' needs frames of at least 1.");
            if (feel.FramesPerSecond <= 0f)
                throw new InvalidOperationException($"EngineFlame on '{name}' needs a positive framesPerSecond.");
            if (feel.IgniteTime <= 0f)
                throw new InvalidOperationException($"EngineFlame on '{name}' needs a positive igniteTime.");
            if (feel.CutoffTime <= 0f)
                throw new InvalidOperationException($"EngineFlame on '{name}' needs a positive cutoffTime.");
            if (length <= 0f)
                throw new InvalidOperationException($"EngineFlame on '{name}' needs a positive length.");

            block = new MaterialPropertyBlock();
            if (!unitQuad) unitQuad = CreateQuad();

            var quad = new GameObject("Engine flame") { layer = gameObject.layer };
            quad.AddComponent<MeshFilter>().sharedMesh = unitQuad;
            sheet = quad.AddComponent<MeshRenderer>();
            sheet.sharedMaterial = feel.Material;
            sheet.shadowCastingMode = ShadowCastingMode.Off;
            sheet.receiveShadows = false;
            sheet.enabled = false;

            sheetTransform = quad.transform;
            sheetTransform.SetParent(transform, false);

            current = feel.PilotLength;
            random = new System.Random(GetInstanceID());
            frame = random.Next(feel.Frames);
        }

        public void Tick(bool thrusting, float thrustLength, float deltaTime, Posture posture = Posture.Steady)
        {
            if (posture != lastPosture)
            {
                blendFrom = sheet.enabled ? drawnColour : Colour;
                postureSeconds = 0f;
                lastPosture = posture;
            }

            var look = feel.Look(posture);
            // Keystone boost and posture each set their own plume length.
            var normalLength = thrusting ? Mathf.Min(thrustLength, 1f) : feel.PilotLength;
            var target = Mathf.Max(look.MinimumLength, normalLength * look.LengthScale);
            if (thrusting && thrustLength > 1f)
                target = Mathf.Max(target, thrustLength);
            if (current < target)
                current = Mathf.Min(target, current + deltaTime / feel.IgniteTime);
            else
                current = Mathf.Max(target, current - deltaTime / feel.CutoffTime);

            var step = 1f / feel.FramesPerSecond;
            frameTime += deltaTime;
            while (frameTime >= step)
            {
                frameTime -= step;
                frame = random.Next(feel.Frames);
            }

            var drawnScale = Mathf.Max(current, look.MinimumLength);
            if (look.Flares && postureSeconds < feel.EntryFlareTime)
            {
                var flare = Mathf.SmoothStep(feel.EntryFlareLength, drawnScale, postureSeconds / feel.EntryFlareTime);
                drawnScale = Mathf.Max(drawnScale, flare);
            }

            sheet.enabled = true;
            var drawn = length * drawnScale;
            sheetTransform.localScale = new Vector3(length * feel.CellAspect * Mathf.Sqrt(drawnScale), drawn, 1f);
            // The nozzle sits on the sheet's top edge.
            sheetTransform.localPosition = new Vector3(0f, -drawn / 2f, 0f);
            block.SetFloat(FrameId, frame);
            drawnColour = PostureColour(in look);
            block.SetColor(BaseColorId, drawnColour);
            sheet.SetPropertyBlock(block);
            postureSeconds += deltaTime;
        }

        private Color PostureColour(in EngineFlameFeel.PostureLook look)
        {
            var colour = look.TintMix > 0f ? Color.Lerp(Colour, look.Tint, look.TintMix) : Colour;
            var brightness = look.Brightness;
            if (look.PulseHz > 0f)
            {
                var wave = 0.5f + 0.5f * Mathf.Cos(postureSeconds * look.PulseHz * (2f * Mathf.PI));
                brightness = Mathf.Lerp(look.PulseFloor, look.Brightness, wave);
            }

            var target = new Color(colour.r * brightness, colour.g * brightness, colour.b * brightness, Colour.a);
            return postureSeconds < feel.ColourBlendTime
                ? Color.Lerp(blendFrom, target, postureSeconds / feel.ColourBlendTime)
                : target;
        }

        public static Color ColourOf(Material flame)
        {
            if (!flame.HasProperty(EmissionColorId))
                throw new ArgumentException($"Flame material '{flame.name}' has no emission colour to take the flame's colour from.", nameof(flame));

            var emission = flame.GetColor(EmissionColorId);
            var largest = Mathf.Max(1f, emission.maxColorComponent);
            return new Color(emission.r / largest, emission.g / largest, emission.b / largest);
        }

        private static Mesh CreateQuad()
        {
            var mesh = new Mesh { name = "Engine flame quad" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f),
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
            };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateBounds();
            mesh.hideFlags = HideFlags.HideAndDontSave;
            return mesh;
        }
    }
}
