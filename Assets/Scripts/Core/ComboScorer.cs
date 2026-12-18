namespace Mahjong
{
    /// <summary>
    /// Demo slice of the Balatro-style roguelike mode: a Chips x Mult scoring layer built
    /// on top of the existing match/ability flow. Lives alongside the Par/Star system,
    /// does not replace it — Classic Mode is untouched by this class's existence.
    /// See claude/tilecaster-roguelike-design.md in the project docs for the full design.
    /// </summary>
    public class ComboScorer
    {
        public long Score;
        public float Mult = 1f;
        public int Streak;

        /// <summary>Chips for one tile kind: rank-based for numbered suits, flat for honors.</summary>
        public static int ChipsFor(int kind)
        {
            Suit s = TileKinds.SuitOf(kind);
            int rank = TileKinds.RankOf(kind);
            switch (s)
            {
                case Suit.Dots:
                case Suit.Bamboo:
                case Suit.Stars:
                    return rank * 2;
                case Suit.Wind:
                    return 15;
                default: // Dragon
                    return 25;
            }
        }

        /// <summary>A manual player match (the core tap-tap mechanic). Grows the streak and mult.</summary>
        public void OnManualMatch(int kindA, int kindB)
        {
            Streak++;
            Mult = 1f + 0.5f * (Streak - 1); // 1, 1.5, 2, 2.5 ...
            int chips = ChipsFor(kindA) + ChipsFor(kindB);
            Score += (long)(chips * Mult);
        }

        /// <summary>An ability clear (Bomb/Seeker/Wild/Sweep). Scores at the current mult, doesn't grow the streak.</summary>
        public void OnAbilityMatch(System.Collections.Generic.List<int> kinds)
        {
            int chips = 0;
            foreach (int k in kinds) chips += ChipsFor(k);
            Score += (long)(chips * Mult);
        }

        /// <summary>Hint and Shuffle break the streak back to x1 \u2014 the Balatro-style tension lever.</summary>
        public void BreakStreak()
        {
            Streak = 0;
            Mult = 1f;
        }

        public void Reset()
        {
            Score = 0; Mult = 1f; Streak = 0;
        }
    }
}
