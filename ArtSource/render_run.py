"""Rogue Run UI kit ("lacquer & jade tea house"), rendered with the same Playwright pipeline as render.py.
Reuses render.py's helpers (tile body, faces, icons) so the new art matches the classic pack.
Output: out_run/run/*.png + out_run/manifest.json (merged into ArtSource/manifest.json by the caller)."""
import asyncio, os

src = open('/home/claude/art/render.py').read().replace('asyncio.run(main())', '')
ns = {}
exec(src, ns)
ns['assets'].clear()
ns['OUT'] = '/home/claude/art/out_run'
add, abs_, circ, bx, face, TILE_BODY, svg = ns['add'], ns['abs_'], ns['circ'], ns['bx'], ns['face'], ns['TILE_BODY'], ns['svg']

def run(name, w, h, html, border=None, scale=3):
    add(name, w, h, scale, html, border=border, folder='run')

GOLD, GOLD_L, GOLD_D = '#e2bd62', '#f5e3b0', '#9c7a2e'
HAIR = 'rgba(226,189,98,.9)'

# ---------------------------------------------------------------- panels (9-slice)
# ink: the main HUD surface (deep jade-black felt with a gold hairline)
run('panel_ink', 72, 72, abs_(4, 3, 64, 64,
    'border-radius:16px;background:linear-gradient(180deg,#143d32 0%,#0c261f 55%,#081a15 100%);'
    f'border:1.5px solid {HAIR};'
    'box-shadow:inset 0 0 0 3px rgba(4,14,11,.65),inset 0 0 0 4px rgba(226,189,98,.22),inset 0 12px 14px -10px rgba(255,232,170,.22),0 3px 4px rgba(0,0,0,.45)'),
    border=[22, 22, 22, 22])
# lacquer: red tea-house lacquer for the score panel / rack / headers
LACQ = ('background:linear-gradient(180deg,#9c2420 0%,#7a1517 45%,#560c0f 100%);'
        f'border:1.5px solid {HAIR};'
        'box-shadow:inset 0 0 0 3px rgba(40,4,6,.55),inset 0 0 0 4px rgba(245,208,107,.28),inset 0 14px 16px -12px rgba(255,200,170,.35),0 3px 5px rgba(0,0,0,.5)')
run('panel_lacquer', 72, 72, abs_(4, 3, 64, 64, 'border-radius:16px;' + LACQ), border=[22, 22, 22, 22])
# inset: recessed area inside panels (score well, readout bed)
run('inset', 48, 48, abs_(2, 2, 44, 44,
    'border-radius:11px;background:linear-gradient(180deg,rgba(0,0,0,.55),rgba(0,0,0,.32));'
    'box-shadow:inset 0 2px 5px rgba(0,0,0,.7),inset 0 -1px 0 rgba(255,230,170,.12),0 1px 0 rgba(255,230,170,.10)'),
    border=[14, 14, 14, 14])

# ---------------------------------------------------------------- the tray rack (mahjong tile rack in red lacquer)
grain = 'repeating-linear-gradient(90deg,rgba(255,255,255,0) 0 13px,rgba(255,220,200,.035) 13px 14px,rgba(0,0,0,0) 14px 29px,rgba(0,0,0,.05) 29px 30px)'
run('rack', 120, 72, abs_(4, 4, 112, 62,
    f'border-radius:18px;background:{grain},linear-gradient(180deg,#a3291f 0%,#7d1818 40%,#5b0e10 85%,#3e090b 100%);'
    f'border:1.5px solid {HAIR};'
    'box-shadow:inset 0 0 0 3px rgba(40,4,6,.5),inset 0 0 0 4px rgba(245,208,107,.30),inset 0 16px 18px -12px rgba(255,210,180,.32),'
    'inset 0 -8px 10px -6px rgba(0,0,0,.45),0 6px 0 #2a0507,0 9px 10px rgba(0,0,0,.55)'),
    border=[26, 26, 26, 26])
# a slot well in the rack
run('slot', 44, 56, abs_(2, 2, 40, 52,
    'border-radius:8px;background:linear-gradient(180deg,#2a0608,#3d0b0d);'
    'box-shadow:inset 0 3px 6px rgba(0,0,0,.75),inset 0 -1px 0 rgba(255,190,160,.18),0 1px 0 rgba(255,210,180,.16)'),
    border=[12, 12, 12, 12])
