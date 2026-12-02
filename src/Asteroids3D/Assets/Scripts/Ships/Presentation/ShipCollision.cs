using UnityEngine;

namespace Ships.Presentation
{
    public readonly struct ShipCollision
    {
        public readonly Vector3 Point;
        public readonly float Energy;

        public ShipCollision(Vector3 point, float energy)
        {
            Point = point;
            Energy = energy;
        }
    }
}
