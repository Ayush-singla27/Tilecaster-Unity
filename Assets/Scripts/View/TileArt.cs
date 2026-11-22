using System.Collections.Generic;
using UnityEngine;

namespace Mahjong
{
    /// <summary>
    /// Draws every tile face procedurally (original art, no external assets).
    /// Texture coordinates below are top-left based; Painter flips them for Unity.
    /// </summary>
    public static class TileArt
    {
        public const int W = 128, H = 160, Side = 10;
        public const int FaceW = W - Side, FaceH = H - Side;
        public const float PPU = 100f;
        public const float FaceWorldW = FaceW / PPU, FaceWorldH = FaceH / PPU;

        static Sprite[] faces;
        static Sprite traySlot, star, rounded;

        static readonly Color Ivory = new Color(0.99f, 0.97f, 0.90f);
        static readonly Color Edge = new Color(0.50f, 0.40f, 0.28f);
        static readonly Color SideLight = new Color(0.80f, 0.68f, 0.48f);
        static readonly Color SideDark = new Color(0.60f, 0.47f, 0.31f);
        static readonly Color Blue = new Color(0.15f, 0.36f, 0.74f);
        static readonly Color Green = new Color(0.13f, 0.55f, 0.30f);
        static readonly Color DarkGreen = new Color(0.07f, 0.36f, 0.18f);
        static readonly Color Red = new Color(0.82f, 0.18f, 0.16f);
        static readonly Color Ink = new Color(0.12f, 0.14f, 0.22f);

        public static Sprite Face(int kind)
        {
            if (faces == null)
            {
                faces = new Sprite[TileKinds.Count];
                for (int k = 0; k < TileKinds.Count; k++) faces[k] = MakeTile(k);
            }
            return faces[kind];
        }

        // ---------- tile ----------
        static Sprite MakeTile(int kind)
        {
            var p = new Painter(W, H);
            p.RoundRect(Side, Side, W - 1, H - 1, 14, SideDark);
            p.RoundRect(Side / 2f, Side / 2f, W - 1 - Side / 2f, H - 1 - Side / 2f, 14, SideLight);
            p.RoundRect(0, 0, FaceW - 1, FaceH - 1, 14, Edge);
            p.RoundRect(2.5f, 2.5f, FaceW - 3.5f, FaceH - 3.5f, 12, Ivory);

            Suit suit = TileKinds.SuitOf(kind);
            int rank = TileKinds.RankOf(kind);
            switch (suit)
            {
                case Suit.Dots: Pips(p, rank, Blue, DrawDot); Corner(p, rank, Blue); break;
                case Suit.Bamboo: Pips(p, rank, Green, DrawStick); Corner(p, rank, DarkGreen); break;
                case Suit.Stars: Pips(p, rank, Red, DrawDiamond); Corner(p, rank, Red); break;
                case Suit.Wind: p.Glyph("ESWN"[rank], (FaceW - 50) / 2f, (FaceH - 70) / 2f, 10, Ink); break;
                case Suit.Dragon: Dragon(p, rank); break;
            }
            var tex = p.ToTexture();
            return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2((FaceW / 2f) / W, (H - FaceH / 2f) / H), PPU);
        }

        delegate void PipDrawer(Painter p, float x, float y, float r, Color c);

        static readonly Dictionary<int, (int col, int row)[]> PipSets = new Dictionary<int, (int, int)[]>
        {
            { 1, new[] { (1, 1) } },
            { 2, new[] { (1, 0), (1, 2) } },
            { 3, new[] { (0, 0), (1, 1), (2, 2) } },
            { 4, new[] { (0, 0), (2, 0), (0, 2), (2, 2) } },
            { 5, new[] { (0, 0), (2, 0), (1, 1), (0, 2), (2, 2) } },
            { 6, new[] { (0, 0), (2, 0), (0, 1), (2, 1), (0, 2), (2, 2) } },
            { 7, new[] { (0, 0), (2, 0), (0, 1), (1, 1), (2, 1), (0, 2), (2, 2) } },
            { 8, new[] { (0, 0), (2, 0), (0, 1), (2, 1), (0, 2), (2, 2), (0, 3), (2, 3) } },
            { 9, new[] { (0, 0), (1, 0), (2, 0), (0, 1), (1, 1), (2, 1), (0, 2), (1, 2), (2, 2) } },
        };

