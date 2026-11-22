namespace Mahjong
{
    public enum Suit { Dots, Bamboo, Stars, Wind, Dragon }

    /// <summary>34 tile kinds: Dots 1-9, Bamboo 1-9, Stars 1-9, 4 Winds (E,S,W,N), 3 Dragons (Red, Green, White).</summary>
    public static class TileKinds
    {
        public const int Count = 34;

        public static Suit SuitOf(int k)
        {
            if (k < 9) return Suit.Dots;
            if (k < 18) return Suit.Bamboo;
            if (k < 27) return Suit.Stars;
            if (k < 31) return Suit.Wind;
            return Suit.Dragon;
        }

        /// <summary>1..9 for numbered suits, 0..3 for winds, 0..2 for dragons.</summary>
        public static int RankOf(int k)
        {
            if (k < 27) return k % 9 + 1;
            if (k < 31) return k - 27;
            return k - 31;
        }
    }
}
