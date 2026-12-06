using System;
using NUnit.Framework;
using Substrate.Sectors.Elements.Waves;

namespace Tests.EditMode.Sectors
{
    [TestFixture, Category("Sectors")]
    public class RecipeDeckEditModeTests
    {
        [Test]
        public void PassesContainEveryRecipeWithoutRepeats()
        {
            var deck = new RecipeDeck(3, new Random(13).Next);
            var last = -1;
            for (var pass = 0; pass < 20; pass++)
            {
                var cards = new int[3];
                for (var i = 0; i < cards.Length; i++)
                {
                    cards[i] = deck.Deal();
                    Assert.AreNotEqual(last, cards[i]);
                    last = cards[i];
                }
                CollectionAssert.AreEquivalent(new[] { 0, 1, 2 }, cards);
            }
        }

        [Test]
        public void SingleRecipeAlwaysDealsZero()
        {
            var deck = new RecipeDeck(1, new Random(13).Next);
            for (var i = 0; i < 60; i++) Assert.AreEqual(0, deck.Deal());
        }

        [Test]
        public void EmptyDeckThrows() => Assert.Throws<ArgumentOutOfRangeException>(() => new RecipeDeck(0, _ => 0));
    }
}
