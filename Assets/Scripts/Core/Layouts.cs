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
            { "arch", () => FromRows("arch", (0, 0, 0, "XXXXXXXX|XX....XX|XX....XX|XX....XX|XX....XX"), (1, 2, 0, "XXXXXX"), (1, 0, 2, "X......X|X......X|X......X"), (2, 4, 0, "XXXX")) },
            { "cross", () => FromRows("cross", (0, 0, 0, "..XXXX..|..XXXX..|XXXXXXXX|XXXXXXXX|..XXXX..|..XXXX.."), (1, 4, 4, "XX|XX"), (1, 0, 4, "X......X|X......X"), (2, 4, 4, "XX")) },
            { "hourglass", () => FromRows("hourglass", (0, 0, 0, "XXXXXXXX|.XXXXXX.|..XXXX..|...XX...|..XXXX..|.XXXXXX.|XXXXXXXX"), (1, 2, 1, "XXXXXX|.XXXX.|......|......|......|.XXXX.|XXXXXX")) },
            { "lantern", () => FromRows("lantern", (0, 0, 0, "..XXXX..|.XXXXXX.|XXXXXXXX|XXXXXXXX|XXXXXXXX|.XXXXXX.|..XXXX.."), (1, 2, 2, ".XXXX.|XXXXXX|XXXXXX|XXXXXX|.XXXX."), (2, 4, 4, ".XX.|XXXX|.XX.")) },
            { "towers", () => FromRows("towers", (0, 0, 0, "XX.XX.XX|XX.XX.XX|XX.XX.XX|XX.XX.XX"), (1, 0, 0, "XX.XX.XX|XX.XX.XX|XX.XX.XX"), (2, 0, 0, "XX....XX|XX....XX"), (2, 6, 0, "XX|XX"), (3, 0, 0, "XX....XX")) },
            { "butterfly", () => FromRows("butterfly", (0, 0, 0, "XX....XX|XXX..XXX|XXXXXXXX|XXX..XXX|XX....XX"), (1, 1, 1, "X.....X|XX...XX|X.....X"), (1, 6, 3, "XX|XX")) },
            { "rings", () => FromRows("rings", (0, 0, 0, "XXXXXXXX|X......X|X.XXXX.X|X.XXXX.X|X......X|XXXXXXXX"), (1, 0, 0, "XXXXXXXX"), (1, 0, 10, "XXXXXXXX"), (1, 5, 5, "XXX"), (2, 7, 5, "X"), (2, 0, 0, "X......X")) },
            { "pagoda", () => FromRows("pagoda", (0, 0, 0, "XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX"), (1, 1, 1, "XXXXXXX|.......|XXXXXXX|.......|"), (2, 2, 2, "XXXXXX|......|XXXXXX"), (3, 5, 3, "XX")) },
            { "steps", () => FromRows("steps", (0, 0, 0, "XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX"), (1, 0, 0, "XXXXXX..|XXXXXX..|XXXX....|XXXX....|XX......"), (2, 0, 0, "XXXX|XXXX|XX"), (3, 0, 0, "XX")) },
            { "gate", () => FromRows("gate", (0, 0, 0, "XXX..XXX|XXX..XXX|XXXXXXXX|XXX..XXX|XXX..XXX|XXX..XXX"), (1, 0, 0, "XXX..XXX|XXX..XXX|........|XXX..XXX"), (1, 6, 4, "XX"), (2, 2, 0, "X....X|X....X|......|X....X")) },
            { "flower", () => FromRows("flower", (0, 0, 0, "..XXXX..|.XXXXXX.|XXXXXXXX|XXXXXXXX|.XXXXXX.|..XXXX.."), (1, 5, 3, "XXX|XXX"), (1, 4, 0, "XX"), (1, 4, 10, "XX"), (1, 0, 4, "X|X"), (1, 14, 4, "X|X"), (2, 7, 4, "X|X")) },
            { "dragon", () => FromRows("dragon", (0, 0, 0, "XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX"), (1, 2, 2, "XXXXXX|XXXXXX|XXXXXX|XXXXXX|XXXXXX"), (2, 4, 4, "XXXX|XXXX|XXXX"), (3, 6, 6, "XX"), (3, 5, 7, "")) },
            { "lotus", () => FromRows("lotus", (0, 0, 0, "X..XX..X|XX.XX.XX|XXXXXXXX|.XXXXXX.|..XXXX.."), (1, 2, 3, "XXXXXX|.XXXX."), (2, 4, 3, "XXXX")) },
            { "pinwheel", () => FromRows("pinwheel", (0, 0, 0, "XXX.....|XXX..XXX|..XXXX..|..XXXX..|XXX..XXX|.....XXX"), (1, 4, 4, "XX|XX"), (1, 0, 0, "XX"), (1, 10, 10, "XX")) },
            { "mountain", () => FromRows("mountain", (0, 0, 0, "XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX"), (1, 2, 0, "XXXXXX|XXXXXX|XXXXXX|XXXXXX"), (2, 4, 0, "XXXX|XXXX|XXXX"), (3, 6, 0, "XX|XX")) },
            { "bridge", () => FromRows("bridge", (0, 0, 0, "XX....XX|XX....XX|XXXXXXXX|XXXXXXXX|XX....XX|XX....XX"), (1, 0, 4, "XXXXXXXX|XXXXXXXX"), (2, 2, 5, "XXXXXX"), (1, 0, 0, "XX....XX"), (1, 0, 10, "XX....XX")) },
            { "crown", () => FromRows("crown", (0, 0, 0, "X.X..X.X|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX"), (1, 0, 2, "X.X..X.X|XXXXXXXX|.XXXXXX."), (2, 0, 2, "X.X..X.X"), (2, 4, 4, "XXXX")) },
            { "fan", () => FromRows("fan", (0, 0, 0, "XXXXXXXX|XXXXXXXX|.XXXXXX.|..XXXX..|...XX..."), (1, 1, 1, "XXXXXXX|.XXXXX.|..XXX.."), (2, 4, 2, "XXXX"), (3, 7, 2, "X")) },
            { "waves", () => FromRows("waves", (0, 0, 0, "XX..XX..|XXXXXXXX|..XX..XX|XXXXXXXX|XX..XX..|XXXXXXXX"), (1, 0, 2, "XXXXXXXX"), (1, 0, 6, "XXXXXXXX"), (1, 0, 10, "XXXXXXXX"), (2, 2, 6, "XXXXXX")) },
            { "temple", () => FromRows("temple", (0, 0, 0, "XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX"), (1, 1, 1, "XXXXXXX|XXXXXXX|XXXXXXX|XXXXXXX"), (2, 2, 2, "XXXXXX|XXXXXX|XXXXXX"), (3, 3, 3, "XXXXX|XXXXX"), (4, 6, 4, "XX")) },
            { "xcross", () => FromRows("xcross", (0, 0, 0, "XX....XX|.XX..XX.|..XXXX..|..XXXX..|.XX..XX.|XX....XX"), (1, 4, 4, "XX|XX"), (1, 0, 0, "XX....XX"), (1, 0, 10, "XX....XX"), (2, 5, 5, "XX")) },
            { "citadel", () => FromRows("citadel", (0, 0, 0, "XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX"), (1, 2, 2, "XXXXXX|XXXXXX|XXXXXX|XXXXXX|XXXXXX"), (2, 4, 4, "XXXX|XXXX|XXXX"), (3, 4, 4, "XXXX|XXXX|XXXX"), (4, 6, 6, "XX")) },
            { "twinpeaks", () => FromRows("twinpeaks", (0, 0, 0, "XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX"), (1, 0, 2, "XXX..XXX|XXX..XXX|XXX..XXX|XXX..XXX"), (2, 0, 4, "XX....XX|XX....XX"), (3, 1, 5, "X.....X")) },
            { "ziggurat", () => FromRows("ziggurat", (0, 0, 0, "XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX"), (1, 1, 1, "XXXXXXX|XXXXXXX|XXXXXXX|XXXXXXX|XXXXXXX"), (2, 2, 2, "XXXXXX|XXXXXX|XXXXXX|XXXXXX"), (3, 3, 3, "XXXXX|XXXXX|XXXXX"), (4, 4, 4, "XXXX|XXXX")) },
            { "wall", () => FromRows("wall", (0, 0, 0, "XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX"), (1, 0, 0, "XXXXXXXX|........|XXXXXXXX|........|XXXXXXXX|........|XXXXXXXX"), (2, 0, 0, "XXXXXXXX|........|........|........|........|........|XXXXXXXX")) },
            { "cathedral", () => FromRows("cathedral", (0, 0, 0, "XXXXXXXX|XXXXXXXX|XX.XX.XX|XXXXXXXX|XXXXXXXX|XX.XX.XX|XXXXXXXX"), (1, 1, 0, "XXXXXXX|.......|XXXXXXX|.......|XXXXXXX|.......|XXXXXXX"), (2, 2, 0, "XXXXXX|......|XXXXXX|......|XXXXXX|......|XXXXXX"), (3, 4, 4, "XXXX")) },
            { "phoenix", () => FromRows("phoenix", (0, 0, 0, "X..XX..X|XX.XX.XX|XXXXXXXX|XXXXXXXX|XXXXXXXX|.XXXXXX.|..X..X.."), (1, 0, 2, "X......X|XX....XX|XXXXXXXX|XXXXXXXX|.XXXXXX."), (2, 2, 6, "XXXXXX|.XXXX."), (3, 4, 6, "XXXX|.XX.")) },
            { "labyrinth", () => FromRows("labyrinth", (0, 0, 0, "XXXXXXXX|X......X|X.XXXX.X|X.X..X.X|X.XXXX.X|X......X|XXXXXXXX"), (1, 0, 0, "XXXXXXXX|X......X|X......X|X......X|X......X|X......X|XXXXXXXX"), (1, 4, 4, "XXXX|X..X|XXXX"), (2, 0, 0, "XXXXXXXX|........|........|........|........|........|XXXXXXXX"), (3, 0, 0, "X......X")) },
            { "monolith", () => FromRows("monolith", (0, 0, 0, "XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX"), (1, 0, 0, "XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX"), (2, 2, 2, "XXXXXX|XXXXXX|XXXXXX|XXXXXX"), (3, 6, 4, "XX|XX")) },
        };

        /// <summary>Builds a layout from text grids: each (z, dx, dy, rows) layer uses 'X' per tile, rows split by '|'; dx/dy in half-tiles.</summary>
        static Layout FromRows(string id, params (int z, int dx, int dy, string rows)[] layers)
        {
            var l = new Layout(id);
            foreach (var layer in layers)
            {
                var rows = layer.rows.Split('|');
                for (int r = 0; r < rows.Length; r++)
                    for (int c = 0; c < rows[r].Length; c++)
                        if (rows[r][c] == 'X') l.Slots.Add(new Slot(layer.dx + c * 2, layer.dy + r * 2, layer.z));
            }
            return l;
        }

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