run('slot_danger', 52, 64, abs_(6, 6, 40, 52,
    'border-radius:8px;background:linear-gradient(180deg,#5c0b0b,#7a1414);'
    'box-shadow:inset 0 0 0 1.5px rgba(255,120,100,.75),inset 0 3px 6px rgba(0,0,0,.6),0 0 6px rgba(255,80,60,.55)'),
    border=[16, 16, 16, 16])

# ---------------------------------------------------------------- Chips x Mult pills (Balatro blue / red)
def pill(c1, c2, edge):
    return abs_(2, 2, 56, 36, f'border-radius:10px;background:linear-gradient(180deg,{c1},{c2});border:1.5px solid {edge};'
                'box-shadow:inset 0 1px 0 rgba(255,255,255,.45),inset 0 8px 10px -6px rgba(255,255,255,.25),inset 0 -3px 0 rgba(0,0,0,.22),0 2px 3px rgba(0,0,0,.45)')
run('pill_chips', 60, 40, pill('#3f7cc8', '#1e4b8e', '#a9c6ec'), border=[14, 14, 14, 14])
run('pill_mult', 60, 40, pill('#dc4b36', '#9a2417', '#f3b3a2'), border=[14, 14, 14, 14])
run('pill_gold', 60, 40, pill('#efcd72', '#b88a2c', '#fbecc0'), border=[14, 14, 14, 14])
run('pill_dark', 60, 40, abs_(2, 2, 56, 36, 'border-radius:10px;background:linear-gradient(180deg,#1b2f29,#0d1b17);border:1.5px solid rgba(226,189,98,.55);'
    'box-shadow:inset 0 1px 0 rgba(255,240,200,.12),0 2px 3px rgba(0,0,0,.45)'), border=[14, 14, 14, 14])

# ---------------------------------------------------------------- buttons (chunky, Balatro-style bottom edge)
def button(c1, c2, edge, lip):
    return abs_(3, 2, 74, 38, f'border-radius:14px;background:linear-gradient(180deg,{c1},{c2});border:1.5px solid {edge};'
                f'box-shadow:inset 0 1px 0 rgba(255,255,255,.55),inset 0 10px 12px -8px rgba(255,255,255,.3),0 4px 0 {lip},0 6px 6px rgba(0,0,0,.45)')
run('btn_gold', 80, 48, button('#f6dc8e', '#c9962f', '#fbefc8', '#7e5612'), border=[18, 18, 18, 20])
run('btn_red', 80, 48, button('#cf4535', '#8c1f17', '#f0b0a2', '#4f0c08'), border=[18, 18, 18, 20])
run('btn_jade', 80, 48, button('#4cb488', '#1c6e4e', '#b6e6cf', '#0b3e2a'), border=[18, 18, 18, 20])
run('btn_ink', 80, 48, button('#22463b', '#10261f', 'rgba(226,189,98,.75)', '#05110d'), border=[18, 18, 18, 20])
run('btn_blue', 80, 48, button('#4a82c8', '#1e4b8e', '#b4cdee', '#0f2c58'), border=[18, 18, 18, 20])

# ---------------------------------------------------------------- Joker cards: rarity frames (9-slice), empty slot, sheens
def card(rim1, rim2, gem):
    inner = abs_(4, 4, 56, 80, 'border-radius:7px;background:radial-gradient(ellipse at 50% 30%,#21483c 0%,#122a23 55%,#0a1813 100%);'
                 'box-shadow:inset 0 0 0 1px rgba(245,208,107,.5),inset 0 2px 6px rgba(0,0,0,.6)')
    return abs_(3, 2, 64, 88, f'border-radius:10px;background:linear-gradient(160deg,{rim1},{rim2});'
                'box-shadow:inset 0 1px 0 rgba(255,255,255,.5),inset 0 -2px 0 rgba(0,0,0,.25),0 3px 0 rgba(0,0,0,.35),0 5px 6px rgba(0,0,0,.4)', inner)
