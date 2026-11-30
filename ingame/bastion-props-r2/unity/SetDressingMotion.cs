using System;
using Substrate.Sectors.Elements.Stations.Visual;
using UnityEngine;

namespace Substrate.Sectors.Elements.SetDressing.Visual
{
    /// <summary>
    /// Visual-only idle motion of a set-dressing prop: the model floats about the pose it was placed at, and
    /// its loose parts (cloth, cables, ropes, chains, hung lanterns) sway. Each loose part is skinned to a run
    /// of bones ordered from its fixed end to its free end; moving them in turn sends a wave down the part.
    /// Seeded from the placed position, so two props never move in step and gameplay's random stream is untouched.
    /// </summary>
    public sealed class SetDressingMotion : MonoBehaviour
    {
        [Serializable]
        private struct LoosePart
        {
            [Tooltip("Sway bones of one loose part, ordered from the end fixed to the body to the free end.")]
            public Transform[] bones;

            [Tooltip("Length of the part from its fixed end to its farthest point, in units. Longer parts swing farther, up to the profile's cap.")]
            public float reach;
        }

        [Tooltip("The prop family's float and sway knobs.")]
        [SerializeField] private SetDressingMotionFeelProfile feel;

        [Tooltip("The model under this object that floats. Its placed pose is the centre it wanders about.")]
        [SerializeField] private Transform model;

        [Tooltip("Parts that sway. Leave empty for a prop that is all rigid.")]
        [SerializeField] private LoosePart[] looseParts;

        private Vector3 restPosition;
        private Quaternion restRotation;
        private Vector3[][] boneRest;
        private float seed;

        private void Awake()
        {
            if (!feel)
                throw new InvalidOperationException($"SetDressingMotion on '{name}' needs its feel profile.");
            if (!model)
                throw new InvalidOperationException($"SetDressingMotion on '{name}' needs its model.");

            restPosition = model.localPosition;
            restRotation = model.localRotation;
            boneRest = new Vector3[looseParts.Length][];
            for (var i = 0; i < looseParts.Length; i++)
            {
                var bones = looseParts[i].bones;
                boneRest[i] = new Vector3[bones.Length];
                for (var j = 0; j < bones.Length; j++)
                {
                    if (!bones[j])
                        throw new InvalidOperationException($"SetDressingMotion on '{name}' is missing a sway bone.");
                    boneRest[i][j] = bones[j].localPosition;
                }
            }
        }

        private void OnEnable()
        {
            seed = PlacedHash.Unit(transform.position, new Vector3(12.9898f, 78.233f, 37.719f)) * 1000f;
        }

        private void Update()
        {
            var t = seed + Time.time / feel.driftSeconds;
            model.localPosition = restPosition + feel.driftUnits * Wander(t, 0f);
            model.localRotation = restRotation * Quaternion.Euler(feel.driftDegrees * Wander(t, 50f));

            var swing = Time.time / feel.swaySeconds;
            for (var i = 0; i < looseParts.Length; i++)
            {
                var bones = looseParts[i].bones;
                var amplitude = Mathf.Min(feel.swayMaxUnits, feel.swayFraction * looseParts[i].reach);
                for (var j = 0; j < bones.Length; j++)
                {
                    var along = (j + 1f) / bones.Length;
                    var phase = 2f * Mathf.PI * (swing - feel.swayLag * along) + seed + i * 2.4f;
                    // Three unequal rates so the free end traces a slow loop instead of a line.
                    var offset = new Vector3(Mathf.Sin(phase), Mathf.Sin(phase * .73f + 1.3f), Mathf.Sin(phase * .57f + 2.9f));
                    bones[j].localPosition = boneRest[i][j] + amplitude * along * offset;
                }
            }
        }

        private static Vector3 Wander(float t, float lane) => new(
            Mathf.PerlinNoise(t, lane) * 2f - 1f,
            Mathf.PerlinNoise(t, lane + 17f) * 2f - 1f,
            Mathf.PerlinNoise(t, lane + 31f) * 2f - 1f);
    }
}
