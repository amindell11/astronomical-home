using System;
using UnityEngine;

namespace Substrate.Services.Objectives
{
    /// <summary>An unused find on the minimap, held by the module that owns it until Close().</summary>
    public sealed class FindMarker
    {
        private readonly Action<FindMarker> close;

        public Transform Target { get; }
        public Sprite Icon { get; }
        public Color Colour { get; }

        public FindOffer Offer { get; }

        /// <summary>True while the player should go get it now.</summary>
        public bool Wanted { get; set; }

        /// <summary>Share of the find's open time left, 1 down to 0; null while no closing time is known.</summary>
        public float? Fill { get; set; }

        internal FindMarker(Transform target, Sprite icon, Color colour, FindOffer offer, Action<FindMarker> close)
        {
            Target = target;
            Icon = icon;
            Colour = colour;
            Offer = offer;
            this.close = close;
        }

        public void Close() => close(this);
    }
}
