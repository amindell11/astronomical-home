using System;
using UnityEngine;
using UnityEngine.UI;

namespace UI.Hangar.Hardware
{
    internal sealed class HangarPowerUp : IDisposable
    {
        private const float Duration = 6f;
        private static readonly int EyeId = Shader.PropertyToID("_WakeEye");
        private static readonly int LensId = Shader.PropertyToID("_WakeLens");
        private static readonly int LeftOverheadId = Shader.PropertyToID("_WakeOverheadLeft");
        private static readonly int RightOverheadId = Shader.PropertyToID("_WakeOverheadRight");
        private readonly Transform camera;
        private readonly Vector3 restPosition;
        private readonly Quaternion restRotation;
        private readonly RawImage composite;
        private readonly Material restMaterial;
        private readonly Material wakeMaterial;

        internal float Elapsed { get; private set; }
        internal bool Complete => Elapsed >= Duration;
        private float CueTime => Mathf.Max(0f, (Elapsed - .72f) * .697f);
        private float Settle => Rise(Elapsed, 5.45f, Duration);
        internal float Ambient => Mathf.Lerp(.18f + .20f * Rise(CueTime, .05f, .33f) +
            .47f * Rise(CueTime, .36f, 1.18f), 1f, Settle);
        internal float Instrument => Rise(CueTime, .24f, 1.12f);
        internal float LeftAge => CueTime - 1.32f;
        internal float RightAge => CueTime - 1.73f;
        internal float Lens => Mathf.Lerp(.34f * Pulse(CueTime, .61f, .11f) + .15f * Rise(CueTime, .49f, .81f) +
            .85f * Rise(CueTime, 1.99f, 2.43f) + .44f * Pulse(CueTime, 2.39f, .125f), 1f, Settle);
        internal bool ProjectorIgnited => CueTime >= 2.04f;
        internal float BeamLength => Mathf.Lerp(.03f, 1f, Rise(CueTime, 2.03f, 2.44f));
        internal float Beam => Rise(CueTime, 2.04f, 2.44f) * (1f + .22f * Pulse(CueTime, 2.47f, .19f));
        internal float Scan => Mathf.Clamp01((CueTime - 2.35f) / 1.09f);
        internal float ScanStrength => 1f - Rise(CueTime, 3.40f, 3.68f);
        internal float Launch => Rise(Elapsed, 5.58f, Duration);

        internal HangarPowerUp(Transform camera, RawImage composite)
        {
            this.camera = camera;
            restPosition = camera.localPosition;
            restRotation = camera.localRotation;
            this.composite = composite;
            restMaterial = composite.material;
            wakeMaterial = new Material(restMaterial) { name = "Hangar Wake-up" };
            wakeMaterial.SetVector(EyeId, new Vector4(0f, 0f, 1f, 1f));
            composite.material = wakeMaterial;
        }

        internal void Advance(float deltaTime) => Elapsed = Mathf.Min(Elapsed + deltaTime, Duration);

        internal float Overhead(int index)
        {
            var delay = index * .12f;
            return Rise(CueTime, 2.48f + delay, 2.90f + delay) *
                (1f + .85f * Pulse(CueTime, 2.78f + delay, .12f));
        }

        internal float Status(int index, float idle)
        {
            var start = .10f + .104f * (index % 3) + (index >= 3 ? .41f : 0f);
            var firstLight = Rise(CueTime, start, start + .044f) *
                (1f + .24f * Pulse(CueTime, start + .07f, .064f));
            return Mathf.Lerp(firstLight, idle, Rise(CueTime, 1.7f, 2.5f));
        }

        internal float Arrow(int side) => Rise(CueTime, .71f + .29f * side, 1.21f + .29f * side);

        internal void RestorePose() => camera.SetLocalPositionAndRotation(restPosition, restRotation);

        internal void ApplyPose()
        {
            var seconds = Elapsed;
            var lift = Rise(seconds, .23f, 2.15f);
            var outside = Rise(seconds, .93f, 2.77f) * (1f - Rise(seconds, 2.96f, 4.48f));
            var hull = Rise(seconds, 4.96f, 6.39f);
            var inhale = Mathf.Sin(seconds * 1.36f - 1.3f) + .17f * Mathf.Sin(2.67f * seconds + 1.1f);
            var sway = Mathf.Sin(.88f * seconds - .57f);
            var rest = 1f - lift;
            var weight = 1f - Settle;
            var head = Quaternion.Euler(
                (3f * rest - .91f * outside + .25f * hull - .062f * inhale) * weight,
                (-.49f * rest + .93f * outside - .57f * hull + .063f * sway) * weight,
                (-.34f * rest - .074f * hull + .018f * sway) * weight);
            var pivot = new Vector3(0f, 1.65f, 1.53f);
            var shift = new Vector3(-.115f * rest + .026f * sway, -.19f * rest + .024f * inhale, .025f * inhale);
            camera.SetLocalPositionAndRotation(
                restPosition + restRotation * (head * pivot - pivot + shift * weight) + Vector3.back * (.24f * weight),
                restRotation * head);
        }

        internal void ApplyComposite(Camera view, Vector3 lensPosition, HangarGlow[] overheads)
        {
            var wake = Rise(Elapsed, .06f, 1.46f);
            var blur = 1f - Rise(Elapsed, .28f, 1.77f) + .035f * Pulse(Elapsed, 1.44f, .14f);
            wakeMaterial.SetVector(EyeId, new Vector4(Elapsed, wake, blur, 1f - Settle));
            var flash = Mathf.Exp(-Mathf.Abs(CueTime - 2.41f) * 10f) +
                .10f * Mathf.Exp(-Mathf.Abs(CueTime - .62f) * 13f);
            var lens = view.WorldToViewportPoint(lensPosition);
            wakeMaterial.SetVector(LensId, new Vector4(lens.x, lens.y, Lens, flash));
            for (var i = 0; i < overheads.Length; i++)
            {
                var lamp = view.WorldToViewportPoint(overheads[i].card.transform.position);
                wakeMaterial.SetVector(i == 0 ? LeftOverheadId : RightOverheadId,
                    new Vector4(lamp.x, lamp.y, Overhead(i), i == 0 ? .13f : -.13f));
            }
        }

        public void Dispose()
        {
            if (camera) RestorePose();
            if (composite) composite.material = restMaterial;
            UnityEngine.Object.Destroy(wakeMaterial);
        }

        private static float Rise(float time, float start, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, time));

        private static float Pulse(float time, float center, float width)
        {
            var offset = (time - center) / width;
            return Mathf.Exp(-offset * offset);
        }
    }
}
