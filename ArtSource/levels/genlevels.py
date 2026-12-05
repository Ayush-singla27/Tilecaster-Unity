import json, math, sys, os
from layouts import L

def layouts_cs():
    lines = []
    for k, v in L.items():
        parts = ', '.join(f'({z}, {dx}, {dy}, "{rows}")' for z, dx, dy, rows in v)
        lines.append(f'            {{ "{k}", () => FromRows("{k}", {parts}) }},')
    return '\n'.join(lines)

# ---------------------------------------------------------------- level table (v0.8: 160 levels)
CH = ["Jade Garden", "Bamboo Grove", "Dragon Gate", "Imperial Palace", "Lotus Lake", "Misty Peaks", "Crimson Temple", "Celestial Court",
      "Moonlit Pavilion", "Thunder Pass", "Phoenix Nest", "Silk Road", "Frost Citadel", "Starfall Shrine", "Jade Emperor's Hall", "Heavenly Throne"]
N_LEVELS = 160
SIZES = {'starter': 12, 'wide': 24, 'pyramid2': 32, 'twins': 38, 'diamond': 52, 'pyramid3': 56, 'turtle': 52, 'fortress': 82}
LAYERS = {'starter': 1, 'wide': 1, 'pyramid2': 2, 'twins': 2, 'diamond': 3, 'pyramid3': 3, 'turtle': 3, 'fortress': 3}
from layouts import slots
for k, v in L.items():
    sl = slots(v); SIZES[k] = len(sl); LAYERS[k] = max(z for x, y, z in sl) + 1

# chapter 1 = the original tuned tutorial levels (n, layout, seed, slack, power B,S,W,Sw, start, intro)
ch1 = [
    (1, "starter", 101, 2, (0, 1, 0, 0), None, "Glowing tiles hold abilities. Clear one to earn it!"),
    (2, "wide", 202, -1, (1, 1, 0, 0), None, "Bomb: clears the top tiles in a + shape, plus their partners."),
    (3, "pyramid2", 303, -2, (0, 1, 0, 1), None, "Sweep: clears up to 3 free pairs at once, for 1 move."),
    (4, "twins", 404, -2, (0, 1, 1, 1), None, "Wild: match any two free tiles, even different ones."),
    (5, "diamond", 505, -5, (1, 2, 2, 0), None, None),
    (6, "pyramid3", 606, -12, (0, 2, 2, 1), None, None),
    (7, "turtle", 707, -6, (1, 2, 2, 0), None, None),
    (8, "twins", 808, -10, (0, 2, 1, 1), (0, 1, 0, 0), None),
    (9, "fortress", 909, -17, (1, 3, 3, 0), None, None),
    (10, "turtle", 1010, -8, (0, 2, 2, 1), None, None),
]

intros = {11: "Chapter 2: Bamboo Grove. New shapes to master.",
          21: "Chapter 3: Dragon Gate. Plan your digs for 3 stars.",
          31: "Chapter 4: Imperial Palace. The grandest boards await.",
          41: "Chapter 5: Lotus Lake. Frozen tiles can't be picked. Clear a tile touching one to thaw it.",
          42: "Bombs shatter ice, and Seeker can pull frozen tiles too.",
          51: "Chapter 6: Misty Peaks. Taller stacks, thicker ice.",
          61: "Chapter 7: Crimson Temple. Every move counts.",
          71: "Chapter 8: Celestial Court. Halfway there!",
          81: "Chapter 9: Moonlit Pavilion. Deeper boards from here on.",
          91: "Chapter 10: Thunder Pass. Fewer helpers, more ice.",
          101: "Chapter 11: Phoenix Nest. Think before you match.",
          111: "Chapter 12: Silk Road. Long boards, long plans.",
          121: "Chapter 13: Frost Citadel. Only one spare move now.",
          131: "Chapter 14: Starfall Shrine. Master-level boards.",
          141: "Chapter 15: Jade Emperor's Hall. For true masters.",
          151: "Final chapter: Heavenly Throne. The hardest boards in the game.",
          160: "The very last board. Show what you've learned!"}

