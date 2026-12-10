using System.Collections.Generic;
using UnityEngine;

namespace Ships.Keystones.Kits
{
    public sealed class AfterburnerRibbonWake
    {
        public readonly struct Node
        {
            public readonly Vector2 Position;
            public readonly float LaidAt;
            public readonly int Stroke;

            public Node(Vector2 position, float laidAt, int stroke)
            {
                Position = position;
                LaidAt = laidAt;
                Stroke = stroke;
            }
        }

        private readonly List<Node> nodes = new();
        public IReadOnlyList<Node> Nodes => nodes;

        public void Clear() => nodes.Clear();

        public void Prune(float oldest)
        {
            var expired = 0;
            while (expired < nodes.Count && nodes[expired].LaidAt <= oldest) expired++;
            if (expired > 0) nodes.RemoveRange(0, expired);
        }

        public void Record(Vector2 position, float clock, int stroke, float spacing)
        {
            if (nodes.Count > 0)
            {
                var last = nodes[nodes.Count - 1];
                if (last.Stroke == stroke && (last.Position - position).sqrMagnitude < spacing * spacing) return;
            }
            nodes.Add(new Node(position, clock, stroke));
        }

        public bool TryBounds(float halfWidth, out Vector2 centre, out float radius)
        {
            centre = default;
            radius = 0f;
            if (nodes.Count == 0) return false;
            var min = nodes[0].Position;
            var max = min;
            foreach (var node in nodes)
            {
                min = Vector2.Min(min, node.Position);
                max = Vector2.Max(max, node.Position);
            }
            centre = (min + max) * 0.5f;
            radius = (max - centre).magnitude + halfWidth;
            return true;
        }

        public bool Contains(Vector2 point, float halfWidth)
        {
            var squaredWidth = halfWidth * halfWidth;
            for (var i = 0; i < nodes.Count; i++)
            {
                var at = nodes[i].Position;
                if ((point - at).sqrMagnitude <= squaredWidth) return true;
                if (i == 0 || nodes[i - 1].Stroke != nodes[i].Stroke) continue;
                var from = nodes[i - 1].Position;
                var segment = at - from;
                var fraction = Mathf.Clamp01(Vector2.Dot(point - from, segment) / segment.sqrMagnitude);
                if ((point - (from + segment * fraction)).sqrMagnitude <= squaredWidth) return true;
            }
            return false;
        }
    }
}