        static void Pips(Painter p, int rank, Color c, PipDrawer draw)
        {
            if (rank == 1) { draw(p, FaceW / 2f + 2, FaceH / 2f + 4, 30, c); return; }
            bool fourRows = rank == 8;
            foreach (var (col, row) in PipSets[rank])
            {
                float x = 30 + col * 31;
                float y = fourRows ? 32 + row * 29 : 36 + row * 40;
                draw(p, x, y, fourRows ? 11 : 13, c);
            }
        }

        static void DrawDot(Painter p, float x, float y, float r, Color c)
        {
            p.Circle(x, y, r, c);
            p.Circle(x, y, r * 0.62f, Ivory);
            p.Circle(x, y, r * 0.34f, c);
        }

        static void DrawStick(Painter p, float x, float y, float r, Color c)
        {
            float hw = r * 0.42f, hh = r * 1.15f;
            p.RoundRect(x - hw, y - hh, x + hw, y + hh, hw, c);
            p.Rect(x - hw, y - 1.2f, x + hw, y + 1.2f, DarkGreen);
            p.Rect(x - 1, y - hh + 3, x + 1, y + hh - 3, new Color(1, 1, 1, 0.35f));
        }

        static void DrawDiamond(Painter p, float x, float y, float r, Color c)
        {
            p.Polygon(new[] { new Vector2(x, y - r * 1.1f), new Vector2(x + r * 0.85f, y), new Vector2(x, y + r * 1.1f), new Vector2(x - r * 0.85f, y) }, c);
            float s = r * 0.45f;
            p.Polygon(new[] { new Vector2(x, y - s * 1.1f), new Vector2(x + s * 0.85f, y), new Vector2(x, y + s * 1.1f), new Vector2(x - s * 0.85f, y) }, Ivory);
        }

        static void Corner(Painter p, int rank, Color c) => p.Glyph((char)('0' + rank), 6, 5, 2, c);

        static void Dragon(Painter p, int rank)
        {
            float cx = FaceW / 2f, cy = FaceH / 2f;
            switch (rank)
            {
                case 0: // Red: concentric rings
                    p.Circle(cx, cy, 36, Red); p.Circle(cx, cy, 26, Ivory); p.Circle(cx, cy, 16, Red); p.Circle(cx, cy, 7, Ivory);
                    break;
                case 1: // Green: leaf
                    p.Polygon(new[] { new Vector2(cx, cy - 46), new Vector2(cx + 30, cy - 6), new Vector2(cx + 14, cy + 34), new Vector2(cx - 14, cy + 34), new Vector2(cx - 30, cy - 6) }, Green);
                    p.Rect(cx - 2, cy - 34, cx + 2, cy + 46, DarkGreen);
                    break;
                default: // White: blue frame
                    p.RoundRect(cx - 38, cy - 50, cx + 38, cy + 50, 8, Blue);
                    p.RoundRect(cx - 28, cy - 40, cx + 28, cy + 40, 4, Ivory);
                    p.RoundRect(cx - 18, cy - 30, cx + 18, cy + 30, 3, Blue);
                    p.RoundRect(cx - 12, cy - 24, cx + 12, cy + 24, 2, Ivory);
                    break;
            }
        }

        // ---------- other sprites ----------
        public static Sprite TraySlot()
        {
            if (traySlot != null) return traySlot;
            var p = new Painter(W, H);
            p.RoundRect(0, 0, FaceW - 1, FaceH - 1, 14, new Color(1, 1, 1, 0.55f));
            p.RoundRect(4, 4, FaceW - 5, FaceH - 5, 11, new Color(0, 0, 0, 0.25f));
            traySlot = Sprite.Create(p.ToTexture(), new Rect(0, 0, W, H), new Vector2((FaceW / 2f) / W, (H - FaceH / 2f) / H), PPU);
            return traySlot;
        }

