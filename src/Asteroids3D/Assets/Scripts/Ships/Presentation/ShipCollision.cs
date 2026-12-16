using UnityEngine;

namespace Ships.Presentation
{
    public readonly struct ShipCollision
    {
        public readonly Vector3 Point;
        public readonly float Energy;
        public readonly bool IsScrape;

        public ShipCollision(Vector3 point, float energy, bool isScrape = false)
        {
            Point = point;
            Energy = energy;
            IsScrape = isScrape;
        }
    }
}
