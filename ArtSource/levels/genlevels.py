import json, math, sys
from layouts import L

def layouts_cs():
    lines = []
    for k, v in L.items():
        parts = ', '.join(f'({z}, {dx}, {dy}, "{rows}")' for z, dx, dy, rows in v)
        lines.append(f'            {{ "{k}", () => FromRows("{k}", {parts}) }},')
    return '\n'.join(lines)

# ---------------------------------------------------------------- level table
CH = [("Jade Garden", 1), ("Bamboo Grove", 11), ("Dragon Gate", 21), ("Imperial Palace", 31), ("Lotus Lake", 41), ("Misty Peaks", 51), ("Crimson Temple", 61), ("Celestial Court", 71)]
SIZES = {'starter': 12, 'wide': 24, 'pyramid2': 32, 'twins': 38, 'diamond': 52, 'pyramid3': 56, 'turtle': 52, 'fortress': 82}
from layouts import slots
for k, v in L.items(): SIZES[k] = len(slots(v))

# chapter 1 = the original tuned tutorial levels (n, layout, seed, slack, power B,S,W,Sw, start, intro)
ch1 = [
    (1, "starter", 101, 2, (0, 1, 0, 0), None, "Glowing tiles hold abilities. Clear one to earn it!"),
    (2, "wide", 202, -1, (1, 1, 0, 0), None, "Bomb: clears the top tiles in a + shape, plus their partners."),
    (3, "pyramid2", 303, -2, (1, 0, 0, 1), None, "Sweep: clears up to 3 free pairs at once, for 1 move."),
    (4, "twins", 404, -2, (1, 1, 1, 0), None, "Wild: match any two free tiles, even different ones."),
    (5, "diamond", 505, -5, (1, 1, 1, 1), None, None),
    (6, "pyramid3", 606, -12, (2, 1, 0, 1), None, None),
    (7, "turtle", 707, -6, (1, 2, 1, 1), None, None),
    (8, "twins", 808, -10, (1, 1, 0, 1), (1, 0, 0, 0), None),
    (9, "fortress", 909, -17, (2, 1, 1, 2), None, None),
    (10, "turtle", 1010, -8, (2, 1, 1, 1), None, None),
]
plan = {
    2: ["arch", "cross", "butterfly", "flower", "rings", "hourglass", "towers", "arch", "cross", "diamond"],
    3: ["gate", "pagoda", "lantern", "hourglass", "towers", "rings", "flower", "pyramid3", "turtle", "gate"],
    4: ["steps", "fortress", "dragon", "lantern", "pagoda", "gate", "steps", "fortress", "lantern", "dragon"],
    5: ["lotus", "pinwheel", "xcross", "waves", "crown", "arch", "fan", "bridge", "lotus", "rings"],
    6: ["mountain", "temple", "xcross", "hourglass", "pagoda", "waves", "crown", "butterfly", "mountain", "flower"],
    7: ["temple", "gate", "lantern", "pinwheel", "steps", "fortress", "bridge", "fan", "temple", "dragon"],
    8: ["dragon", "steps", "mountain", "lantern", "temple", "fortress", "crown", "pagoda", "waves", "dragon"],
}
ICE = {5: (0.08, 0.14), 6: (0.13, 0.18), 7: (0.16, 0.21), 8: (0.19, 0.25)}
# v0.7 difficulty: later chapters get fewer power tiles, fewer helpers and a smaller undo budget
POWER_DIV = {2: 14, 3: 13, 4: 13, 5: 14, 6: 15, 7: 16, 8: 17}
HELPERS = {4: (3, 1, 2), 5: (3, 1, 2), 6: (2, 1, 2), 7: (2, 1, 1), 8: (2, 1, 1)}   # slack, shuffles, undos
intros = {11: "Chapter 2: Bamboo Grove. New shapes to master.",
          21: "Chapter 3: Dragon Gate. Plan your digs for 3 stars.",
          31: "Chapter 4: Imperial Palace. The grandest boards await.",
          40: "The palace's last board. Good luck!",
          41: "Chapter 5: Lotus Lake. Frozen tiles can't be picked. Clear a tile touching one to thaw it.",
          42: "Bombs shatter ice, and Seeker can pull frozen tiles too.",
          51: "Chapter 6: Misty Peaks. Taller stacks, thicker ice.",
          61: "Chapter 7: Crimson Temple. Every move counts.",
          71: "Final chapter: Celestial Court. The hardest boards of all.",
          80: "The very last board. Show what you've learned!"}

