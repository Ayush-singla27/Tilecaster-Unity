using System;
using System.Collections.Generic;

namespace Mahjong
{
    /// <summary>A tile position in half-tile units (x right, y down) and layer z.</summary>
    [Serializable]
    public struct Slot
    {
        public int x, y, z;
        public Slot(int x, int y, int z) { this.x = x; this.y = y; this.z = z; }
    }

    public class Layout
    {
        public string Id;
        public readonly List<Slot> Slots = new List<Slot>();
        public Layout(string id) { Id = id; }
    }

    public static class LayoutLibrary
    {
        static readonly Dictionary<string, Func<Layout>> Builders = new Dictionary<string, Func<Layout>>
        {
            { "starter", Starter }, { "wide", Wide }, { "pyramid2", Pyramid2 }, { "twins", Twins },
            { "diamond", Diamond }, { "pyramid3", Pyramid3 }, { "turtle", Turtle }, { "fortress", Fortress },
        };

        public static Layout Get(string id) => Builders[id]();

        static void Rect(Layout l, int z, int cols, int rows, int x0, int y0)
        {
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                    l.Slots.Add(new Slot(x0 + c * 2, y0 + r * 2, z));
        }

        static void Row(Layout l, int z, int count, int x0, int y)
        {
            for (int c = 0; c < count; c++) l.Slots.Add(new Slot(x0 + c * 2, y, z));
        }

        static Layout Starter() { var l = new Layout("starter"); Rect(l, 0, 4, 3, 0, 0); return l; }          // 12
        static Layout Wide() { var l = new Layout("wide"); Rect(l, 0, 6, 4, 0, 0); return l; }                // 24

        static Layout Pyramid2()                                                                                // 32
        {
            var l = new Layout("pyramid2");
            Rect(l, 0, 6, 4, 0, 0);
            Rect(l, 1, 4, 2, 2, 2);
            return l;
        }

        static Layout Twins()                                                                                   // 38
        {
            var l = new Layout("twins");
            Rect(l, 0, 3, 4, 0, 0);
            Rect(l, 0, 3, 4, 8, 0);
            l.Slots.Add(new Slot(6, 2, 0));
            l.Slots.Add(new Slot(6, 4, 0));
            Rect(l, 1, 2, 3, 1, 1);
            Rect(l, 1, 2, 3, 9, 1);
            return l;
        }

        static Layout Diamond()                                                                                 // 52
        {
            var l = new Layout("diamond");
            int[] w0 = { 2, 4, 6, 8, 6, 4, 2 };
            for (int r = 0; r < w0.Length; r++) Row(l, 0, w0[r], 8 - w0[r], r * 2);
            int[] w1 = { 2, 4, 6, 4, 2 };
            for (int r = 0; r < w1.Length; r++) Row(l, 1, w1[r], 8 - w1[r], 2 + r * 2);
            Row(l, 2, 2, 6, 5);
            return l;
        }

        static Layout Pyramid3()                                                                                // 56
        {
            var l = new Layout("pyramid3");
            Rect(l, 0, 6, 6, 0, 0);
            Rect(l, 1, 4, 4, 2, 2);
            Rect(l, 2, 2, 2, 4, 4);
            return l;
        }

        static Layout Turtle()                                                                                  // 52
        {
            var l = new Layout("turtle");
            Rect(l, 0, 8, 4, 2, 0);
            l.Slots.Add(new Slot(0, 3, 0));
            l.Slots.Add(new Slot(18, 3, 0));
            Rect(l, 1, 6, 2, 4, 2);
            Row(l, 2, 4, 6, 3);
            Row(l, 3, 2, 8, 3);
            return l;
        }

        static Layout Fortress()                                                                                // 82
        {
            var l = new Layout("fortress");
            Rect(l, 0, 8, 6, 0, 0);
            Rect(l, 1, 6, 4, 2, 2);
            Rect(l, 2, 4, 2, 4, 4);
            Row(l, 3, 2, 6, 5);
            return l;
        }
    }
}
