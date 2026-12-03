using System;
using Substrate.Sectors;
using Substrate.Services.Locales;
using Substrate.Sessions;
using UnityEngine;

namespace Game.Preview.Fixtures
{
    /// <summary>A sector prefab flown under the fixture's own locale; its encounter settings are the prefab's own.</summary>
    [Serializable]
    public sealed class PreviewFixture
    {
        [Tooltip("The sector prefab this fixture flies, with the faction, world look and encounter settings it holds. " +
                 "A fixture that needs other waves, caps or station counts flies a preview prefab overriding them.")]
        public Sector layout;

        [Tooltip("The sky this fixture shows; any sky, even one no run sector lists.")]
        public LocaleSky locale;

        public DealtSector Resolve(int position)
        {
            if (!layout)
                throw new InvalidOperationException("A preview fixture names no layout.");
            if (!locale)
                throw new InvalidOperationException($"The {layout.name} fixture names no locale.");
            return SectorRun.Stage(layout, position, locale);
        }
    }
}