        public static Sprite Star()
        {
            if (star != null) return star;
            var p = new Painter(64, 64);
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = -Mathf.PI / 2 + i * Mathf.PI / 5;
                float r = i % 2 == 0 ? 30 : 12.5f;
                pts[i] = new Vector2(32 + Mathf.Cos(a) * r, 33 + Mathf.Sin(a) * r);
            }
            p.Polygon(pts, Color.white);
            star = Sprite.Create(p.ToTexture(), new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100);
            return star;
        }

        /// <summary>White rounded rectangle, 9-sliced, for UI buttons and panels.</summary>
        public static Sprite Rounded()
        {
            if (rounded != null) return rounded;
            var p = new Painter(64, 64);
            p.RoundRect(0, 0, 63, 63, 22, Color.white);
            rounded = Sprite.Create(p.ToTexture(), new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(24, 24, 24, 24));
            return rounded;
        }

        // ---------- abilities ----------
        public static readonly Color[] AbilityColors =
        {
            new Color(0.93f, 0.33f, 0.22f),   // Bomb
            new Color(0.56f, 0.38f, 0.92f),   // Seeker
            new Color(0.98f, 0.68f, 0.10f),   // Wild
            new Color(0.10f, 0.66f, 0.78f),   // Sweep
        };
        static Sprite[] icons;
        static Sprite powerRing, fxRing;

        /// <summary>Round badge icon for an ability (used on power tiles and buttons).</summary>
        public static Sprite AbilityIcon(Ability a)
        {
            if (icons == null) icons = new Sprite[GameState.AbilityCount];
            int i = (int)a;
            if (icons[i] != null) return icons[i];
            var p = new Painter(96, 96);
            Color c = AbilityColors[i];
            p.Circle(48, 48, 46, Color.white);
            p.Circle(48, 48, 41, c);
            Color w = Color.white;
            switch (a)
            {
                case Ability.Bomb:
                    p.Circle(44, 54, 21, w);
                    p.Polygon(new[] { new Vector2(52, 36), new Vector2(60, 22), new Vector2(66, 26), new Vector2(58, 40) }, w);
                    p.Circle(66, 20, 7, new Color(1f, 0.85f, 0.2f));
                    p.Circle(37, 47, 5, new Color(1, 1, 1, 0.0f));
                    break;
                case Ability.Seeker:
                    p.Circle(42, 42, 20, w);
                    p.Circle(42, 42, 12, c);
                    p.Polygon(new[] { new Vector2(54, 58), new Vector2(60, 52), new Vector2(76, 68), new Vector2(70, 74) }, w);
                    break;
                case Ability.Wild:
                {
                    var pts = new Vector2[10];
                    for (int k = 0; k < 10; k++)
                    {
                        float ang = -Mathf.PI / 2 + k * Mathf.PI / 5;
                        float r = k % 2 == 0 ? 32 : 13;
                        pts[k] = new Vector2(48 + Mathf.Cos(ang) * r, 51 + Mathf.Sin(ang) * r);
                    }
                    p.Polygon(pts, w);
                    break;
                }
                case Ability.Sweep:
                    p.Polygon(new[] { new Vector2(54, 14), new Vector2(28, 52), new Vector2(45, 52), new Vector2(38, 82), new Vector2(68, 40), new Vector2(51, 40), new Vector2(60, 14) }, w);
                    break;
            }
            icons[i] = Sprite.Create(p.ToTexture(), new Rect(0, 0, 96, 96), new Vector2(0.5f, 0.5f), 170);
            return icons[i];
        }

        /// <summary>White outline the size of a tile face; tinted with the ability colour on power tiles.</summary>
        public static Sprite PowerRing()
        {
            if (powerRing != null) return powerRing;
            var p = new Painter(W, H);
            p.RoundRectOutline(0, 0, FaceW - 1, FaceH - 1, 14, 7, Color.white);
            powerRing = Sprite.Create(p.ToTexture(), new Rect(0, 0, W, H), new Vector2((FaceW / 2f) / W, (H - FaceH / 2f) / H), PPU);
            return powerRing;
        }

        /// <summary>Soft white ring used for blast / pulse effects.</summary>
        public static Sprite FxRing()
        {
            if (fxRing != null) return fxRing;
            var p = new Painter(128, 128);
            p.RoundRectOutline(4, 4, 123, 123, 60, 10, Color.white);
            fxRing = Sprite.Create(p.ToTexture(), new Rect(0, 0, 128, 128), new Vector2(0.5f, 0.5f), 100);
            return fxRing;
        }

        // ---------- tiny software painter ----------
        class Painter
        {
            readonly int w, h;
            readonly Color[] px;
            public Painter(int w, int h) { this.w = w; this.h = h; px = new Color[w * h]; }

            void Blend(int x, int y, Color c, float a)
            {
                if (x < 0 || y < 0 || x >= w || y >= h || a <= 0) return;
                int i = (h - 1 - y) * w + x;
                a *= c.a;
                Color d = px[i];
                float outA = a + d.a * (1 - a);
                if (outA <= 0) return;
                px[i] = new Color((c.r * a + d.r * d.a * (1 - a)) / outA, (c.g * a + d.g * d.a * (1 - a)) / outA, (c.b * a + d.b * d.a * (1 - a)) / outA, outA);
            }

            public void Rect(float x0, float y0, float x1, float y1, Color c)
            {
                for (int y = Mathf.FloorToInt(y0); y <= Mathf.CeilToInt(y1); y++)
                for (int x = Mathf.FloorToInt(x0); x <= Mathf.CeilToInt(x1); x++)
                {
                    float cov = Mathf.Clamp01(Mathf.Min(x + 1 - x0, x1 + 1 - x, 1)) * Mathf.Clamp01(Mathf.Min(y + 1 - y0, y1 + 1 - y, 1));
                    Blend(x, y, c, cov);
                }
            }

            public void RoundRect(float x0, float y0, float x1, float y1, float r, Color c)
            {
                for (int y = Mathf.FloorToInt(y0); y <= Mathf.CeilToInt(y1); y++)
                for (int x = Mathf.FloorToInt(x0); x <= Mathf.CeilToInt(x1); x++)
                {
                    float px0 = x + 0.5f, py0 = y + 0.5f;
                    float qx = Mathf.Max(x0 + r - px0, 0, px0 - (x1 + 1 - r));
                    float qy = Mathf.Max(y0 + r - py0, 0, py0 - (y1 + 1 - r));
                    float dist = Mathf.Sqrt(qx * qx + qy * qy) - r;
                    float edge = Mathf.Min(px0 - x0, x1 + 1 - px0, py0 - y0, y1 + 1 - py0);
                    float cov = Mathf.Clamp01(0.5f - dist) * Mathf.Clamp01(edge + 0.5f);
                    Blend(x, y, c, cov);
                }
            }

            public void RoundRectOutline(float x0, float y0, float x1, float y1, float r, float thickness, Color c)
            {
                for (int y = Mathf.FloorToInt(y0); y <= Mathf.CeilToInt(y1); y++)
                for (int x = Mathf.FloorToInt(x0); x <= Mathf.CeilToInt(x1); x++)
                {
                    float px0 = x + 0.5f, py0 = y + 0.5f;
                    float qx = Mathf.Max(x0 + r - px0, 0, px0 - (x1 + 1 - r));
                    float qy = Mathf.Max(y0 + r - py0, 0, py0 - (y1 + 1 - r));
                    float outside = Mathf.Sqrt(qx * qx + qy * qy) - r;
                    float edge = Mathf.Min(px0 - x0, x1 + 1 - px0, py0 - y0, y1 + 1 - py0);
                    float d = Mathf.Max(outside, -Mathf.Min(edge, r));
                    if (qx > 0 || qy > 0) d = outside; else d = -edge;
                    float cov = Mathf.Clamp01(0.5f - d) * Mathf.Clamp01(d + thickness + 0.5f);
                    Blend(x, y, c, cov);
                }
            }

            public void Circle(float cx, float cy, float r, Color c)
            {
                for (int y = Mathf.FloorToInt(cy - r - 1); y <= Mathf.CeilToInt(cy + r + 1); y++)
                for (int x = Mathf.FloorToInt(cx - r - 1); x <= Mathf.CeilToInt(cx + r + 1); x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                    Blend(x, y, c, Mathf.Clamp01(r - d + 0.5f));
                }
            }

            public void Polygon(Vector2[] pts, Color c)
            {
                float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                foreach (var v in pts) { minX = Mathf.Min(minX, v.x); minY = Mathf.Min(minY, v.y); maxX = Mathf.Max(maxX, v.x); maxY = Mathf.Max(maxY, v.y); }
                for (int y = Mathf.FloorToInt(minY); y <= Mathf.CeilToInt(maxY); y++)
                for (int x = Mathf.FloorToInt(minX); x <= Mathf.CeilToInt(maxX); x++)
                {
                    int hits = 0;
                    for (int s = 0; s < 4; s++)
                        if (Inside(pts, x + 0.25f + (s % 2) * 0.5f, y + 0.25f + (s / 2) * 0.5f)) hits++;
                    Blend(x, y, c, hits / 4f);
                }
            }

            static bool Inside(Vector2[] poly, float x, float y)
            {
                bool inside = false;
                for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                {
                    if ((poly[i].y > y) != (poly[j].y > y) &&
                        x < (poly[j].x - poly[i].x) * (y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                        inside = !inside;
                }
                return inside;
            }

            public void Glyph(char ch, float x, float y, float scale, Color c)
            {
                if (!Font.TryGetValue(ch, out var rows)) return;
                for (int r = 0; r < 7; r++)
                for (int col = 0; col < 5; col++)
                    if (rows[r][col] == '1')
                        Rect(x + col * scale, y + r * scale, x + (col + 1) * scale - 1, y + (r + 1) * scale - 1, c);
            }

            public Texture2D ToTexture()
            {
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                tex.SetPixels(px);
                tex.Apply(false, true);
                return tex;
            }
        }

        static readonly Dictionary<char, string[]> Font = new Dictionary<char, string[]>
        {
            { '1', new[] { "00100", "01100", "00100", "00100", "00100", "00100", "01110" } },
            { '2', new[] { "01110", "10001", "00001", "00010", "00100", "01000", "11111" } },
            { '3', new[] { "11110", "00001", "00001", "01110", "00001", "00001", "11110" } },
            { '4', new[] { "00010", "00110", "01010", "10010", "11111", "00010", "00010" } },
            { '5', new[] { "11111", "10000", "11110", "00001", "00001", "10001", "01110" } },
            { '6', new[] { "00110", "01000", "10000", "11110", "10001", "10001", "01110" } },
            { '7', new[] { "11111", "00001", "00010", "00100", "01000", "01000", "01000" } },
            { '8', new[] { "01110", "10001", "10001", "01110", "10001", "10001", "01110" } },
            { '9', new[] { "01110", "10001", "10001", "01111", "00001", "00010", "01100" } },
            { 'E', new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" } },
            { 'S', new[] { "01111", "10000", "10000", "01110", "00001", "00001", "11110" } },
            { 'W', new[] { "10001", "10001", "10001", "10101", "10101", "11011", "10001" } },
            { 'N', new[] { "10001", "11001", "10101", "10011", "10001", "10001", "10001" } },
        };
    }
}
