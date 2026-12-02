using System;
using Cameras;
using Game.Player;
using Substrate.Sectors.Elements.Hunt;

namespace Game.Tutorial
{
    /// <summary>
    /// Holds the first sector's opening until the player's first movement input: the wide view of a sector
    /// laid out for the guided opening, and, with the tutorial on, the hunt. That input releases both, the
    /// view narrowing back while the player flies; the host releases what is left when the sector ends.
    /// </summary>
    internal sealed class OpeningHold
    {
        private readonly IFlightInput input;
        private readonly ObserverCam observer;
        private readonly SectorHunt hunt;

        public OpeningHold(IFlightInput input, ObserverCam observer, float? wideZoom, SectorHunt hunt)
        {
            this.input = input ?? throw new ArgumentNullException(nameof(input));
            if (wideZoom.HasValue)
            {
                if (!observer) throw new ArgumentNullException(nameof(observer), "A wide opening needs the camera it widens.");
                this.observer = observer;
                observer.SetManualZoom(wideZoom);
            }
            this.hunt = hunt;
            if (hunt) hunt.Hold();
        }

        public bool Holding { get; private set; } = true;

        public void Tick()
        {
            if (Holding && (input.Thrust != 0f || input.Strafe != 0f)) Release();
        }

        public void Release()
        {
            if (!Holding) return;
            Holding = false;
            if (observer) observer.SetManualZoom(null);
            if (hunt) hunt.Resume();
        }
    }
}