run('card_common', 70, 94, card('#efe2bf', '#ab9061', ''), border=[16, 16, 16, 16])
run('card_uncommon', 70, 94, card('#93dcb9', '#2a8660', ''), border=[16, 16, 16, 16])
run('card_rare', 70, 94, card('#f3a88c', '#a72f1f', ''), border=[16, 16, 16, 16])
run('card_scroll', 70, 94, card('#c3d6ef', '#3a66a4', ''), border=[16, 16, 16, 16])
run('card_talisman', 70, 94, card('#f4d886', '#b07d22', ''), border=[16, 16, 16, 16])
run('card_empty', 70, 94, abs_(3, 2, 64, 88, 'border-radius:10px;background:rgba(0,0,0,.22);border:1.5px dashed rgba(226,189,98,.38)'), border=[16, 16, 16, 16])
run('card_select', 92, 116, abs_(10, 10, 72, 96, 'border-radius:13px;box-shadow:0 0 0 2.5px #fff3c4,0 0 9px 4px rgba(255,215,120,.85)'), border=[26, 26, 26, 26])
# edition sheens (stretched over a card)
run('sheen_foil', 64, 88, abs_(0, 0, 64, 88, 'border-radius:9px;background:linear-gradient(125deg,rgba(255,255,255,0) 18%,rgba(200,230,255,.55) 32%,rgba(255,255,255,0) 44%,rgba(170,210,255,.38) 62%,rgba(255,255,255,0) 76%)'))
run('sheen_holo', 64, 88, abs_(0, 0, 64, 88, 'border-radius:9px;background:repeating-linear-gradient(115deg,rgba(255,90,120,.28) 0 8px,rgba(255,220,90,.28) 8px 16px,rgba(90,255,170,.28) 16px 24px,rgba(90,170,255,.28) 24px 32px,rgba(200,110,255,.28) 32px 40px)'))
run('sheen_poly', 64, 88, abs_(0, 0, 64, 88, 'border-radius:9px;background:conic-gradient(from 30deg at 50% 50%,rgba(255,80,80,.38),rgba(255,220,80,.38),rgba(80,255,140,.38),rgba(80,180,255,.38),rgba(190,90,255,.38),rgba(255,80,80,.38));mix-blend-mode:normal'))

# medallion (glyph art on cards), rarity gem, tag pill
run('medal', 56, 56, circ(28, 28, 50, 'background:radial-gradient(circle at 40% 32%,#2b5a4b 0%,#132e26 62%,#0a1914 100%);'
    'border:2.5px solid #e2bd62;box-shadow:inset 0 0 0 2px rgba(10,25,20,.8),inset 0 0 0 3px rgba(245,208,107,.35),0 2px 3px rgba(0,0,0,.55)'))
run('gem', 16, 16, circ(8, 8, 12, 'background:radial-gradient(circle at 35% 30%,#fff 0%,#ddd 35%,#888 100%);box-shadow:0 1px 1px rgba(0,0,0,.6)'))
run('tag', 32, 18, abs_(1, 1, 30, 16, 'border-radius:8px;background:#fff'), border=[8, 8, 8, 8])
run('dot', 16, 16, circ(8, 8, 16, 'background:#fff'))

# ---------------------------------------------------------------- talisman seals
run('seal', 60, 60, circ(30, 30, 52, 'background:radial-gradient(circle at 38% 30%,#f08f74 0%,#b5301f 55%,#5c120b 100%);'
    'border:3px solid #e8c86e;box-shadow:inset 0 0 0 2px rgba(70,10,6,.6),inset 0 0 0 4px rgba(255,235,180,.35),0 3px 0 rgba(0,0,0,.35),0 4px 5px rgba(0,0,0,.45)'))
run('seal_empty', 60, 60, circ(30, 30, 52, 'background:rgba(0,0,0,.25);border:2px dashed rgba(226,189,98,.45)'))
run('seal_glow', 84, 84, circ(42, 42, 80, 'background:radial-gradient(circle,rgba(255,225,140,.85) 0%,rgba(255,200,90,.35) 45%,rgba(255,190,80,0) 70%)'))
TAL_ICON = {'bomb': 'bomb', 'seek': 'seeker', 'brush': 'wild', 'jade': 'sweep', 'gold': 'wild'}
for name, icon in [('bomb', 'bomb'), ('seek', 'seeker')]:
    run('icon_' + name, 32, 32, f'<div style="position:absolute;left:4px;top:4px">{svg(icon, 24, "#fff7e6", 2.4)}</div>')
# simple extra icons (brush, jade seal, gold coin, discard, draws, back-of-tile)
run('icon_brush', 32, 32, '<svg width="32" height="32" viewBox="0 0 24 24" style="position:absolute;left:0;top:0" fill="none" stroke="#fff7e6" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round">'
    '<path d="M14 4l6 6-8 8-6-6z"/><path d="M6 12l-2 6 6-2"/></svg>')
run('icon_seal', 32, 32, '<svg width="32" height="32" viewBox="0 0 24 24" style="position:absolute;left:0;top:0" fill="none" stroke="#fff7e6" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round">'
    '<rect x="5" y="9" width="14" height="11" rx="2"/><path d="M9 9V6a3 3 0 016 0v3"/><path d="M9 14.5h6"/></svg>')
