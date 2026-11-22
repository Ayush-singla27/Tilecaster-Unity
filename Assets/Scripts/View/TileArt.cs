using System.Collections.Generic;
using UnityEngine;

namespace Mahjong
{
    /// <summary>
    /// Loads the rendered Premium-classic art pack (Assets/Resources/Art, produced by ArtSource/render.py)
    /// and the bundled OFL fonts. Tile sprites are 4x-resolution renders at 200 pixels per unit.
    /// </summary>
    public static class TileArt
    {
        public const float PPU = 200f;
        public const float FaceWorldW = 54f * 4f / PPU;   // 1.08 world units
        public const float FaceWorldH = 70f * 4f / PPU;   // 1.40 world units
        public const float LayerX = 0.12f, LayerY = 0.14f;

        public static readonly Color[] AbilityColors =
        {
            new Color(1.00f, 0.48f, 0.27f),   // Bomb
            new Color(0.61f, 0.48f, 1.00f),   // Seeker
            new Color(0.96f, 0.72f, 0.23f),   // Wild
            new Color(0.21f, 0.78f, 0.85f),   // Sweep
        };

        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        public static Sprite Get(string path)
        {
            if (cache.TryGetValue(path, out var s) && s != null) return s;
            s = Resources.Load<Sprite>("Art/" + path);
            if (s == null) Debug.LogWarning("Missing art: " + path);
            cache[path] = s;
            return s;
        }

        public static string Key(Ability a) => a.ToString().ToLowerInvariant();

        public static Sprite Face(int kind) => Get("tiles/tile_" + kind.ToString("00"));
        public static Sprite TileGlow => Get("tiles/tile_glow");
        public static Sprite TileShadow => Get("tiles/tile_shadow");
        public static Sprite TileTint => Get("tiles/tile_tint");
        public static Sprite Spark => Get("tiles/fx_spark");
        public static Sprite Ring => Get("tiles/fx_ring");
        public static Sprite Flash => Get("tiles/fx_flash");
        public static Sprite Badge(Ability a) => Get("tiles/badge_" + Key(a));
        public static Sprite Ice => Get("tiles/tile_ice");
        public static Sprite Shard => Get("tiles/fx_shard");
        public static Sprite UI(string name) => Get("ui/" + name);

        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        static Font LoadFont(string name)
        {
            if (fonts.TryGetValue(name, out var f) && f != null) return f;
            f = Resources.Load<Font>("Fonts/" + name);
            if (f == null) f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            fonts[name] = f;
            return f;
        }
        public static Font CinzelBold => LoadFont("Cinzel-Bold");
        public static Font CinzelSemi => LoadFont("Cinzel-SemiBold");
        public static Font InterSemi => LoadFont("Inter-SemiBold");
        public static Font InterBold => LoadFont("Inter-Bold");
    }
}
