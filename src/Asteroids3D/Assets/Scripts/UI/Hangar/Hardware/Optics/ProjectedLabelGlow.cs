using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UI.Hangar.Hardware.Optics
{
    public sealed class ProjectedLabelGlow : BaseMeshEffect
    {
        private Color glowTint = new(.20f, .70f, 1f, 1f);

        public Color GlowTint
        {
            get => glowTint;
            set
            {
                if (glowTint == value) return;
                glowTint = value;
                if (graphic) graphic.SetVerticesDirty();
            }
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || mesh.currentVertCount == 0) return;
            var glyphs = new List<UIVertex>();
            mesh.GetUIVertexStream(glyphs);

            var samples = new List<UIVertex>(glyphs.Count * 38);
            for (var y = -3; y <= 3; y++)
            for (var x = -3; x <= 3; x++)
            {
                var radiusSquared = x * x + y * y;
                if (radiusSquared > 11) continue;
                var weight = .085f * Mathf.Exp(-radiusSquared / 5f);
                var color = (Color32)new Color(glowTint.r, glowTint.g, glowTint.b, weight);
                var offset = new Vector3(x * 6f, y * 6f, 0f);
                foreach (var glyph in glyphs)
                {
                    var sample = glyph;
                    sample.position += offset;
                    sample.color = color;
                    samples.Add(sample);
                }
            }

            samples.AddRange(glyphs);
            mesh.Clear();
            mesh.AddUIVertexTriangleStream(samples);
        }
    }
}
