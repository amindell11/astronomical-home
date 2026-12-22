using System;
using Ships.Command;
using UnityEngine;

namespace Ships.Visuals
{
    [CreateAssetMenu(fileName = "EngineFlameFeel", menuName = "Game/Ships/Engine Flame Feel")]
    public sealed class EngineFlameFeel : ScriptableObject
    {
        [Tooltip("The engine flame material every main flame draws with.")]
        [SerializeField] private Material material;

        [Tooltip("Drawings in the baked sheet.")]
        [SerializeField] private int frames = 8;

        [Tooltip("Width of one sheet cell over its length.")]
        [SerializeField] private float cellAspect = 0.4f;

        [Tooltip("How often each flame picks a new drawing.")]
        [SerializeField] private float framesPerSecond = 12f;

        [Tooltip("Seconds for the flame to grow from nothing to full.")]
        [SerializeField] private float igniteTime = 0.11f;

        [Tooltip("Seconds for the flame to shrink from full to nothing.")]
        [SerializeField] private float cutoffTime = 0.29f;

        [Tooltip("Length of the idle flame while not thrusting, as a fraction of full.")]
        [SerializeField, Range(0f, 1f)] private float pilotLength = 0.2f;

        [Header("Posture")]
        [Tooltip("Minimum plume length during Pressing, Committing and Last Stand, as a fraction of full length from 0 to 1. Raise it to keep the cue larger while coasting or strafing.")]
        [SerializeField, Range(0f, 1f)] private float attackingMinimumLength = 0.7f;

        [Tooltip("Pressing plume length as a multiple of the normal length at the same thrust. Use 1 for normal length. Higher values make the plume longer.")]
        [SerializeField, Min(1f)] private float pressingLengthScale = 1.6f;

        [Tooltip("How far the Pressing plume shifts from the livery colour to white. 0 keeps the livery colour and 1 reaches white.")]
        [SerializeField, Range(0f, 1f)] private float pressingWhiteMix = 0.6f;

        [Tooltip("Committing plume length as a multiple of the normal length at the same thrust. Use 1 for normal length. Higher values make the plume longer.")]
        [SerializeField, Min(1f)] private float committingLengthScale = 2.2f;

        [Tooltip("How far the Committing plume shifts from the livery colour to white. 0 keeps the livery colour and 1 reaches white.")]
        [SerializeField, Range(0f, 1f)] private float committingWhiteMix = 0.85f;

        [Tooltip("Spent plume length as a fraction of the normal length at the same thrust. 0 hides it and 1 keeps the normal length. Raise it for a longer plume.")]
        [SerializeField, Range(0f, 1f)] private float spentLengthScale = 0.3f;

        [Tooltip("Spent plume brightness as a fraction of the livery colour's. 0 leaves only the pale core lit and 1 keeps full brightness. Raise it for a brighter plume.")]
        [SerializeField, Range(0f, 1f)] private float spentBrightness = 0.35f;

        [Tooltip("Last Stand plume length as a multiple of the normal length at the same thrust. Use 1 for normal length. Higher values make the plume longer.")]
        [SerializeField, Min(1f)] private float lastStandLengthScale = 1.8f;

        [Tooltip("The Last Stand plume mixes toward this RGB colour. Each channel runs from 0 to 1. Raise a channel to add more of that primary colour.")]
        [SerializeField] private Color lastStandTint = new(1f, 0.18f, 0.08f);

        [Tooltip("How far the Last Stand plume shifts toward its tint. 0 keeps the livery colour and 1 reaches the full tint.")]
        [SerializeField, Range(0f, 1f)] private float lastStandTintMix = 0.8f;

        [Tooltip("Dimmest point of the Last Stand pulse, as a fraction of full colour brightness. 0 leaves only the pale core lit. Lower values deepen the dips.")]
        [SerializeField, Range(0f, 1f)] private float lastStandPulseFloor = 0.65f;

