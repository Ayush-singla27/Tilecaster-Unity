namespace Mahjong
{
    public class LevelConfig
    {
        public int Number;
        public string LayoutId;
        public int Seed;
        public int MoveSlack;                         // move limit = pairs + slack (negative = abilities required)
        public int[] PowerTiles = new int[GameState.AbilityCount];   // glowing tiles per ability (Bomb, Seeker, Wild, Sweep)
        public int[] StartCharges = new int[GameState.AbilityCount];
        public int Shuffles = 1, Undos = 2;
        public string Intro;
    }

    public static class LevelDatabase
    {
        //       #  layout       seed  slack   power tiles (Bomb, Seeker, Wild, Sweep)
        public static readonly LevelConfig[] Levels =
        {
            L(1,  "starter",   101,  2, P(0, 1, 0, 0), intro: "Glowing tiles hold abilities. Clear one to earn it!"),
            L(2,  "wide",      202,  -1, P(1, 1, 0, 0), intro: "Bomb: blasts a 3x3 area and pulls each tile's twin. 1 move!"),
            L(3,  "pyramid2",  303,  -2, P(1, 0, 0, 1), intro: "Sweep: clears every free pair at once, for 1 move."),
            L(4,  "twins",     404,  -2, P(1, 1, 1, 0), intro: "Wild: match any two free tiles, even different ones."),
            L(5,  "diamond",   505,  -5, P(1, 1, 1, 1)),
            L(6,  "pyramid3",  606,  -12, P(2, 1, 0, 1)),
            L(7,  "turtle",    707,  -6, P(1, 2, 1, 1)),
            L(8,  "twins",     808,  -10, P(1, 1, 0, 1), start: P(1, 0, 0, 0)),
            L(9,  "fortress",  909,  -17, P(2, 1, 1, 2)),
            L(10, "turtle",   1010,  -8, P(2, 1, 1, 1)),
        };

        static int[] P(int bomb, int seeker, int wild, int sweep) => new[] { bomb, seeker, wild, sweep };

        static LevelConfig L(int n, string layout, int seed, int slack, int[] power, int[] start = null, int shuffles = 1, int undos = 2, string intro = null) =>
            new LevelConfig
            {
                Number = n, LayoutId = layout, Seed = seed, MoveSlack = slack, PowerTiles = power,
                StartCharges = start ?? P(0, 0, 0, 0), Shuffles = shuffles, Undos = undos, Intro = intro,
            };

        public static int Count => Levels.Length;
        public static LevelConfig Get(int number) => Levels[number - 1];
    }
}