def powers(n_tiles, ch, i):
    total = max(3, round(n_tiles / POWER_DIV[ch]))
    order = [0, 1, 3, 2] if i % 2 == 0 else [3, 0, 1, 2]   # Bomb, Seeker, Sweep, Wild / Sweep first
    p = [0, 0, 0, 0]
    for k in range(total): p[order[k % 4]] += 1
    return tuple(p)

import os
SEEDS = {int(k): v for k, v in json.load(open('seeds.json')).items()} if os.path.exists('seeds.json') else {}

def build(pars=None):
    pars = pars or {}
    levels = [dict(n=n, layout=lay, seed=seed, slack=3, power=pw, start=st or (0, 0, 0, 0), shuffles=1, undos=2, intro=intro, ch=1) for n, lay, seed, sl, pw, st, intro in ch1]
    for ch in (2, 3, 4, 5, 6, 7, 8):
        for i, lay in enumerate(plan[ch]):
            n = (ch - 1) * 10 + i + 1
            start = (0, 0, 0, 0)
            if ch >= 3 and i in (4, 9): start = (1, 0, 0, 0)
            if ch in (4, 8) and i == 6: start = (0, 1, 0, 1)
            if ch in (6, 7) and i == 2: start = (0, 1, 0, 0)
            frozen = 0
            if ch in ICE:
                lo, hi = ICE[ch]
                frozen = round(SIZES[lay] * (lo + (hi - lo) * i / 9))
            slack, shuffles, undos = HELPERS.get(ch, (3, 1, 2))
            seed = SEEDS.get(n, 1000 * ch + 37 * n)
            levels.append(dict(n=n, layout=lay, seed=seed, slack=slack, power=powers(SIZES[lay], ch, i), start=start,
                               shuffles=shuffles, undos=undos, intro=intros.get(n), ch=ch, frozen=frozen))
    for lv in levels:
        if lv['n'] in pars: lv['par3'], lv['par2'] = pars[lv['n']]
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
        public int Chapter => (Number - 1) / 10;
    }

    public class ChapterInfo
    {
        public string Name;
        public int First, Last;
    }

    /// <summary>80 levels in 8 chapters. Generated by ArtSource/levels/genlevels.py; star targets (par) tuned with AutoPlayer.</summary>
    public static class LevelDatabase
    {
        public static readonly ChapterInfo[] Chapters =
        {
            new ChapterInfo { Name = "Jade Garden", First = 1, Last = 10 },
            new ChapterInfo { Name = "Bamboo Grove", First = 11, Last = 20 },
            new ChapterInfo { Name = "Dragon Gate", First = 21, Last = 30 },
            new ChapterInfo { Name = "Imperial Palace", First = 31, Last = 40 },
            new ChapterInfo { Name = "Lotus Lake", First = 41, Last = 50 },
            new ChapterInfo { Name = "Misty Peaks", First = 51, Last = 60 },
            new ChapterInfo { Name = "Crimson Temple", First = 61, Last = 70 },
            new ChapterInfo { Name = "Celestial Court", First = 71, Last = 80 },
        };

        //        #   layout       seed  slack  power tiles (Bomb, Seeker, Wild, Sweep)
        public static readonly LevelConfig[] Levels =
        {
%s
        };

        static int[] P(int bomb, int seeker, int wild, int sweep) => new[] { bomb, seeker, wild, sweep };

        static LevelConfig L(int n, string layout, int seed, int slack, int[] power, int[] start = null, int shuffles = 1, int undos = 2, string intro = null, int par3 = 0, int par2 = 0, int frozen = 0) =>
            new LevelConfig
            {
                Number = n, LayoutId = layout, Seed = seed, MoveSlack = slack, PowerTiles = power,
                StartCharges = start ?? P(0, 0, 0, 0), Shuffles = shuffles, Undos = undos, Intro = intro, Par3 = par3, Par2 = par2, FrozenTiles = frozen,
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
    open('Levels.cs', 'w').write(LEVELS_TEMPLATE % levels_cs(lv))
    open('layouts_cs.txt', 'w').write(layouts_cs())
    print(len(lv), 'levels;', 'sizes:', [SIZES[l['layout']] for l in lv])