        [Tooltip("Brightest point of the Last Stand pulse, as a fraction of full colour brightness. 0 leaves only the pale core lit. Raise it for brighter flashes.")]
        [SerializeField, Range(0f, 1f)] private float lastStandPulsePeak = 1f;

        [Tooltip("Last Stand brightness pulses per second. 0 holds peak brightness. Higher values make the pulse faster.")]
        [SerializeField, Min(0f)] private float lastStandPulseHz = 5f;

        [Tooltip("Withdrawing plume length as a fraction of the normal length at the same thrust. 0 hides it and 1 keeps the normal length. Raise it for a longer plume.")]
        [SerializeField, Range(0f, 1f)] private float withdrawingLengthScale = 0.6f;

        [Tooltip("Withdrawing plume brightness as a fraction of the livery colour's. 0 leaves only the pale core lit and 1 keeps full brightness. Raise it for a brighter plume.")]
        [SerializeField, Range(0f, 1f)] private float withdrawingBrightness = 0.45f;

        [Tooltip("Peak length of the flare on entering Pressing, Committing or Last Stand, as a multiple of full thrust length. 1 is full length. Higher values make the entry flare longer.")]
        [SerializeField, Min(1f)] private float entryFlareLength = 2.4f;

        [Tooltip("Seconds for the entry flare to ease back to the posture's plume. 0 skips the flare. Higher values make it linger.")]
        [SerializeField, Min(0f)] private float entryFlareTime = 0.45f;

        [Tooltip("Seconds to blend plume colour when the posture changes. 0 switches immediately. Higher values make the shift more gradual.")]
        [SerializeField, Min(0f)] private float colourBlendTime = 0.15f;

        public Material Material => material;
        public int Frames => frames;
        public float CellAspect => cellAspect;
        public float FramesPerSecond => framesPerSecond;
        public float IgniteTime => igniteTime;
        public float CutoffTime => cutoffTime;
        public float PilotLength => pilotLength;
        public float EntryFlareLength => entryFlareLength;
        public float EntryFlareTime => entryFlareTime;
        public float ColourBlendTime => colourBlendTime;

        internal PostureLook Look(Posture posture) => posture switch
        {
            Posture.Steady => new(1f),
            Posture.Pressing => new(pressingLengthScale, attackingMinimumLength,
                tint: Color.white, tintMix: pressingWhiteMix, flares: true),
            Posture.Committing => new(committingLengthScale, attackingMinimumLength,
                tint: Color.white, tintMix: committingWhiteMix, flares: true),
            Posture.Spent => new(spentLengthScale, brightness: spentBrightness),
            Posture.LastStand => new(lastStandLengthScale, attackingMinimumLength,
                tint: lastStandTint, tintMix: lastStandTintMix, brightness: lastStandPulsePeak,
                pulseFloor: lastStandPulseFloor, pulseHz: lastStandPulseHz, flares: true),
            Posture.Withdrawing => new(withdrawingLengthScale, brightness: withdrawingBrightness),
            _ => throw new ArgumentOutOfRangeException(nameof(posture), posture, "No engine plume for this posture."),
        };

        internal readonly struct PostureLook
        {
            public readonly float LengthScale;
            public readonly float MinimumLength;
            public readonly Color Tint;
            public readonly float TintMix;
            public readonly float Brightness;
            public readonly float PulseFloor;
            public readonly float PulseHz;
            public readonly bool Flares;

            public PostureLook(float lengthScale, float minimumLength = 0f, Color tint = default, float tintMix = 0f,
                float brightness = 1f, float pulseFloor = 0f, float pulseHz = 0f, bool flares = false)
            {
                LengthScale = lengthScale;
                MinimumLength = minimumLength;
                Tint = tint;
                TintMix = tintMix;
                Brightness = brightness;
                PulseFloor = pulseFloor;
                PulseHz = pulseHz;
                Flares = flares;
            }
        }
    }
}
