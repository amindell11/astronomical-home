using System;

namespace Substrate.Sectors.Elements.Waves
{
    internal sealed class RecipeDeck
    {
        private readonly int[] cards;
        private readonly Func<int, int> next;
        private int index;
        private int last = -1;

        internal RecipeDeck(int count, Func<int, int> next)
        {
            if (count < 1) throw new ArgumentOutOfRangeException(nameof(count));
            cards = new int[count];
            this.next = next;
            index = count;
        }

        internal int Deal()
        {
            if (index == cards.Length)
            {
                for (var i = 0; i < cards.Length; i++) cards[i] = i;
                for (var i = cards.Length - 1; i > 0; i--)
                {
                    var j = next(i + 1);
                    (cards[i], cards[j]) = (cards[j], cards[i]);
                }
                if (cards.Length > 1 && cards[0] == last)
                {
                    var j = 1 + next(cards.Length - 1);
                    (cards[0], cards[j]) = (cards[j], cards[0]);
                }
                index = 0;
            }
            return last = cards[index++];
        }
    }
}
