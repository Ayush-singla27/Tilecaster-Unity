namespace Mahjong
{
    public enum Ability { Hint, Undo, Shuffle, XRay, Lift, Swap, Magnet }

    public class LevelConfig
    {
        public int Number;
        public string LayoutId;
        public int Seed;
        public int MoveSlack;   // move limit = pairs + slack (negative = must use Magnet)
        public int[] Charges;   // starting charges, indexed by Ability
    }

    public static class LevelDatabase
    {
        //                   #   layout      seed slack  Hint Undo Shuf XRay Lift Swap Magnet
        public static readonly LevelConfig[] Levels =
        {
            L(1,  "starter",  101, 3,    3, 1, 1, 1, 1, 1, 1),
            L(2,  "wide",     202, 3,    3, 2, 1, 1, 1, 1, 1),
            L(3,  "pyramid2", 303, 3,    3, 2, 1, 1, 1, 1, 1),
            L(4,  "twins",    404, 2,    2, 2, 1, 2, 1, 1, 1),
            L(5,  "diamond",  505, 2,    2, 2, 1, 2, 1, 1, 1),
            L(6,  "pyramid3", 606, 2,    2, 2, 2, 2, 1, 1, 1),
            L(7,  "turtle",   707, 1,    2, 2, 2, 2, 2, 1, 1),
            L(8,  "twins",    808, 0,    1, 2, 1, 2, 1, 2, 2),
            L(9,  "fortress", 909, 1,    2, 3, 2, 2, 2, 2, 2),
            L(10, "turtle",  1010, -1,   1, 2, 2, 2, 2, 2, 3),
        };

        static LevelConfig L(int n, string layout, int seed, int slack, params int[] charges) =>
            new LevelConfig { Number = n, LayoutId = layout, Seed = seed, MoveSlack = slack, Charges = charges };

        public static int Count => Levels.Length;
        public static LevelConfig Get(int number) => Levels[number - 1];
    }
}