run('icon_coin', 32, 32, circ(16, 16, 22, 'background:radial-gradient(circle at 38% 30%,#fff1b8,#e2a92a 70%,#9a6a12);border:2px solid #fff0bf') +
    abs_(0, 4, 32, 24, "font-family:'Cinzel';font-weight:700;font-size:15px;line-height:24px;text-align:center;color:#6b4508", '$'))
run('icon_discard', 32, 32, '<svg width="32" height="32" viewBox="0 0 24 24" style="position:absolute;left:0;top:0" fill="none" stroke="#fff7e6" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round">'
    '<path d="M5 7h14"/><path d="M9 7V5h6v2"/><path d="M7 7l1 13h8l1-13"/><path d="M10.5 11v6M13.5 11v6"/></svg>')
run('icon_draw', 32, 32, '<svg width="32" height="32" viewBox="0 0 24 24" style="position:absolute;left:0;top:0" fill="none" stroke="#fff7e6" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round">'
    '<rect x="4" y="5" width="9" height="13" rx="2"/><rect x="11" y="7" width="9" height="13" rx="2" fill="rgba(255,247,230,.15)"/></svg>')

SVGH = '<svg width="32" height="32" viewBox="0 0 24 24" style="position:absolute;left:0;top:0" fill="none" stroke="#fff7e6" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round">'
run('icon_sand', 32, 32, SVGH + '<path d="M5 3h14M5 21h14"/><path d="M7 3v2l5 7-5 7v2M17 3v2l-5 7 5 7v2"/><path d="M9 19l3-3.5 3 3.5z" fill="#fff7e6"/></svg>')
run('icon_ink', 32, 32, SVGH + '<path d="M19 4c-5 2-9 6-11 11l2 2c5-2 9-6 11-11z"/><path d="M8 15l-3 5 5-3"/><circle cx="17.5" cy="17.5" r="2" fill="#fff7e6"/></svg>')
run('icon_drum', 32, 32, SVGH + '<ellipse cx="12" cy="9" rx="8" ry="3"/><path d="M4 9v7c0 1.7 3.6 3 8 3s8-1.3 8-3V9"/><path d="M7 11.5v6M17 11.5v6M12 12v7"/><path d="M15 3l3-1.5M9 3L6 1.5"/></svg>')

