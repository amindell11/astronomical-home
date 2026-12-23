using NUnit.Framework;
using Ships.Visuals.Shields;
using UnityEngine;

namespace Tests.EditMode.Ships.Visuals
{
    [Category("Ships")]
    public sealed class LoosePiecesEditModeTests
    {
        private GameObject shield;

        [TearDown]
        public void TearDown()
        {
            if (shield) Object.DestroyImmediate(shield);
        }

        [Test]
        public void LetGoWithZeroVelocity_StaysPutWhenTheShieldMoves_WhileAHeldPieceFollows()
        {
            shield = new GameObject("Shield");
            shield.transform.SetPositionAndRotation(new Vector3(2f, 3f, 4f), Quaternion.Euler(0f, 0f, 20f));
            var pieces = new LoosePieces(2);
            var point = new Vector3(12f, -5f, 1f);
            var looseBefore = World(shield.transform, pieces.Frames[0], point);
            var heldBefore = World(shield.transform, pieces.Frames[1], point);

            pieces.LetGo(0, shield.transform, Vector3.zero);
            shield.transform.SetPositionAndRotation(new Vector3(-4f, 8f, 1f), Quaternion.Euler(0f, 0f, 110f));
            pieces.Place(shield.transform);

            Assert.That(Vector3.Distance(World(shield.transform, pieces.Frames[0], point), looseBefore), Is.LessThan(1e-4f));
            Assert.That(Vector3.Distance(World(shield.transform, pieces.Frames[1], point), heldBefore), Is.GreaterThan(0.5f));
        }

        private static Vector3 World(Transform shield, Matrix4x4 frame, Vector3 point)
        {
            var units = Matrix4x4.Scale(new Vector3(1f, 1f, -1f) * ShieldCut.UnitsPerPixel);
            return shield.localToWorldMatrix.MultiplyPoint3x4(units.MultiplyPoint3x4(frame.MultiplyPoint3x4(point)));
        }
    }
}
