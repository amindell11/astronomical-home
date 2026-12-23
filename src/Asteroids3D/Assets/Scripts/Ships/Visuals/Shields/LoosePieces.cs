using UnityEngine;

namespace Ships.Visuals.Shields
{
    /// <summary>
    /// Pieces that have left the shield belong to the world. Each is drawn where it was let go, moved on by the
    /// share of the ship's speed it kept, however the ship flies or turns afterwards. A frame takes a piece's
    /// place in shield units at the moment it was let go to its place in the shield as it is now; a held
    /// piece's frame is the identity, so it follows the ship.
    /// </summary>
    public sealed class LoosePieces
    {
        private const float Life = 1.2f;
        private const float Held = -1f;
        private static readonly Matrix4x4 FromUnits = Matrix4x4.Scale(new Vector3(1f, 1f, -1f) * ShieldCut.UnitsPerPixel);
        private static readonly Matrix4x4 ToUnits = FromUnits.inverse;

        private readonly Matrix4x4[] released;
        private readonly Vector3[] carried;
        private readonly float[] since;
        private int loose;
        private bool changed;

        public Matrix4x4[] Frames { get; }

        public LoosePieces(int pieces)
        {
            released = new Matrix4x4[pieces];
            carried = new Vector3[pieces];
            since = new float[pieces];
            Frames = new Matrix4x4[pieces];
            for (var i = 0; i < pieces; i++)
            {
                since[i] = Held;
                Frames[i] = Matrix4x4.identity;
            }
            changed = true;
        }

        public void LetGo(int piece, Transform shield, Vector3 velocity)
        {
            if (since[piece] < 0f) loose++;
            released[piece] = shield.localToWorldMatrix * FromUnits;
            carried[piece] = velocity;
            since[piece] = 0f;
        }

        public void Hold(int piece)
        {
            if (since[piece] >= 0f) loose--;
            since[piece] = Held;
            Frames[piece] = Matrix4x4.identity;
            changed = true;
        }

        public void HoldAll()
        {
            for (var i = 0; i < since.Length; i++) Hold(i);
        }

        /// <summary>Places the loose pieces against the shield as it is now; false when no frame has changed.</summary>
        public bool Place(Transform shield)
        {
            var moved = changed;
            changed = false;
            if (loose == 0) return moved;
            var toShield = ToUnits * shield.worldToLocalMatrix;
            for (var i = 0; i < since.Length; i++)
            {
                if (since[i] < 0f) continue;
                Frames[i] = toShield * Matrix4x4.Translate(carried[i] * since[i]) * released[i];
                moved = true;
            }
            return moved;
        }

        public void Age(float step)
        {
            if (loose == 0) return;
            for (var i = 0; i < since.Length; i++)
            {
                if (since[i] < 0f) continue;
                since[i] += step;
                // Every piece has faded out by now.
                if (since[i] > Life) Hold(i);
            }
        }
    }
}