SVGT = '<svg width="32" height="32" viewBox="0 0 24 24" style="position:absolute;left:0;top:0" fill="none" stroke="#f1dfae" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">'
run('icon_flare', 32, 32, SVGT + '<path d="M12 2v4M12 18v4M2 12h4M18 12h4M4.9 4.9l2.8 2.8M16.3 16.3l2.8 2.8M4.9 19.1l2.8-2.8M16.3 7.7l2.8-2.8"/><circle cx="12" cy="12" r="3.2" fill="#fff7e6"/></svg>')
run('icon_sweep', 32, 32, SVGT + '<path d="M14 3l-4.5 9"/><path d="M6 12h8l3 9H3z"/><path d="M7 15l-1 6M10.5 15l-.5 6M14 15l.5 6"/></svg>')
run('tool_lantern', 32, 32, SVGT + '<path d="M9 4h6M12 2v2"/><path d="M8 7h8l-1 11H9z"/><path d="M7 7h10M8 18h8"/><path d="M12 10v5" stroke-width="2.8"/></svg>')
run('tool_dowsing', 32, 32, SVGT + '<path d="M12 22V11M12 11L5 3M12 11l7-8"/><circle cx="12" cy="22" r="0.8" fill="#fff7e6"/></svg>')
run('tool_pickaxe', 32, 32, SVGT + '<path d="M4 6c5-4 11-4 16 0"/><path d="M12 3.6L7.5 21"/></svg>')
run('tool_pockets', 32, 32, SVGT + '<path d="M5 8h14l-1.5 12h-11z"/><path d="M9 8a3 3 0 0 1 6 0"/><path d="M12 12v5M9.5 14.5h5"/></svg>')
run('tool_prospector', 32, 32, SVGT + '<path d="M3 12h18l-3 6H6z"/><circle cx="10" cy="10" r="1.6" fill="#fff7e6"/><circle cx="14" cy="9.5" r="1.1" fill="#fff7e6"/></svg>')
run('tool_thermos', 32, 32, SVGT + '<rect x="8" y="6" width="8" height="15" rx="2"/><path d="M9 3h6v3H9zM8 11h8"/></svg>')
run('tool_compass', 32, 32, SVGT + '<circle cx="12" cy="12" r="9"/><path d="M15.5 8.5l-2 5-5 2 2-5z" fill="#fff7e6"/></svg>')
run('tool_bellows', 32, 32, SVGT + '<path d="M4 9l9-5 7 8-7 8-9-5z"/><path d="M20 12h2M8 9.5v5"/></svg>')
run('tool_abacus', 32, 32, SVGT + '<rect x="4" y="3" width="16" height="18" rx="1.5"/><path d="M4 9h16M4 15h16"/><circle cx="9" cy="6" r="1.2" fill="#fff7e6"/><circle cx="14" cy="12" r="1.2" fill="#fff7e6"/><circle cx="10" cy="18" r="1.2" fill="#fff7e6"/></svg>')
run('tool_cart', 32, 32, SVGT + '<path d="M3 7h18l-2 8H5z"/><circle cx="8" cy="19" r="2"/><circle cx="16" cy="19" r="2"/></svg>')
run('tool_miner', 32, 32, SVGT + '<path d="M5 20h14M7 20V11a5 5 0 0 1 10 0v9"/><path d="M12 6V3"/><circle cx="12" cy="14" r="2" fill="#fff7e6"/></svg>')
run('tool_seismo', 32, 32, SVGT + '<path d="M2 12h4l2-6 3 12 3-9 2 5 2-2h4"/></svg>')
run('tool_secondwind', 32, 32, SVGT + '<path d="M3 9h11a3 3 0 1 0-3-3"/><path d="M3 15h15a3 3 0 1 1-3 3"/></svg>')
run('tool_sieve', 32, 32, SVGT + '<circle cx="12" cy="12" r="8"/><path d="M6 9h12M5 12h14M6 15h12M9 5v14M12 4v16M15 5v14"/></svg>')
run('tool_mole', 32, 32, SVGT + '<path d="M4 16c2-6 6-9 9-9 4 0 7 3 7 7"/><path d="M7 16v4M11 15v5M15 15v5"/><circle cx="16" cy="10.5" r="1" fill="#fff7e6"/></svg>')
run('tool_goldpan', 32, 32, SVGT + '<ellipse cx="12" cy="13" rx="9" ry="5"/><circle cx="9" cy="13" r="1.3" fill="#fff7e6"/><circle cx="13" cy="12" r="1" fill="#fff7e6"/><circle cx="15" cy="14" r="1" fill="#fff7e6"/></svg>')
run('marker', 40, 48, '<div style="position:absolute;left:4px;top:2px;width:32px;height:32px;border-radius:50%;background:radial-gradient(circle,rgba(255,220,120,.55),rgba(255,220,120,0) 70%)"></div>' + '<svg width="40" height="48" viewBox="0 0 40 48" style="position:absolute;left:0;top:0"><path d="M8 10 L20 30 L32 10 L26 10 L20 20 L14 10 Z" fill="#f3d57c" stroke="#7e5612" stroke-width="2" stroke-linejoin="round"/><circle cx="20" cy="40" r="4" fill="#f3d57c" stroke="#7e5612" stroke-width="1.5"/></svg>')

# ---------------------------------------------------------------- progress bar, speech bubble, glow, vignette
run('bar_track', 40, 14, abs_(1, 1, 38, 12, 'border-radius:6px;background:rgba(0,0,0,.55);box-shadow:inset 0 2px 3px rgba(0,0,0,.7),0 1px 0 rgba(255,230,170,.14)'), border=[7, 7, 7, 7])
run('bar_fill', 40, 14, abs_(1, 1, 38, 12, 'border-radius:6px;background:linear-gradient(180deg,#fff0b0 0%,#f5c64f 45%,#d98a1f 100%);box-shadow:inset 0 1px 0 rgba(255,255,255,.7)'), border=[7, 7, 7, 7])
run('bar_fill_done', 40, 14, abs_(1, 1, 38, 12, 'border-radius:6px;background:linear-gradient(180deg,#c8ffe4 0%,#4fd19c 45%,#1f8a62 100%);box-shadow:inset 0 1px 0 rgba(255,255,255,.7)'), border=[7, 7, 7, 7])
run('bubble', 64, 44, abs_(3, 2, 58, 38, 'border-radius:14px;background:linear-gradient(180deg,#fffaf0,#f3e6c8);border:1.5px solid #c9a24a;'
    'box-shadow:inset 0 -2px 0 rgba(150,110,50,.18),0 3px 4px rgba(0,0,0,.45)'), border=[16, 16, 16, 16])