def tq(n): return (n - 11) / (N_LEVELS - 11)          # 0 at level 11, 1 at the last level

def target_rate(n):
    """Share of random no-ability play-throughs that clear the deal: falls steadily from 92% to 8%."""
    return 0.92 - 0.84 * tq(n) ** 0.85

def complexity(lay): return SIZES[lay] * (1 + 0.12 * (LAYERS[lay] - 1))

POOL = sorted([k for k in SIZES if k not in ('starter', 'wide')], key=complexity)

def pick_layouts():
    import random
    rnd = random.Random(8)
    used = {k: 0 for k in POOL}; recent = []; out = {}
    for n in range(11, N_LEVELS + 1):
        centre = (tq(n) ** 0.8) * (len(POOL) - 1)
        best = None
        for k in POOL:
            d = abs(POOL.index(k) - centre)
            if d > 4.5 or k in recent[-5:]: continue
            sc = d + 0.8 * used[k] + rnd.random() * 1.5
            if best is None or sc < best[0]: best = (sc, k)
        k = best[1] if best else POOL[min(len(POOL) - 1, round(centre))]
        out[n] = k; used[k] += 1; recent.append(k)
    return out

def powers(n_tiles, n):
    """Seeker and Wild are common (about one per 14 tiles, split evenly); Bomb and Sweep are rare:
    exactly one of them per level (Bomb on odd levels, Sweep on even), because only Bomb and Sweep save moves
    and the 3-star targets need something to beat. Levels 1-4 teach one ability each."""
    if n in TUTORIAL_POWERS: return TUTORIAL_POWERS[n]
    weak = max(2, round(n_tiles / 14))
    seeker, wild = (weak + 1) // 2, weak // 2
    bomb = 1 if n % 2 == 1 else 0
    sweep = 1 - bomb
    return (bomb, seeker, wild, sweep)

TUTORIAL_POWERS = {1: (0, 1, 0, 0), 2: (1, 1, 0, 0), 3: (0, 1, 0, 1), 4: (0, 1, 1, 1)}

def helpers(n):        # slack, shuffles, undos
    if n <= 60: return 3, 1, 2
    if n <= 120: return 2, 1, 1
    return 1, 1, 1

def ice(n, lay):
    if n < 41: return 0
    frac = 0.07 + 0.25 * ((n - 41) / (N_LEVELS - 41)) ** 0.9
    return round(SIZES[lay] * frac)

PLAN = json.load(open('plan.json')) if os.path.exists('plan.json') else None

