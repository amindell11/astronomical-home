using System;
using System.Linq;
using NUnit.Framework;
using Substrate.Sectors.Elements.Waves;

namespace Tests.EditMode.Sectors
{
    [TestFixture, Category("Sectors")]
    public class RecipeDeckEditModeTests
    {
        [TestCase(1)]
        [TestCase(3)]
        public void PassesContainEveryRecipeWithoutRepeats(int recipes)
        {
            var deck = new RecipeDeck(recipes, new Random(13).Next);
            var last = -1;
            for (var pass = 0; pass < 20; pass++)
            {
                var cards = new int[recipes];
                for (var i = 0; i < cards.Length; i++)
                {
                    cards[i] = deck.Deal();
                    if (recipes > 1) Assert.AreNotEqual(last, cards[i]);
                    last = cards[i];
                }
                CollectionAssert.AreEquivalent(Enumerable.Range(0, recipes), cards);
            }
        }
    }
}
