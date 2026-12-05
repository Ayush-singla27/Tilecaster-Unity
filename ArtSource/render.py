import json, asyncio, os
from playwright.async_api import async_playwright

FONT_DIR = '/home/claude/art/fonts'
OUT = '/home/claude/art/out'
GOLD = '#e2bd62'
ICON = {
 'bomb': '<circle cx="10.5" cy="14.5" r="6.8" fill="currentColor" stroke="none"/><path d="M14.2 9.6l2.2-2.2" stroke-width="3.2"/><path d="M16.6 7.2c.8-1.9 2.6-2.5 4-1.6"/><path d="M21 2.2v1.6M22.6 3.8h-1.4M19.4 3.8H18" stroke-width="1.6"/>',
 'seeker': '<circle cx="10.5" cy="10.5" r="6.5"/><path d="M15.5 15.5L21 21"/>',
 'wild': '<path d="M12 3l2.6 5.6 6.1.7-4.5 4.2 1.2 6L12 16.6 6.6 19.5l1.2-6L3.3 9.3l6.1-.7z"/>',
 'sweep': '<path d="M13 2L4 14h7l-1 8 9-12h-7z"/>',
 'shuffle': '<path d="M3 7h4l10 10h4"/><path d="M3 17h4l3-3"/><path d="M14 10l3-3h4"/><path d="M18 4l3 3-3 3"/><path d="M18 14l3 3-3 3"/>',
 'undo': '<path d="M9 14L4 9l5-5"/><path d="M4 9h11a5 5 0 010 10h-3"/>',
 'menu': '<path d="M4 7h16M4 12h16M4 17h16"/>',
 'restart': '<path d="M3 12a9 9 0 109-9"/><path d="M3 4v5h5"/>',
 'lock': '<rect x="5" y="11" width="14" height="10" rx="2"/><path d="M8 11V8a4 4 0 018 0v3"/>',
 'gear': '<circle cx="12" cy="12" r="3.2"/><path d="M12 2.5v2.6M12 18.9v2.6M21.5 12h-2.6M5.1 12H2.5M18.7 5.3l-1.8 1.8M7.1 16.9l-1.8 1.8M18.7 18.7l-1.8-1.8M7.1 7.1L5.3 5.3"/><circle cx="12" cy="12" r="6.6"/>',
 'help': '<circle cx="12" cy="12" r="9.5"/><path d="M9.3 9.2a2.8 2.8 0 015.4 1c0 1.9-2.7 2.4-2.7 4.2"/><path d="M12 17.6v.1"/>',
 'play': '<path d="M8 5.5v13l10.5-6.5z" fill="currentColor"/>',
 'pause': '<path d="M8.5 5.5v13M15.5 5.5v13"/>',
 'close': '<path d="M6 6l12 12M18 6L6 18"/>',
 'back': '<path d="M15 5l-7 7 7 7"/>',
 'next': '<path d="M9 5l7 7-7 7"/>',
 'music': '<path d="M9 18V6l11-2v12"/><circle cx="6.5" cy="18" r="2.5"/><circle cx="17.5" cy="16" r="2.5"/>',
 'sound': '<path d="M4 9.5h3.5L12 5.5v13l-4.5-4H4z"/><path d="M15.5 9a4 4 0 010 6M18 6.5a7.5 7.5 0 010 11"/>',
 'vibrate': '<rect x="8" y="4" width="8" height="16" rx="2"/><path d="M4.5 8v8M19.5 8v8M2 10.5v3M22 10.5v3"/>',
 'home': '<path d="M4 11l8-7 8 7"/><path d="M6 9.5V20h12V9.5"/><path d="M10 20v-5h4v5"/>',
 'levels': '<rect x="4" y="4" width="6.5" height="6.5" rx="1.2"/><rect x="13.5" y="4" width="6.5" height="6.5" rx="1.2"/><rect x="4" y="13.5" width="6.5" height="6.5" rx="1.2"/><rect x="13.5" y="13.5" width="6.5" height="6.5" rx="1.2"/>',
 'info': '<circle cx="12" cy="12" r="9.5"/><path d="M12 11v6M12 7.5v.1"/>',
 'hint': '<path d="M9 18h6M10 21h4"/><path d="M12 3a6 6 0 00-3.6 10.8c.7.6 1.1 1.3 1.1 2.2h5c0-.9.4-1.6 1.1-2.2A6 6 0 0012 3z"/>',
 'snow': '<path d="M12 2v20M3.3 7l17.4 10M3.3 17L20.7 7"/><path d="M9.5 3.8L12 6l2.5-2.2M9.5 20.2L12 18l2.5 2.2M4 10.2l3.3-.6L6 6.5M20 13.8l-3.3.6 1.3 3.1M4 13.8l3.3.6L6 17.5M20 10.2l-3.3-.6L18 6.5"/>',
}
def svg(name, size, color, sw=2):
    return f'<svg width="{size}" height="{size}" viewBox="0 0 24 24" fill="none" stroke="{color}" stroke-width="{sw}" stroke-linecap="round" stroke-linejoin="round" style="display:block;color:{color}">{ICON[name]}</svg>'

ABIL = {'bomb': ('#ff9a6b', '#c9381a', '#ff7a45'), 'seeker': ('#c4adff', '#5a37c9', '#9b7bff'),
        'wild': ('#ffe08a', '#c98a0c', '#f5b83a'), 'sweep': ('#7fe6f2', '#11899d', '#36c6da')}

assets = []   # dict(name, w, h, scale, ppu, html, border=[l,b,r,t] css px, pivot=[x,y])
def add(name, w, h, scale, html, border=None, pivot=(0.5, 0.5), folder='ui'):
    assets.append(dict(name=f'{folder}/{name}', w=w, h=h, scale=scale, html=html, border=border, pivot=list(pivot)))

def abs_(x, y, w, h, style, inner=''):
    return f'<div style="position:absolute;left:{x}px;top:{y}px;width:{w}px;height:{h}px;box-sizing:border-box;{style}">{inner}</div>'

# ------------------------------------------------------------------ tiles (world, scale 4, ppu 200)
PIPS = {1:[[1,1]],2:[[1,0],[1,2]],3:[[0,0],[1,1],[2,2]],4:[[0,0],[2,0],[0,2],[2,2]],5:[[0,0],[2,0],[1,1],[0,2],[2,2]],6:[[0,0],[2,0],[0,1],[2,1],[0,2],[2,2]],7:[[0,0],[2,0],[0,1],[1,1],[2,1],[0,2],[2,2]],8:[[0,0],[2,0],[0,1],[2,1],[0,2],[2,2],[0,3],[2,3]],9:[[0,0],[1,0],[2,0],[0,1],[1,1],[2,1],[0,2],[1,2],[2,2]]}
def pip(n, c, r): return (13 + c * 14, 11 + r * 16) if n == 8 else (13 + c * 14, 15 + r * 20)
def circ(x, y, s, st, inner=''): return abs_(x - s / 2, y - s / 2, s, s, 'border-radius:50%;' + st, inner)
def bx(x, y, w, h, st): return abs_(x - w / 2, y - h / 2, w, h, st)
CN = ['', '一', '二', '三', '四', '五', '六', '七', '八', '九']
SERIF = "font-family:'NotoSC',serif;font-weight:800;"

