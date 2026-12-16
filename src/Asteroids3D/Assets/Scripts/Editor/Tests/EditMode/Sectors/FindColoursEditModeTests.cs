using System;
using System.Collections.Generic;
using NUnit.Framework;
using Substrate.Sectors.Elements.Stations;
using UnityEngine;

namespace Tests.EditMode.Sectors
{
    /// <summary>Each station kind has its own find colour.</summary>
    [TestFixture]
    [Category("Sectors")]
    public class FindColoursEditModeTests
    {
        [Test]
        public void EachKind_HasItsOwnColour()
        {
            var colours = new List<Color>();
            foreach (StationKind kind in Enum.GetValues(typeof(StationKind)))
                colours.Add(FindColours.Of(kind));
            CollectionAssert.AllItemsAreUnique(colours);
        }
    }
}