run('bubble_tail', 16, 16, '<svg width="16" height="16" style="position:absolute;left:0;top:0"><path d="M16 2 L2 9 L16 14 Z" fill="#f8eed8" stroke="#c9a24a" stroke-width="1.5" stroke-linejoin="round"/><path d="M15 3.5 L15 12.5" stroke="#f8eed8" stroke-width="2.5"/></svg>')
run('glow', 96, 96, circ(48, 48, 96, 'background:radial-gradient(circle,rgba(255,255,255,.9) 0%,rgba(255,255,255,.35) 38%,rgba(255,255,255,0) 70%)'), scale=2)
run('shade_top', 40, 160, abs_(0, 0, 40, 160, 'background:linear-gradient(180deg,rgba(3,12,9,.92) 0%,rgba(3,12,9,.65) 55%,rgba(3,12,9,0) 100%)'), border=[0, 0, 0, 0], scale=2)
run('shade_bottom', 40, 220, abs_(0, 0, 40, 220, 'background:linear-gradient(0deg,rgba(3,12,9,.95) 0%,rgba(3,12,9,.75) 55%,rgba(3,12,9,0) 100%)'), border=[0, 0, 0, 0], scale=2)

# ---------------------------------------------------------------- Zhong: the Red Dragon tile, with a face
def zhong(eyes, brows, mouth_extra='', blush=True, sweat=False):
    glyph = abs_(0, 30, 54, 36, "font-family:'NotoSC',serif;font-weight:900;font-size:27px;line-height:36px;text-align:center;color:#b3261e", '中')
    out = glyph + eyes + brows + mouth_extra
    if blush:
        out += circ(9.5, 31, 8, 'background:rgba(255,120,120,.45);filter:blur(1px)') + circ(44.5, 31, 8, 'background:rgba(255,120,120,.45);filter:blur(1px)')
    if sweat:
        out += abs_(44, 6, 6, 9, 'border-radius:50% 50% 50% 50%/60% 60% 40% 40%;background:linear-gradient(180deg,#d8f1ff,#7cc4ff);transform:rotate(15deg)')
    return abs_(3, 2, 54, 70, TILE_BODY, out)

def eye(x, y, w=11, h=13, px=0, py=1, ps=5.5):
    return (bx(x, y, w, h, 'border-radius:50%;background:#fff;box-shadow:inset 0 0 0 1.2px #17181c') +
            circ(x + px, y + py, ps, 'background:#17181c') + circ(x + px - 1.2, y + py - 1.4, 1.8, 'background:#fff'))
def brow(x, y, rot, w=9):
    return bx(x, y, w, 2.4, f'border-radius:2px;background:#17181c;transform:rotate({rot}deg)')
def closed_eye(x, y):   # happy ^ eyes
    return f'<svg width="54" height="70" style="position:absolute;left:0;top:0"><path d="M{x-4.5} {y+2} Q{x} {y-4} {x+4.5} {y+2}" fill="none" stroke="#17181c" stroke-width="2.4" stroke-linecap="round"/></svg>'

run('zhong_happy', 60, 78, zhong(closed_eye(17, 18) + closed_eye(37, 18), ''), scale=4)
run('zhong_smug', 60, 78, zhong(eye(17, 19, 11, 8, 2, 1, 5) + eye(37, 19, 11, 8, 2, 1, 5), brow(17, 12, 4) + brow(37, 9.5, -12)), scale=4)
run('zhong_shock', 60, 78, zhong(eye(17, 17, 12, 15, 0, 0, 4) + eye(37, 17, 12, 15, 0, 0, 4), brow(17, 7, -10) + brow(37, 7, 10), blush=False, sweat=True), scale=4)
run('zhong_sad', 60, 78, zhong(eye(17, 20, 11, 11, 0, 2.5, 5) + eye(37, 20, 11, 11, 0, 2.5, 5), brow(17, 11.5, -16) + brow(37, 11.5, 16), blush=False), scale=4)

# wind tiles as round badges for the blind panel (reuse the faces)
for k, n in [(27, 'east'), (28, 'south'), (29, 'west'), (30, 'north')]:
    run('wind_' + n, 60, 78, abs_(3, 2, 54, 70, TILE_BODY, face(k)), scale=4)

asyncio.run(ns['main']())
