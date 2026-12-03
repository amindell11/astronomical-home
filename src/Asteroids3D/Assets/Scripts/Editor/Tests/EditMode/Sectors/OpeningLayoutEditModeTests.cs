using NUnit.Framework;
using Substrate.Sectors.Elements.Placement;
using UnityEngine;

namespace Tests.EditMode.Sectors
{
    [TestFixture]
    [Category("Sectors")]
    public class OpeningLayoutEditModeTests
    {
        private static readonly Vector2 Start = new(12f, -7f);

        [Test]
        public void LeadPoint_IsTheLeadDistanceAlongTheStartHeading()
        {
            var opening = new OpeningLayout(Start);
            Assert.AreEqual(Vector2.up, opening.Heading, "The session starts the hero nose along plane +Y.");
            Assert.AreEqual(Start + Vector2.up * OpeningLayout.LeadDistance, opening.Station);
        }
    }
}