def face(kind):
    if kind < 9:
        n = kind + 1
        if n == 1: return circ(27, 35, 32, 'background:radial-gradient(circle,#b3261e 0 17%,#fffaf0 18% 30%,#1d4f91 31% 50%,#fffaf0 51% 60%,#2e7d4f 61% 100%);box-shadow:inset 0 -1px 1px rgba(0,0,0,.25)')
        out = ''
        for i, (c, r) in enumerate(PIPS[n]):
            x, y = pip(n, c, r)
            col = '#b3261e' if (n == 5 and i == 2) or (n == 7 and i == 3) or (n == 9 and i in (3, 4, 5)) else '#1d4f91'
            if n == 3 and i == 1: col = '#b3261e'
            if n == 6 and r > 0: col = '#b3261e'
            s = 11 if n == 8 else 12.5
            out += circ(x, y, s, f'background:radial-gradient(circle,{col} 0 22%,#fffaf0 23% 40%,{col} 41% 100%);box-shadow:inset 0 -0.6px 0.6px rgba(0,0,0,.3)')
        return out
    if kind < 18:
        n = kind - 8
        stick = lambda x, y, w, h: bx(x, y, w, h, 'border-radius:3px;background:linear-gradient(90deg,#0f5233,#33a86d 45%,#5fd194 55%,#0f5233)') + bx(x, y, w + 1, 1.4, 'background:#0b3f27;border-radius:1px')
        if n == 1:
            return bx(27, 35, 12, 42, 'border-radius:6px;background:linear-gradient(90deg,#0f5233,#33a86d 45%,#5fd194 55%,#0f5233)') + bx(27, 25, 14, 2, 'background:#0b3f27') + bx(27, 45, 14, 2, 'background:#0b3f27') + circ(27, 15, 6, 'background:#b3261e')
        out = ''
        for i, (c, r) in enumerate(PIPS[n]):
            x, y = pip(n, c, r)
            out += stick(x, y, 6.5, 14 if n == 8 else 17.5)
        if n in (5, 7, 9):  # one red stick for variety
            c, r = PIPS[n][len(PIPS[n]) // 2]; x, y = pip(n, c, r)
            out += bx(x, y, 6.5, 17.5, 'border-radius:3px;background:linear-gradient(90deg,#7a1712,#d9473d 50%,#7a1712)')
        return out
    if kind < 27:
        n = kind - 17
        return (abs_(0, 3, 54, 28, SERIF + 'font-size:22px;line-height:28px;text-align:center;color:#17181c', CN[n]) +
                abs_(0, 30, 54, 34, SERIF + 'font-size:27px;line-height:34px;text-align:center;color:#b3261e', '萬'))
    if kind < 31:
        return abs_(0, 13, 54, 44, SERIF + 'font-size:36px;line-height:44px;text-align:center;color:#141b2d', '東南西北'[kind - 27])
    d = kind - 31
    if d == 0: return abs_(0, 12, 54, 46, SERIF + 'font-weight:900;font-size:38px;line-height:46px;text-align:center;color:#b3261e', '中')
    if d == 1: return abs_(0, 12, 54, 46, SERIF + 'font-weight:900;font-size:36px;line-height:46px;text-align:center;color:#1f7a4d', '發')
    return bx(27, 35, 34, 46, 'border:3px solid #1d4f91;border-radius:4px;box-shadow:inset 0 0 0 3px #fffaf0,inset 0 0 0 5px #1d4f91')

TILE_BODY = 'border-radius:8px;background:linear-gradient(155deg,#fffdf7 0%,#f7eedb 65%,#ecdcbc 100%);border:1px solid #eadfc6;box-shadow:inset 0 1px 0 #fff,inset 0 -2px 3px rgba(150,110,50,.14),3px 4px 0 #c99b5c,4px 6px 0 #8f6a3a;overflow:hidden;'
for k in range(34):
    add(f'tile_{k:02d}', 60, 78, 4, abs_(0, 0, 54, 70, TILE_BODY, face(k)), pivot=(27 / 60, 1 - 35 / 78), folder='tiles')
add('tile_glow', 94, 110, 4, abs_(20, 20, 54, 70, 'border-radius:9px;box-shadow:0 0 0 2.5px #fff,0 0 12px 5px rgba(255,255,255,.85)'), folder='tiles')
add('tile_shadow', 90, 106, 4, abs_(18, 18, 54, 70, 'border-radius:10px;background:rgba(0,0,0,.6);filter:blur(6px)'), folder='tiles')
add('tile_tint', 60, 78, 4, abs_(0, 0, 54, 70, 'border-radius:8px;background:#fff'), pivot=(27 / 60, 1 - 35 / 78), folder='tiles')
for a, c in ABIL.items():
    add(f'badge_{a}', 30, 30, 4, circ(15, 15, 25, f'display:flex;align-items:center;justify-content:center;background:radial-gradient(circle at 35% 30%,{c[0]},{c[1]});border:2px solid #f5d06b;box-shadow:0 1.5px 3px rgba(0,0,0,.55)', svg(a, 14, '#fff', 2.4)), folder='tiles')
add('fx_spark', 24, 24, 4, bx(12, 12, 20, 20, 'background:radial-gradient(circle,#fff 0 15%,#ffe9a8 30%,#f5c64f 60%);clip-path:polygon(50% 0,60% 40%,100% 50%,60% 60%,50% 100%,40% 60%,0 50%,40% 40%)'), folder='tiles')
add('fx_ring', 128, 128, 2, circ(64, 64, 104, 'border:7px solid #ffd27a;box-shadow:0 0 14px 4px #ff9a45,inset 0 0 14px 4px #ff9a45'), folder='tiles')
add('fx_flash', 128, 128, 2, circ(64, 64, 120, 'background:radial-gradient(circle,rgba(255,240,200,1) 0,rgba(255,170,80,.7) 35%,rgba(255,120,40,0) 70%)'), folder='tiles')

# ------------------------------------------------------------------ UI (scale 3, ppu 300)
add('bg', 390, 844, 2, abs_(0, 0, 390, 844,
    "background:radial-gradient(ellipse 120% 70% at 50% 40%,rgba(255,255,255,.07),rgba(0,0,0,0) 60%),radial-gradient(ellipse 90% 60% at 50% 42%,#14614b 0%,#0b3f31 55%,#052219 100%)"),
    folder='ui')
assets[-1]['html'] += abs_(0, 0, 390, 844, "opacity:.22;mix-blend-mode:overlay;background-image:url(\"data:image/svg+xml;utf8,<svg xmlns='http://www.w3.org/2000/svg' width='220' height='220'><filter id='n'><feTurbulence type='fractalNoise' baseFrequency='.9' numOctaves='2' stitchTiles='stitch'/><feColorMatrix values='0 0 0 0 .5  0 0 0 0 .5  0 0 0 0 .5  0 0 0 1 0'/></filter><rect width='100%' height='100%' filter='url(%23n)'/></svg>\")")
assets[-1]['html'] += abs_(0, 0, 390, 844, "background:radial-gradient(ellipse 75% 60% at 50% 45%,rgba(0,0,0,0) 55%,rgba(0,0,0,.45) 100%)")

add('hud_panel', 120, 84, 3, abs_(0, 0, 120, 84, 'border-radius:20px;background:linear-gradient(180deg,rgba(3,20,15,.9),rgba(3,20,15,.7));border:1px solid rgba(226,189,98,.55);box-shadow:inset 0 1px 0 rgba(255,255,255,.08)'), border=[22, 22, 22, 22])
for n in ('menu', 'restart'):
    add(f'hud_{n}', 46, 46, 3, circ(23, 23, 46, f'display:flex;align-items:center;justify-content:center;border:1.5px solid rgba(226,189,98,.75);background:radial-gradient(circle at 40% 30%,#173f33,#061611)', svg(n, 20, GOLD)))
add('bar_track', 12, 6, 3, abs_(0, 0, 12, 6, 'border-radius:3px;background:rgba(255,255,255,.14)'), border=[3, 3, 3, 3])
add('bar_fill', 12, 6, 3, abs_(0, 0, 12, 6, 'border-radius:3px;background:linear-gradient(180deg,#f7dc8a,#c9962e)'), border=[3, 3, 3, 3])
add('tray_panel', 140, 150, 3, abs_(0, 0, 140, 150, 'border-radius:26px;background:linear-gradient(180deg,#12382d 0%,#0a231b 100%);border:1px solid rgba(226,189,98,.6);box-shadow:inset 0 1px 0 rgba(255,255,255,.10),inset 0 -12px 24px rgba(0,0,0,.35)'), border=[30, 30, 30, 30])
add('divider', 4, 84, 3, abs_(1, 0, 2, 84, 'background:linear-gradient(180deg,rgba(226,189,98,0),rgba(226,189,98,.55),rgba(226,189,98,0))'))
CARD = 'border-radius:9px;background:linear-gradient(155deg,#fffdf7 0%,#f6edd9 70%,#ead9b8 100%);border:1px solid #e9dcc0;box-shadow:inset 0 1px 0 #fff,3px 4px 0 #c99b5c,4px 6px 0 #8f6a3a;'
for a, c in ABIL.items():
    medal = circ(29, 38, 40, f'display:flex;align-items:center;justify-content:center;background:radial-gradient(circle at 35% 30%,{c[0]},{c[1]});box-shadow:inset 0 -3px 0 rgba(0,0,0,.2),0 2px 4px rgba(0,0,0,.25)', svg(a, 22, '#fff', 2.4))
    add(f'card_{a}', 64, 84, 3, abs_(0, 0, 58, 76, CARD) + medal, pivot=(29 / 64, 1 - 38 / 84))
    add(f'card_empty_{a}', 64, 84, 3, abs_(0, 0, 58, 76, 'border-radius:9px;border:1.5px dashed rgba(226,189,98,.6);background:rgba(255,255,255,.035);display:flex;align-items:center;justify-content:center', svg(a, 28, 'rgba(226,189,98,.5)', 1.8)), pivot=(29 / 64, 1 - 38 / 84))
add('card_back', 64, 84, 3, abs_(0, 0, 58, 76, 'border-radius:9px;background:#e9dcbf;border:1px solid #c9ab76;box-shadow:2px 3px 0 #a9824a'), pivot=(29 / 64, 1 - 38 / 84))
add('card_glow', 98, 116, 3, abs_(20, 20, 58, 76, 'border-radius:10px;box-shadow:0 0 0 3px #fff,0 0 20px 6px rgba(255,255,255,.8)'))
add('chip_gold', 24, 24, 3, abs_(0, 0, 24, 24, 'border-radius:12px;background:linear-gradient(180deg,#f7dc8a,#c9962e);border:1.5px solid #6e4f12'), border=[11, 11, 11, 11])
add('chip_dark', 32, 16, 3, abs_(0, 0, 32, 16, 'border-radius:8px;background:#0a231b;border:1px solid rgba(226,189,98,.5)'), border=[7, 7, 7, 7])
for t in ('undo', 'shuffle'):
    add(f'tool_{t}', 44, 44, 3, circ(22, 22, 44, f'display:flex;align-items:center;justify-content:center;border:1.5px solid rgba(226,189,98,.8);background:radial-gradient(circle at 40% 30%,#1d4a3c,#081a14)', svg(t, 20, '#e9d391')))
add('banner', 342, 44, 3, abs_(0, 0, 342, 44, 'border-radius:22px;background:linear-gradient(90deg,rgba(255,255,255,0),rgba(255,255,255,.62) 20%,rgba(255,255,255,.62) 80%,rgba(255,255,255,0))'))
add('toast', 60, 36, 3, abs_(0, 0, 60, 36, 'border-radius:18px;background:rgba(3,20,15,.88);border:1px solid rgba(226,189,98,.6)'), border=[17, 17, 17, 17])
add('panel_card', 120, 120, 3, abs_(0, 0, 120, 120, 'border-radius:26px;background:linear-gradient(180deg,#14402f,#0a231b);border:1.5px solid rgba(226,189,98,.85);box-shadow:inset 0 0 0 6px #0d2c22,inset 0 0 0 7px rgba(226,189,98,.35)'), border=[32, 32, 32, 32])
add('btn_gold', 120, 52, 3, abs_(0, 0, 120, 52, 'border-radius:26px;background:linear-gradient(180deg,#fbe39a 0%,#e2b552 45%,#b9862a 100%);border:1.5px solid #6e4f12;box-shadow:inset 0 1px 0 rgba(255,255,255,.6),inset 0 -2px 0 rgba(0,0,0,.15)'), border=[26, 25, 26, 25])
add('btn_dark', 120, 52, 3, abs_(0, 0, 120, 52, 'border-radius:26px;background:rgba(4,22,17,.75);border:1.5px solid rgba(226,189,98,.75)'), border=[26, 25, 26, 25])
STAR = 'clip-path:polygon(50% 2%,61.5% 36%,97% 36%,68% 57%,79% 92%,50% 71%,21% 92%,32% 57%,3% 36%,38.5% 36%)'
add('star_full', 48, 48, 3, bx(24, 24, 46, 46, 'background:#7a5410;' + STAR) + bx(24, 25, 38, 38, 'background:linear-gradient(180deg,#fff3c4,#f5c94f 50%,#c98f1f);' + STAR))
add('star_empty', 48, 48, 3, bx(24, 24, 46, 46, 'background:rgba(226,189,98,.45);' + STAR) + bx(24, 25, 38, 38, 'background:#0b281f;' + STAR))
add('level_tile', 84, 104, 3, abs_(0, 0, 76, 96, 'border-radius:11px;background:linear-gradient(155deg,#fffdf7 0%,#f6edd9 70%,#ead9b8 100%);border:1px solid #e9dcc0;box-shadow:inset 0 1px 0 #fff,4px 5px 0 #c99b5c,5px 7px 0 #8f6a3a'), pivot=(38 / 84, 1 - 48 / 104))
add('level_tile_locked', 84, 104, 3, abs_(0, 0, 76, 96, 'border-radius:11px;background:linear-gradient(180deg,#123a2e,#0a231b);border:1.5px dashed rgba(226,189,98,.45);display:flex;align-items:center;justify-content:center', svg('lock', 26, 'rgba(226,189,98,.55)', 1.8)), pivot=(38 / 84, 1 - 48 / 104))
add('ornament', 220, 14, 3, abs_(0, 6, 96, 2, 'background:linear-gradient(90deg,rgba(226,189,98,0),#e2bd62)') + bx(110, 7, 9, 9, 'background:#e2bd62;transform:rotate(45deg)') + abs_(124, 6, 96, 2, 'background:linear-gradient(90deg,#e2bd62,rgba(226,189,98,0))'))
add('dot_white', 8, 8, 3, circ(4, 4, 8, 'background:#fff'), border=None)


# ------------------------------------------------------------------ menus (v4)
for n in ('gear','help','play','pause','close','back','next','music','sound','vibrate','home','levels','info','undo','shuffle','restart','menu','lock'):
    add(f'icon_{n}', 24, 24, 4, svg(n, 24, '#ffffff', 2), folder='ui')
add('btn_round', 46, 46, 3, circ(23, 23, 46, 'border:1.5px solid rgba(226,189,98,.75);background:radial-gradient(circle at 40% 30%,#173f33,#061611)'))
add('btn_round_gold', 64, 64, 3, circ(32, 32, 64, 'background:radial-gradient(circle at 40% 30%,#fff0b8,#e2b552 55%,#a8761c);border:2px solid #6e4f12;box-shadow:inset 0 2px 0 rgba(255,255,255,.55),inset 0 -3px 0 rgba(0,0,0,.18)'))
add('toggle_off', 52, 30, 3, abs_(0, 0, 52, 30, 'border-radius:15px;background:#071a14;border:1.5px solid rgba(226,189,98,.55)'))
add('toggle_on', 52, 30, 3, abs_(0, 0, 52, 30, 'border-radius:15px;background:linear-gradient(180deg,#f7dc8a,#c9962e);border:1.5px solid #6e4f12'))
add('toggle_knob', 26, 26, 3, circ(13, 13, 24, 'background:radial-gradient(circle at 40% 30%,#ffffff,#efe2c3);box-shadow:0 1px 2px rgba(0,0,0,.45)'))
add('plaque', 120, 40, 3, abs_(0, 0, 120, 40, 'border-radius:12px;background:linear-gradient(180deg,#1a4a3a,#0b281f);border:1.5px solid rgba(226,189,98,.8);box-shadow:inset 0 0 0 4px #0c2a21,inset 0 0 0 5px rgba(226,189,98,.3)'), border=[18, 18, 18, 18])
add('row_bg', 60, 52, 3, abs_(0, 0, 60, 52, 'border-radius:14px;background:rgba(255,255,255,.04);border:1px solid rgba(226,189,98,.25)'), border=[14, 14, 14, 14])
add('page_dot', 10, 10, 3, circ(5, 5, 8, 'background:#fff'))
add('vignette_top', 390, 140, 2, abs_(0, 0, 390, 140, 'background:linear-gradient(180deg,rgba(2,14,10,.85),rgba(2,14,10,0))'))
# tutorial art: free vs blocked mini diagram
mini = lambda x, y, k, dim=False: abs_(x, y, 54, 70, TILE_BODY + ('filter:brightness(.72);' if dim else ''), face(k))
add('tut_free', 200, 100, 3, mini(8, 14, 28) + mini(68, 14, 30, True) + mini(128, 14, 28) + abs_(14, 4, 42, 4, 'background:#7be08a;border-radius:2px') + abs_(134, 4, 42, 4, 'background:#7be08a;border-radius:2px'))
add('tut_stack', 160, 110, 3, mini(20, 30, 4, True) + mini(74, 30, 13, True) + mini(41, 14, 31) )

# ------------------------------------------------------------------ v6: ice, hint
ICE = ('border-radius:8px;background:linear-gradient(160deg,rgba(225,245,255,.78) 0%,rgba(160,210,245,.55) 45%,rgba(120,185,235,.62) 100%);'
       'border:1.5px solid rgba(240,252,255,.95);box-shadow:inset 0 0 6px 2px rgba(255,255,255,.75),inset 0 -6px 10px rgba(90,160,220,.35)')
crack = ('<svg width="54" height="70" viewBox="0 0 54 70" style="position:absolute;left:0;top:0" fill="none" stroke="rgba(255,255,255,.95)" stroke-width="1.2" stroke-linecap="round">'
         '<path d="M6 10l9 8 4-3 7 9"/><path d="M48 58l-8-7-5 4-6-8"/><path d="M40 8l-3 9 5 4"/><path d="M8 52l7-3 2 6"/></svg>')
add('tile_ice', 60, 78, 4, abs_(0, 0, 54, 70, ICE, crack + abs_(36, 4, 14, 14, '', svg('snow', 14, 'rgba(255,255,255,.95)', 2))), pivot=(27 / 60, 1 - 35 / 78), folder='tiles')
add('fx_shard', 20, 20, 4, bx(10, 10, 14, 18, 'background:linear-gradient(160deg,#ffffff,#9fd4f5);clip-path:polygon(50% 0,100% 40%,70% 100%,10% 80%,0 30%)'), folder='tiles')
add('hud_hint', 46, 46, 3, circ(23, 23, 46, 'display:flex;align-items:center;justify-content:center;border:1.5px solid rgba(226,189,98,.75);background:radial-gradient(circle at 40% 30%,#173f33,#061611)', svg('hint', 20, GOLD)))
add('icon_hint', 24, 24, 4, svg('hint', 24, '#ffffff', 2), folder='ui')
add('tut_ice', 200, 100, 3, mini(10, 14, 31) + abs_(70, 14, 54, 70, '', abs_(0, 0, 54, 70, TILE_BODY, face(27)) + abs_(0, 0, 54, 70, ICE, crack)) + mini(130, 14, 31) )

# ------------------------------------------------------------------ v7: rewarded-ad icon (video with play triangle)
AD_SVG = ('<svg width="24" height="24" viewBox="0 0 24 24" style="position:absolute;left:0;top:0">'
          '<rect x="2" y="5" width="20" height="14" rx="3.5" fill="none" stroke="%s" stroke-width="2"/>'
          '<path d="M10 9.2v5.6l4.8-2.8z" fill="%s"/></svg>')
add('icon_ad', 24, 24, 4, AD_SVG % ('#2b1d0c', '#2b1d0c'), folder='ui')
add('icon_ad_light', 24, 24, 4, AD_SVG % ('#f5d06b', '#f5d06b'), folder='ui')


# ------------------------------------------------------------------ v9: Tilecaster "Journey" main menu
def mountains():
    far = "0,470 30,430 62,452 98,392 128,420 160,380 196,425 232,388 270,436 300,404 334,430 362,396 390,420 390,560 0,560"
    mid = "0,505 40,470 70,486 104,438 140,478 178,452 214,490 252,446 290,480 326,458 360,488 390,470 390,600 0,600"
    near = "0,570 50,540 110,556 170,528 230,552 290,532 350,556 390,542 390,640 0,640"
    pag = ""   # pagoda on the mid ridge
    x, y = 104, 438
    for i, (w, h) in enumerate([(34, 8), (28, 7), (22, 6), (16, 5)]):
        top = y - 14 - i * 15
        pag += f'<polygon points="{x-w/2-4},{top+h} {x+w/2+4},{top+h} {x+w/2-2},{top} {x-w/2+2},{top}" fill="#0f3a31"/>'
        pag += f'<rect x="{x-w/2+4}" y="{top+h}" width="{w-8}" height="{15-h}" fill="#123f35"/>'
        pag += f'<rect x="{x-1.6}" y="{top+h+2.5}" width="3.2" height="4" fill="#ffc46b" opacity="{0.9 - i*0.15:.2f}"/>'
    pag += f'<rect x="{x-0.8}" y="{y-14-4*15-10}" width="1.6" height="12" fill="#0f3a31"/>'
    return f"""<svg width="390" height="844" viewBox="0 0 390 844" style="position:absolute;left:0;top:0">
<defs>
 <linearGradient id="sky" x1="0" y1="0" x2="0" y2="1">
  <stop offset="0" stop-color="#061722"/><stop offset=".28" stop-color="#0c2f3b"/><stop offset=".44" stop-color="#1b5552"/>
  <stop offset=".52" stop-color="#7a7a52"/><stop offset=".57" stop-color="#d9995a"/><stop offset=".62" stop-color="#2a5a4c"/><stop offset="1" stop-color="#04140f"/>
 </linearGradient>
 <radialGradient id="moonglow" cx=".5" cy=".5" r=".5"><stop offset="0" stop-color="#fff1c9" stop-opacity=".55"/><stop offset=".35" stop-color="#ffe3a0" stop-opacity=".18"/><stop offset="1" stop-color="#ffe3a0" stop-opacity="0"/></radialGradient>
 <radialGradient id="sun" cx=".5" cy=".5" r=".5"><stop offset="0" stop-color="#ffc77a" stop-opacity=".75"/><stop offset="1" stop-color="#ff9a4a" stop-opacity="0"/></radialGradient>
 <linearGradient id="far" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#3f7d70"/><stop offset="1" stop-color="#1c4c43"/></linearGradient>
 <linearGradient id="mid" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#1f5a4f"/><stop offset="1" stop-color="#0f3a31"/></linearGradient>
 <linearGradient id="near" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#0e3329"/><stop offset="1" stop-color="#06201a"/></linearGradient>
 <linearGradient id="ground" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#071f19"/><stop offset="1" stop-color="#030e0b"/></linearGradient>
 <filter id="blur"><feGaussianBlur stdDeviation="9"/></filter>
</defs>
<rect width="390" height="844" fill="url(#sky)"/>
<circle cx="128.1" cy="54.0" r="0.5" fill="#fff6dc" opacity="0.30"/><circle cx="208.6" cy="123.8" r="0.5" fill="#fff6dc" opacity="0.84"/><circle cx="86.6" cy="32.9" r="1.0" fill="#fff6dc" opacity="0.30"/><circle cx="39.5" cy="143.0" r="1.3" fill="#fff6dc" opacity="0.33"/><circle cx="89.8" cy="208.9" r="0.5" fill="#fff6dc" opacity="0.63"/><circle cx="155.7" cy="322.3" r="0.5" fill="#fff6dc" opacity="0.61"/><circle cx="55.6" cy="141.2" r="1.3" fill="#fff6dc" opacity="0.33"/><circle cx="122.2" cy="270.2" r="0.6" fill="#fff6dc" opacity="0.32"/><circle cx="222.1" cy="66.1" r="0.5" fill="#fff6dc" opacity="0.61"/><circle cx="28.9" cy="24.4" r="0.6" fill="#fff6dc" opacity="0.57"/><circle cx="207.1" cy="257.6" r="1.0" fill="#fff6dc" opacity="0.63"/><circle cx="177.2" cy="102.4" r="0.6" fill="#fff6dc" opacity="0.70"/><circle cx="97.8" cy="191.7" r="1.3" fill="#fff6dc" opacity="0.57"/><circle cx="135.5" cy="150.9" r="1.3" fill="#fff6dc" opacity="0.89"/><circle cx="49.9" cy="140.9" r="0.8" fill="#fff6dc" opacity="0.35"/><circle cx="190.8" cy="17.7" r="0.5" fill="#fff6dc" opacity="0.75"/><circle cx="222.7" cy="289.5" r="0.8" fill="#fff6dc" opacity="0.47"/><circle cx="138.1" cy="166.4" r="1.0" fill="#fff6dc" opacity="0.29"/><circle cx="40.6" cy="92.7" r="0.5" fill="#fff6dc" opacity="0.29"/><circle cx="271.6" cy="215.3" r="1.0" fill="#fff6dc" opacity="0.43"/><circle cx="151.6" cy="222.3" r="0.5" fill="#fff6dc" opacity="0.86"/><circle cx="140.1" cy="203.5" r="1.0" fill="#fff6dc" opacity="0.29"/><circle cx="296.9" cy="47.0" r="0.6" fill="#fff6dc" opacity="0.51"/><circle cx="353.4" cy="166.4" r="0.6" fill="#fff6dc" opacity="0.54"/><circle cx="213.8" cy="292.1" r="1.0" fill="#fff6dc" opacity="0.81"/><circle cx="110.8" cy="140.0" r="0.8" fill="#fff6dc" opacity="0.69"/><circle cx="149.6" cy="80.0" r="0.5" fill="#fff6dc" opacity="0.36"/><circle cx="93.1" cy="80.8" r="1.0" fill="#fff6dc" opacity="0.79"/><circle cx="74.3" cy="96.6" r="0.6" fill="#fff6dc" opacity="0.52"/><circle cx="145.3" cy="189.1" r="0.6" fill="#fff6dc" opacity="0.70"/><circle cx="200.9" cy="205.7" r="0.5" fill="#fff6dc" opacity="0.55"/><circle cx="336.0" cy="314.4" r="1.3" fill="#fff6dc" opacity="0.51"/><circle cx="156.6" cy="38.6" r="1.0" fill="#fff6dc" opacity="0.29"/><circle cx="30.6" cy="72.8" r="0.6" fill="#fff6dc" opacity="0.32"/><circle cx="233.3" cy="38.3" r="1.3" fill="#fff6dc" opacity="0.35"/><circle cx="43.6" cy="123.2" r="0.5" fill="#fff6dc" opacity="0.30"/><circle cx="84.0" cy="127.3" r="0.8" fill="#fff6dc" opacity="0.87"/><circle cx="233.9" cy="159.1" r="0.5" fill="#fff6dc" opacity="0.80"/><circle cx="382.4" cy="156.4" r="1.0" fill="#fff6dc" opacity="0.45"/><circle cx="59.8" cy="248.6" r="0.8" fill="#fff6dc" opacity="0.56"/><circle cx="268.0" cy="172.8" r="0.6" fill="#fff6dc" opacity="0.87"/><circle cx="205.7" cy="52.6" r="1.3" fill="#fff6dc" opacity="0.84"/><circle cx="293.1" cy="101.9" r="0.5" fill="#fff6dc" opacity="0.70"/><circle cx="104.2" cy="124.2" r="0.6" fill="#fff6dc" opacity="0.48"/><circle cx="89.7" cy="181.0" r="1.3" fill="#fff6dc" opacity="0.46"/><circle cx="89.8" cy="268.7" r="0.6" fill="#fff6dc" opacity="0.77"/><circle cx="316.0" cy="245.5" r="0.6" fill="#fff6dc" opacity="0.38"/><circle cx="192.3" cy="242.6" r="0.5" fill="#fff6dc" opacity="0.76"/><circle cx="184.5" cy="67.9" r="1.3" fill="#fff6dc" opacity="0.87"/><circle cx="174.9" cy="309.5" r="0.8" fill="#fff6dc" opacity="0.87"/><circle cx="143.6" cy="76.7" r="0.6" fill="#fff6dc" opacity="0.56"/><circle cx="133.3" cy="161.9" r="1.3" fill="#fff6dc" opacity="0.80"/><circle cx="187.2" cy="217.2" r="0.5" fill="#fff6dc" opacity="0.79"/><circle cx="50.6" cy="131.3" r="0.6" fill="#fff6dc" opacity="0.56"/><circle cx="72.8" cy="261.5" r="0.8" fill="#fff6dc" opacity="0.31"/><circle cx="364.5" cy="239.6" r="1.0" fill="#fff6dc" opacity="0.51"/><circle cx="364.8" cy="240.6" r="0.6" fill="#fff6dc" opacity="0.90"/><circle cx="15.5" cy="197.0" r="1.0" fill="#fff6dc" opacity="0.77"/><circle cx="60.5" cy="273.6" r="1.0" fill="#fff6dc" opacity="0.68"/><circle cx="138.2" cy="183.3" r="0.6" fill="#fff6dc" opacity="0.26"/><circle cx="308.8" cy="241.1" r="0.5" fill="#fff6dc" opacity="0.59"/><circle cx="359.8" cy="146.0" r="0.6" fill="#fff6dc" opacity="0.79"/><circle cx="85.2" cy="86.8" r="0.8" fill="#fff6dc" opacity="0.58"/><circle cx="295.2" cy="110.9" r="1.3" fill="#fff6dc" opacity="0.52"/><circle cx="54.8" cy="300.8" r="0.8" fill="#fff6dc" opacity="0.83"/><circle cx="256.7" cy="269.9" r="1.3" fill="#fff6dc" opacity="0.52"/><circle cx="353.7" cy="168.0" r="1.3" fill="#fff6dc" opacity="0.35"/><circle cx="199.0" cy="288.7" r="0.6" fill="#fff6dc" opacity="0.65"/><circle cx="299.9" cy="53.7" r="0.6" fill="#fff6dc" opacity="0.56"/><circle cx="280.6" cy="185.9" r="0.8" fill="#fff6dc" opacity="0.69"/><circle cx="206.7" cy="161.8" r="0.5" fill="#fff6dc" opacity="0.82"/><circle cx="26.6" cy="67.2" r="0.5" fill="#fff6dc" opacity="0.75"/><circle cx="197.9" cy="187.6" r="0.5" fill="#fff6dc" opacity="0.54"/><circle cx="237.8" cy="169.3" r="1.3" fill="#fff6dc" opacity="0.38"/><circle cx="110.3" cy="170.2" r="1.0" fill="#fff6dc" opacity="0.58"/><circle cx="99.1" cy="175.0" r="0.8" fill="#fff6dc" opacity="0.85"/><circle cx="344.2" cy="70.8" r="1.0" fill="#fff6dc" opacity="0.34"/><circle cx="51.2" cy="148.7" r="0.5" fill="#fff6dc" opacity="0.69"/><circle cx="167.8" cy="74.1" r="0.8" fill="#fff6dc" opacity="0.76"/><circle cx="345.9" cy="55.2" r="0.8" fill="#fff6dc" opacity="0.34"/><circle cx="340.5" cy="319.5" r="0.6" fill="#fff6dc" opacity="0.74"/><circle cx="40.8" cy="292.6" r="0.6" fill="#fff6dc" opacity="0.89"/><circle cx="321.3" cy="57.5" r="1.0" fill="#fff6dc" opacity="0.90"/><circle cx="158.4" cy="141.9" r="0.8" fill="#fff6dc" opacity="0.46"/><circle cx="279.4" cy="11.3" r="1.3" fill="#fff6dc" opacity="0.55"/><circle cx="272.2" cy="129.9" r="1.3" fill="#fff6dc" opacity="0.66"/><circle cx="199.7" cy="25.9" r="0.6" fill="#fff6dc" opacity="0.88"/><circle cx="44.8" cy="91.3" r="0.5" fill="#fff6dc" opacity="0.84"/><circle cx="74.0" cy="250.6" r="1.0" fill="#fff6dc" opacity="0.80"/><circle cx="261.9" cy="312.5" r="1.0" fill="#fff6dc" opacity="0.35"/>
<circle cx="306" cy="104" r="120" fill="url(#moonglow)"/>
<circle cx="306" cy="104" r="30" fill="#f8ebc8"/><circle cx="296" cy="96" r="5" fill="#e9d8ae" opacity=".6"/><circle cx="314" cy="114" r="3.5" fill="#e9d8ae" opacity=".5"/>
<ellipse cx="195" cy="455" rx="260" ry="70" fill="url(#sun)"/>
<polygon points="{far}" fill="url(#far)" opacity=".85"/>
<rect x="-20" y="455" width="430" height="40" fill="#cfe9df" opacity=".16" filter="url(#blur)"/>
<polygon points="{mid}" fill="url(#mid)"/>
{pag}
<rect x="-20" y="525" width="430" height="36" fill="#cfe9df" opacity=".12" filter="url(#blur)"/>
<polygon points="{near}" fill="url(#near)"/><polygon points="334.0,535.9 327.7,554.0 340.3,554.0" fill="#082a21"/><polygon points="261.8,534.6 258.1,545.2 265.5,545.2" fill="#082a21"/><polygon points="335.6,536.8 329.5,554.6 341.8,554.6" fill="#082a21"/><polygon points="352.8,544.8 347.9,559.1 357.8,559.1" fill="#082a21"/><polygon points="278.4,528.7 274.6,539.7 282.2,539.7" fill="#082a21"/><polygon points="324.3,535.5 319.4,549.8 329.3,549.8" fill="#082a21"/><polygon points="111.1,549.5 107.8,559.2 114.5,559.2" fill="#082a21"/><polygon points="333.0,535.5 326.8,553.6 339.3,553.6" fill="#082a21"/><polygon points="34.5,537.2 28.9,553.5 40.2,553.5" fill="#082a21"/><polygon points="160.1,526.0 156.5,536.4 163.7,536.4" fill="#082a21"/><polygon points="114.6,542.0 109.0,558.1 120.2,558.1" fill="#082a21"/><polygon points="340.4,546.4 337.1,555.9 343.7,555.9" fill="#082a21"/><polygon points="239.7,543.0 236.4,552.5 243.0,552.5" fill="#082a21"/><polygon points="280.2,527.1 276.0,539.2 284.4,539.2" fill="#082a21"/><polygon points="343.6,539.8 337.3,557.8 349.8,557.8" fill="#082a21"/><polygon points="197.1,525.1 190.8,543.2 203.4,543.2" fill="#082a21"/><polygon points="120.8,544.9 117.4,554.7 124.2,554.7" fill="#082a21"/><polygon points="233.9,545.0 230.7,554.4 237.2,554.4" fill="#082a21"/><polygon points="77.0,538.4 72.5,551.2 81.4,551.2" fill="#082a21"/><polygon points="238.1,542.6 234.4,553.1 241.7,553.1" fill="#082a21"/><polygon points="16.5,547.4 10.7,564.4 22.4,564.4" fill="#082a21"/><polygon points="122.4,536.8 116.2,554.6 128.6,554.6" fill="#082a21"/><polygon points="349.7,547.3 345.4,559.8 354.0,559.8" fill="#082a21"/><polygon points="179.6,522.1 174.8,535.9 184.3,535.9" fill="#082a21"/><polygon points="251.1,534.6 246.1,549.1 256.1,549.1" fill="#082a21"/><polygon points="218.1,536.6 213.0,551.4 223.2,551.4" fill="#082a21"/><polygon points="366.8,540.4 362.1,554.2 371.6,554.2" fill="#082a21"/><polygon points="168.2,517.4 162.7,533.1 173.6,533.1" fill="#082a21"/><polygon points="92.7,543.5 88.6,555.3 96.8,555.3" fill="#082a21"/><polygon points="381.3,535.3 376.5,549.1 386.1,549.1" fill="#082a21"/><polygon points="213.9,540.1 210.7,549.3 217.1,549.3" fill="#082a21"/><polygon points="161.9,521.5 157.0,535.9 166.9,535.9" fill="#082a21"/><polygon points="7.8,554.7 2.7,569.4 12.9,569.4" fill="#082a21"/><polygon points="246.6,540.6 243.2,550.2 249.9,550.2" fill="#082a21"/>
<rect x="0" y="600" width="390" height="244" fill="url(#ground)"/>
<rect x="0" y="560" width="390" height="80" fill="#06201a" opacity=".6" filter="url(#blur)"/><rect x="200" y="650" width="67" height="1.2" rx=".6" fill="#bfe3d6" opacity="0.11"/><rect x="103" y="659" width="87" height="1.2" rx=".6" fill="#bfe3d6" opacity="0.12"/><rect x="-12" y="668" width="35" height="1.2" rx=".6" fill="#bfe3d6" opacity="0.11"/><rect x="317" y="677" width="50" height="1.2" rx=".6" fill="#bfe3d6" opacity="0.09"/><rect x="187" y="686" width="56" height="1.2" rx=".6" fill="#bfe3d6" opacity="0.08"/><rect x="89" y="695" width="60" height="1.2" rx=".6" fill="#bfe3d6" opacity="0.10"/><rect x="85" y="704" width="60" height="1.2" rx=".6" fill="#bfe3d6" opacity="0.12"/><rect x="-11" y="713" width="76" height="1.2" rx=".6" fill="#bfe3d6" opacity="0.12"/><rect x="89" y="722" width="48" height="1.2" rx=".6" fill="#bfe3d6" opacity="0.12"/><rect x="64" y="731" width="45" height="1.2" rx=".6" fill="#bfe3d6" opacity="0.09"/><rect x="224" y="740" width="38" height="1.2" rx=".6" fill="#bfe3d6" opacity="0.08"/><rect x="97" y="749" width="97" height="1.2" rx=".6" fill="#bfe3d6" opacity="0.09"/><rect x="279" y="758" width="44" height="1.2" rx=".6" fill="#bfe3d6" opacity="0.08"/><rect x="208" y="767" width="101" height="1.2" rx=".6" fill="#bfe3d6" opacity="0.09"/><rect x="59" y="776" width="40" height="1.2" rx=".6" fill="#bfe3d6" opacity="0.10"/><rect x="47" y="785" width="95" height="1.2" rx=".6" fill="#bfe3d6" opacity="0.13"/><rect x="44" y="794" width="52" height="1.2" rx=".6" fill="#bfe3d6" opacity="0.12"/><rect x="205" y="803" width="95" height="1.2" rx=".6" fill="#bfe3d6" opacity="0.08"/><rect x="25" y="812" width="53" height="1.2" rx=".6" fill="#bfe3d6" opacity="0.12"/><rect x="75" y="821" width="58" height="1.2" rx=".6" fill="#bfe3d6" opacity="0.09"/><rect x="127" y="830" width="63" height="1.2" rx=".6" fill="#bfe3d6" opacity="0.13"/><rect x="35" y="839" width="30" height="1.2" rx=".6" fill="#bfe3d6" opacity="0.13"/><ellipse cx="306" cy="690" rx="18" ry="70" fill="#ffe9b0" opacity=".07" filter="url(#blur)"/>
</svg>"""
add('menu_bg', 390, 844, 2, mountains())

LANTERN = ('<div style="position:absolute;left:10px;top:0;width:16px;height:5px;border-radius:2px;background:linear-gradient(180deg,#f5d77e,#a8771f)"></div>'
           '<div style="position:absolute;left:3px;top:4px;width:30px;height:36px;border-radius:50%/48%;'
           'background:radial-gradient(ellipse at 50% 45%,#fff0b8 0%,#ffb44a 28%,#e2542a 62%,#8e1d12 100%);'
           'box-shadow:inset 0 0 0 1px rgba(120,20,10,.4)"></div>'
           '<svg width="36" height="44" style="position:absolute;left:0;top:0" fill="none" stroke="rgba(130,30,15,.45)" stroke-width="1">'
           '<path d="M18 5v34"/><path d="M11 6c-6 9-6 24 0 33"/><path d="M25 6c6 9 6 24 0 33"/></svg>'
           '<div style="position:absolute;left:11px;top:38px;width:14px;height:5px;border-radius:2px;background:linear-gradient(180deg,#d9ad4a,#8a5e14)"></div>'
           '<div style="position:absolute;left:17px;top:43px;width:2px;height:9px;background:#c9381a;border-radius:1px"></div>')
add('lantern', 36, 54, 4, LANTERN)
add('lantern_glow', 80, 80, 2, circ(40, 40, 80, 'background:radial-gradient(circle,rgba(255,180,90,.55) 0%,rgba(255,140,60,.18) 40%,rgba(255,120,40,0) 70%)'))
add('petal', 16, 12, 4, bx(8, 6, 14, 9, 'border-radius:80% 10% 80% 10%;background:radial-gradient(ellipse at 30% 40%,#fff1f3,#f4a9bd 70%,#e07f9c)'))
add('glow_gold', 100, 100, 2, circ(50, 50, 100, 'background:radial-gradient(circle,rgba(255,215,120,.7) 0%,rgba(255,200,90,.25) 38%,rgba(255,190,80,0) 70%)'))
WORD = "font-family:'Cinzel';font-weight:700;font-size:47px;letter-spacing:3px;line-height:84px;text-align:center;width:390px;position:absolute;left:0;top:0;white-space:nowrap;"
logo = (f'<div style="{WORD}color:#2a1606;transform:translate(0,3px);opacity:.85">TILECASTER</div>'
        f'<div style="{WORD}color:transparent;-webkit-text-stroke:5px #3a2208">TILECASTER</div>'
        f'<div style="{WORD}background:linear-gradient(180deg,#fff6d6 8%,#f3d27e 45%,#c9902c 72%,#f0cd78 100%);-webkit-background-clip:text;background-clip:text;color:transparent">TILECASTER</div>'
        '<svg width="26" height="26" viewBox="0 0 24 24" style="position:absolute;left:318px;top:8px"><path d="M12 0l2.2 9.8L24 12l-9.8 2.2L12 24l-2.2-9.8L0 12l9.8-2.2z" fill="#fff4cf"/></svg>'
        '<svg width="14" height="14" viewBox="0 0 24 24" style="position:absolute;left:44px;top:56px;opacity:.8"><path d="M12 0l2.2 9.8L24 12l-9.8 2.2L12 24l-2.2-9.8L0 12l9.8-2.2z" fill="#fff4cf"/></svg>')
add('logo_tilecaster', 390, 84, 3, logo)
add('menu_card', 120, 110, 3, abs_(0, 0, 120, 110, 'border-radius:26px;background:linear-gradient(180deg,rgba(24,72,57,.94),rgba(7,28,22,.96));border:1.5px solid rgba(232,196,104,.95);box-shadow:inset 0 0 0 5px rgba(7,28,22,.6),inset 0 0 0 6px rgba(226,189,98,.3),inset 0 14px 18px -10px rgba(255,230,160,.25)'), border=[30, 30, 30, 30])

# ------------------------------------------------------------------ app icon (1024, scale 1)
big_tile = lambda x, y, k, rot, sc: f'<div style="position:absolute;left:{x}px;top:{y}px;width:54px;height:70px;transform:rotate({rot}deg) scale({sc});transform-origin:center">' + abs_(0, 0, 54, 70, TILE_BODY, face(k)) + '</div>'
icon_html = abs_(0, 0, 1024, 1024, 'background:radial-gradient(ellipse 80% 80% at 50% 40%,#1a7a5e 0%,#0b3f31 60%,#04190f 100%)')
icon_html += abs_(0, 0, 1024, 1024, 'background:radial-gradient(circle at 50% 50%,rgba(245,208,107,.22),rgba(245,208,107,0) 55%)')
icon_html += big_tile(330, 420, 32, -14, 7.0) + big_tile(560, 430, 31, 10, 7.6)
icon_html += circ(800, 250, 230, 'display:flex;align-items:center;justify-content:center;background:radial-gradient(circle at 35% 30%,#ffb08a,#d8431f 70%);border:16px solid #f5d06b;box-shadow:0 18px 40px rgba(0,0,0,.5),0 0 60px 20px rgba(255,140,80,.45)', svg('bomb', 130, '#fff', 2.4))
add('app_icon', 1024, 1024, 1, icon_html, folder='icon')

# Android adaptive icon layers (108dp canvas, launcher crops to a shape; keep art inside the 66dp safe circle)
icon_bg = abs_(0, 0, 1024, 1024, 'background:radial-gradient(ellipse 80% 80% at 50% 40%,#1a7a5e 0%,#0b3f31 60%,#04190f 100%)')
icon_bg += abs_(0, 0, 1024, 1024, 'background:radial-gradient(circle at 50% 50%,rgba(245,208,107,.22),rgba(245,208,107,0) 55%)')
icon_fg_art = big_tile(330, 420, 32, -14, 7.0) + big_tile(560, 430, 31, 10, 7.6)
icon_fg_art += circ(800, 250, 230, 'display:flex;align-items:center;justify-content:center;background:radial-gradient(circle at 35% 30%,#ffb08a,#d8431f 70%);border:16px solid #f5d06b;box-shadow:0 18px 40px rgba(0,0,0,.5),0 0 60px 20px rgba(255,140,80,.45)', svg('bomb', 130, '#fff', 2.4))
icon_fg = '<div style="position:absolute;left:0;top:0;width:1024px;height:1024px;transform-origin:550px 425px;transform:translate(-38px,87px) scale(0.62)">' + icon_fg_art + '</div>'
add('app_icon_adaptive_bg', 1024, 1024, 1, icon_bg, folder='icon')
add('app_icon_adaptive_fg', 1024, 1024, 1, icon_fg, folder='icon')

PAGE = '''<!doctype html><html><head><meta charset="utf-8"><style>
@font-face{font-family:'NotoSC';src:url('file://%s/notoserifsc_NotoSerifSC[wght].ttf');font-weight:200 900}
@font-face{font-family:'Cinzel';src:url('file:///home/claude/art/fonts/Cinzel-Bold.ttf');font-weight:700}
html,body{margin:0;background:transparent}
.a{position:relative;overflow:visible}
</style></head><body>%s</body></html>'''

async def main():
    global assets
    if os.environ.get('ONLY'): assets = [a for a in assets if a['name'].split('/')[-1] in os.environ['ONLY'].split(',')]
    manifest = {}
    async with async_playwright() as p:
        browser = await p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--allow-file-access-from-files'])
        for scale in sorted({a['scale'] for a in assets}):
            group = [a for a in assets if a['scale'] == scale]
            body = ''.join(f'<div class="a" id="a{i}" style="width:{a["w"]}px;height:{a["h"]}px;margin:0 0 4px 0">{a["html"]}</div>' for i, a in enumerate(group))
            path = f'/tmp/render_{scale}.html'
            open(path, 'w').write(PAGE % (FONT_DIR, body))
            ctx = await browser.new_context(device_scale_factor=scale, viewport={'width': 600, 'height': 900})
            page = await ctx.new_page()
            await page.goto('file://' + path)
            await page.evaluate('document.fonts.ready')
            await page.wait_for_timeout(300)
            for i, a in enumerate(group):
                out = os.path.join(OUT, a['name'] + '.png')
                os.makedirs(os.path.dirname(out), exist_ok=True)
                await page.locator(f'#a{i}').screenshot(path=out, omit_background=True)
                ppu = scale * (50 if a['name'].startswith('tiles/') else 100)
                entry = {'ppu': ppu, 'pivot': a['pivot']}
                if a['border']:
                    entry['border'] = [b * scale for b in a['border']]
                manifest[a['name']] = entry
            await ctx.close()
        await browser.close()
    json.dump(manifest, open(os.path.join(OUT, 'manifest.json'), 'w'), indent=1)
    print(len(manifest), 'assets')

asyncio.run(main())