def base_levels():
    """Before seed search: config for every level by its number."""
    layouts = pick_layouts()
    levels = [dict(n=n, layout=lay, seed=seed, slack=3, power=pw, start=st or (0, 0, 0, 0), shuffles=1, undos=2, intro=intro, frozen=0)
              for n, lay, seed, sl, pw, st, intro in ch1]
    for n in range(11, N_LEVELS + 1):
        lay = layouts[n]; i = (n - 1) % 10
        start = (0, 0, 0, 0)
        if 21 <= n <= 120 and i in (4, 9): start = (0, 1, 0, 0)   # was a starting Bomb; Bomb is rare now
        if 31 <= n <= 100 and i == 6: start = (0, 1, 0, 0)
        slack, shuffles, undos = helpers(n)
        levels.append(dict(n=n, layout=lay, seed=1000 * ((n - 1) // 10 + 1) + 37 * n, slack=slack, power=powers(SIZES[lay], n),
                           start=start, shuffles=shuffles, undos=undos, intro=None, frozen=ice(n, lay)))
    return levels

def build(pars=None):
    levels = PLAN if PLAN else base_levels()
    levels = [dict(lv) for lv in levels]
    for lv in levels:
        lv['intro'] = intros.get(lv['n'], lv['intro'] if lv['n'] <= 10 else None)
        if pars and lv['n'] in pars: lv['par3'], lv['par2'] = pars[lv['n']]
    return levels

def levels_cs(levels):
    out = []
    for lv in levels:
        p = lv['power']; s = lv['start']
        extra = []
        if any(s): extra.append(f'start: P({s[0]}, {s[1]}, {s[2]}, {s[3]})')
        if lv['shuffles'] != 1: extra.append(f'shuffles: {lv["shuffles"]}')
        if lv['undos'] != 2: extra.append(f'undos: {lv["undos"]}')
        if lv['intro']: extra.append(f'intro: "{lv["intro"]}"')
        if lv.get('frozen'): extra.append(f'frozen: {lv["frozen"]}')
        if lv.get('par3'): extra.append(f'par3: {lv["par3"]}, par2: {lv["par2"]}')
        if lv.get('icepow'): extra.append(f'icePowers: {lv["icepow"]}')
        tail = (', ' + ', '.join(extra)) if extra else ''
        out.append(f'            L({lv["n"]}, "{lv["layout"]}", {lv["seed"]}, {lv["slack"]}, P({p[0]}, {p[1]}, {p[2]}, {p[3]}){tail}),')
    return '\n'.join(out)

LEVELS_TEMPLATE = '''namespace Mahjong
{
    public class LevelConfig
    {
        public int Number;
        public string LayoutId;
        public int Seed;
        public int MoveSlack;                         // move limit = pairs + slack (>= 0: every level can be won without abilities)
        public int[] PowerTiles = new int[GameState.AbilityCount];   // glowing tiles per ability (Bomb, Seeker, Wild, Sweep)
        public int[] StartCharges = new int[GameState.AbilityCount];
        public int Shuffles = 1, Undos = 2;
        public string Intro;
        public int Par3, Par2;                        // finish in <= Par3 moves for 3 stars, <= Par2 for 2 stars
        public int FrozenTiles;                       // iced tiles (chapter 5+)
        public int Hints = 3;
        public int IcePowers;                         // ability-tile count of the original tuning: only used so ice stays where it was tuned
        public int Chapter => (Number - 1) / 10;
    }

    public class ChapterInfo
    {
        public string Name;
        public int First, Last;
    }

    /// <summary>160 levels in 16 chapters. Generated by ArtSource/levels/genlevels.py; star targets (par) tuned with AutoPlayer.</summary>
    public static class LevelDatabase
    {
        public static readonly ChapterInfo[] Chapters =
        {
@CHAPTERS@
        };

        //        #   layout       seed  slack  power tiles (Bomb, Seeker, Wild, Sweep)
        public static readonly LevelConfig[] Levels =
        {
%s
        };

        static int[] P(int bomb, int seeker, int wild, int sweep) => new[] { bomb, seeker, wild, sweep };

        static LevelConfig L(int n, string layout, int seed, int slack, int[] power, int[] start = null, int shuffles = 1, int undos = 2, string intro = null, int par3 = 0, int par2 = 0, int frozen = 0, int icePowers = 0) =>
            new LevelConfig
            {
                Number = n, LayoutId = layout, Seed = seed, MoveSlack = slack, PowerTiles = power,
                StartCharges = start ?? P(0, 0, 0, 0), Shuffles = shuffles, Undos = undos, Intro = intro, Par3 = par3, Par2 = par2, FrozenTiles = frozen, IcePowers = icePowers,
            };

        public static int Count => Levels.Length;
        public static LevelConfig Get(int number) => Levels[number - 1];
    }
}
'''

if __name__ == '__main__':
    pars = json.load(open('pars.json')) if len(sys.argv) > 1 and sys.argv[1] == 'final' else None
    if pars: pars = {int(k): v for k, v in pars.items()}
    lv = build(pars)
    chapters = '\n'.join('            new ChapterInfo { Name = "%s", First = %d, Last = %d },' % (name.replace('"', '\\"'), i * 10 + 1, i * 10 + 10) for i, name in enumerate(CH))
    open('Levels.cs', 'w').write((LEVELS_TEMPLATE % levels_cs(lv)).replace('@CHAPTERS@\n', chapters + '\n'))
    open('layouts_cs.txt', 'w').write(layouts_cs())
    print(len(lv), 'levels')
