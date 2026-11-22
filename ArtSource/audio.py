import numpy as np, subprocess, os
from scipy.signal import lfilter, fftconvolve, butter, sosfilt
SR = 44100
rng = np.random.default_rng(7)

def t(d): return np.arange(int(SR * d)) / SR
def env(n, a=0.005, r=None, curve=4.0):
    e = np.ones(n)
    na = max(1, int(a * SR)); e[:na] = np.linspace(0, 1, na)
    if r is None: return e
    nr = min(n, int(r * SR)); e[-nr:] *= np.exp(-curve * np.linspace(0, 1, nr)) * np.linspace(1, 0, nr) ** 0.3
    return e
def lp(x, f, order=2): return sosfilt(butter(order, f / (SR / 2), 'low', output='sos'), x)
def hp(x, f, order=2): return sosfilt(butter(order, f / (SR / 2), 'high', output='sos'), x)
def bp(x, lo, hi, order=2): return sosfilt(butter(order, [lo / (SR / 2), hi / (SR / 2)], 'band', output='sos'), x)
def midi(m): return 440.0 * 2 ** ((m - 69) / 12)

def pluck(freq, dur, bright=0.6, decay=0.996, bend=0.0):
    """Karplus-Strong string with a little guzheng-style pitch bend at the attack."""
    n = int(SR * dur); N = max(2, int(round(SR / freq)))
    burst = rng.uniform(-1, 1, N)
    burst = lp(burst, 1500 + 6000 * bright)
    x = np.zeros(n); x[:N] = burst
    a = np.zeros(N + 2); a[0] = 1; a[N] = -decay / 2; a[N + 1] = -decay / 2
    y = lfilter([1.0], a, x)
    if bend:
        tt = t(dur); inst = 1 + bend * np.exp(-tt * 9)
        idx = np.cumsum(inst); idx = idx[idx < n - 1]
        y = np.interp(idx, np.arange(n), y); y = np.pad(y, (0, n - len(y)))
    y = lp(y, 5200)
    return y * env(n, 0.002, min(0.08, dur * 0.2)) / (np.max(np.abs(y)) + 1e-9)

def bell(freq, dur, amp=1.0):
    tt = t(dur); y = np.zeros_like(tt)
    for ratio, a, d in [(1, 1, 2.2), (2.76, 0.45, 3.5), (5.4, 0.25, 5), (8.93, 0.12, 7)]:
        y += a * np.sin(2 * np.pi * freq * ratio * tt) * np.exp(-tt * d)
    return amp * y * env(len(tt), 0.002) / 1.8

def pad(freqs, dur, amp=0.12):
    tt = t(dur); y = np.zeros_like(tt)
    for f in freqs:
        for det in (-0.12, 0.0, 0.11):
            ph = rng.uniform(0, 2 * np.pi)
            y += np.sin(2 * np.pi * f * (1 + det / 100) * tt + ph) + 0.25 * np.sin(4 * np.pi * f * (1 + det / 100) * tt + ph)
    y = lp(y, 1800)
    e = np.minimum(1, tt / 1.2) * np.minimum(1, (dur - tt) / 1.5)
    return amp * y * e / (len(freqs) * 3)

def reverb(x, seconds=2.6, mix=0.28):
    n = int(SR * seconds); tt = np.arange(n) / SR
    ir = rng.normal(0, 1, n) * np.exp(-tt * 3.2); ir = lp(ir, 4500); ir[0] = 0
    dry = np.pad(x, (0, n))
    wet = fftconvolve(x, ir)[:len(dry)]; wet = np.pad(wet, (0, len(dry) - len(wet))); wet /= np.max(np.abs(wet)) + 1e-9
    return dry * (1 - mix) + wet * mix * np.max(np.abs(x))

def place(buf, sig, at):
    i = int(at * SR); j = min(len(buf), i + len(sig)); buf[i:j] += sig[:j - i]

def write(name, x, peak=0.85, stereo=False):
    x = x / (np.max(np.abs(x)) + 1e-9) * peak
    if stereo:
        l, r = x[0], x[1]
        data = np.stack([l, r], axis=1)
    else:
        data = x[:, None]
    pcm = (np.clip(data, -1, 1) * 32767).astype(np.int16)
    raw = f'/tmp/{name}.raw'; pcm.tofile(raw)
    ch = 2 if stereo else 1
    out = f'out/{name}.ogg'
    subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-f', 's16le', '-ar', str(SR), '-ac', str(ch), '-i', raw, '-c:a', 'libvorbis', '-q:a', '5', out], check=True)
    os.remove(raw)
    print(name, f'{len(pcm) / SR:.2f}s', os.path.getsize(out) // 1024, 'KB')

# ======================================================== MUSIC
def music():
    bpm = 70; beat = 60 / bpm; bars = 16; total = bars * 4 * beat
    tail = 3.0
    L = np.zeros(int(SR * (total + tail))); R = np.zeros_like(L)
    # D major pentatonic: D E F# A B
    scale = [62, 64, 66, 69, 71, 74, 76, 78, 81, 83]
    chords = [([50, 57, 62, 66, 69], 38), ([47, 54, 59, 62, 66], 35), ([43, 50, 55, 59, 62], 31), ([45, 52, 57, 61, 64], 33)]
    prog = [0, 1, 2, 3, 0, 1, 2, 3, 2, 3, 0, 1, 2, 1, 3, 3]
    # pads + bass
    for b, ci in enumerate(prog):
        notes, bass = chords[ci]
        p = pad([midi(m) for m in notes[1:]], beat * 4 + 1.5, 0.10)
        place(L, p, b * 4 * beat); place(R, p * 0.95, b * 4 * beat + 0.012)
        for k, off in enumerate([0, 2.5]):
            s = pluck(midi(bass), 2.6, bright=0.25, decay=0.997) * (0.30 if k == 0 else 0.18)
            place(L, s, (b * 4 + off) * beat); place(R, s, (b * 4 + off) * beat)
    # melody: phrase-based pentatonic walk with rests and guzheng bends
    idx = 4; tm = 0.0
    phrase_rng = np.random.default_rng(42)
    while tm < total - beat * 2:
        bar = int(tm / (4 * beat)); in_bar = tm - bar * 4 * beat
        if in_bar < 0.01 and bar % 2 == 1 and phrase_rng.random() < 0.45:
            tm += beat * 2; continue          # breathing space
        step = phrase_rng.choice([-2, -1, -1, 1, 1, 2, 0], p=[.1, .22, .1, .22, .1, .1, .16])
        idx = int(np.clip(idx + step, 1, len(scale) - 1))
        dur_beats = phrase_rng.choice([0.5, 1, 1, 1.5, 2], p=[.25, .35, .15, .1, .15])
        note = scale[idx]
        s = pluck(midi(note), 3.0, bright=0.65, decay=0.9965, bend=0.012 if phrase_rng.random() < 0.35 else 0) * 0.42
        pan = 0.5 + 0.25 * np.sin(tm * 0.7)
        place(L, s * (1 - pan) * 1.6, tm); place(R, s * pan * 1.6, tm + 0.004)
        if dur_beats >= 1.5 and phrase_rng.random() < 0.5:  # grace ornament
            g = pluck(midi(scale[max(0, idx - 1)]), 1.2, bright=0.5) * 0.18
            place(L, g, tm + beat * 0.75); place(R, g, tm + beat * 0.75)
        tm += dur_beats * beat
    # sparse chimes
    for b in range(0, bars, 4):
        c = bell(midi(86 if b % 8 == 0 else 81), 4.0, 0.12)
        place(L, c * 0.6, (b * 4 + 3) * beat); place(R, c, (b * 4 + 3) * beat + 0.01)
    # gentle reverb, then wrap the tail onto the start for a seamless loop
    L = reverb(L, 3.0, 0.32)[:len(L)]; R = reverb(R, 3.1, 0.32)[:len(R)]
    n = int(SR * total)
    for ch in (L, R):
        ch[:len(ch) - n] += ch[n:]
    L, R = L[:n], R[:n]
    L = hp(L, 35); R = hp(R, 35)
    m = max(np.max(np.abs(L)), np.max(np.abs(R)))
    write('music_main', np.stack([L / m, R / m]), peak=0.8, stereo=True)

# ======================================================== SFX
def click(dur=0.06, f=2400, amp=1.0):
    tt = t(dur)
    noise = bp(rng.uniform(-1, 1, len(tt)), 1500, 6000) * np.exp(-tt * 140)
    tone = np.sin(2 * np.pi * f * tt) * np.exp(-tt * 90) * 0.6
    body = np.sin(2 * np.pi * 420 * tt) * np.exp(-tt * 60) * 0.5
    return amp * (noise + tone + body)

def sfx():
    write('sfx_tap', click(0.07, 2600))
    x = np.zeros(int(SR * 1.2)); place(x, click(0.07, 2300), 0); place(x, click(0.07, 2700) * 0.8, 0.045)
    place(x, pluck(midi(81), 1.1, 0.8) * 0.55, 0.03); place(x, pluck(midi(86), 1.1, 0.8) * 0.5, 0.11)
    write('sfx_match', reverb(x, 0.9, 0.2), 0.8)
    tt = t(0.18); x = np.sin(2 * np.pi * 140 * tt * (1 - tt)) * np.exp(-tt * 28) + lp(rng.uniform(-1, 1, len(tt)), 600) * np.exp(-tt * 40) * 0.5
    write('sfx_blocked', x, 0.6)
    x = np.zeros(int(SR * 1.6))
    for k, m in enumerate([74, 78, 81, 86, 90]): place(x, bell(midi(m), 1.2, 0.8 - k * 0.08), k * 0.07)
    write('sfx_earn', reverb(x, 1.4, 0.3), 0.75)
    tt = t(1.6)
    boom = np.sin(2 * np.pi * np.cumsum(110 * np.exp(-tt * 3) + 38) / SR) * np.exp(-tt * 3.2)
    crack = lp(rng.uniform(-1, 1, len(tt)), 2500) * np.exp(-tt * 9) * 0.8
    rumble = lp(rng.uniform(-1, 1, len(tt)), 180) * np.exp(-tt * 2.2) * 2.0
    x = boom + crack + rumble; x[:int(0.004 * SR)] *= np.linspace(0, 1, int(0.004 * SR))
    write('sfx_bomb', reverb(x, 1.2, 0.2), 0.95)
    tt = t(0.7); f = 300 + 2200 * (tt / 0.7) ** 1.5
    x = np.sin(2 * np.pi * np.cumsum(f) / SR) * env(len(tt), 0.02, 0.25) * 0.5 + bp(rng.uniform(-1, 1, len(tt)), 1200, 7000) * np.exp(-((tt - 0.45) ** 2) / 0.02) * 0.5
    place(x, bell(midi(93), 0.5, 0.4), 0.45)
    write('sfx_seeker', reverb(x, 0.9, 0.25), 0.75)
    x = np.zeros(int(SR * 1.3))
    for k in range(9): place(x, bell(midi(int(rng.choice([86, 88, 90, 93, 95, 98]))), 0.7, 0.35), k * 0.06 + rng.uniform(0, 0.02))
    write('sfx_wild', reverb(x, 1.2, 0.35), 0.75)
    tt = t(1.1); noise = rng.uniform(-1, 1, len(tt)); sweep = np.zeros_like(noise)
    for i0 in range(0, len(tt), 2048):
        seg = noise[i0:i0 + 2048]; c = 400 + 4000 * (i0 / len(tt))
        sweep[i0:i0 + len(seg)] = bp(seg, c * 0.7, min(c * 1.4, 18000))
    x = sweep * np.sin(np.pi * tt / 1.1) * 0.9
    for k, m in enumerate([79, 83, 86, 90, 93, 95]): place(x, bell(midi(m), 0.6, 0.35), 0.35 + k * 0.08)
    write('sfx_sweep', reverb(x, 1.0, 0.25), 0.8)
    x = np.zeros(int(SR * 0.8))
    for k in range(14): place(x, click(0.05, rng.uniform(1800, 3200), rng.uniform(0.3, 0.8)), rng.uniform(0, 0.55))
    write('sfx_shuffle', x, 0.7)
    tt = t(0.4); x = bp(rng.uniform(-1, 1, len(tt)), 600, 3500) * (tt / 0.4) ** 2 * np.exp(-((tt - 0.35) ** 2) / 0.004) + np.sin(2 * np.pi * np.cumsum(900 - 500 * tt / 0.4) / SR) * env(len(tt), 0.01, 0.15) * 0.3
    write('sfx_undo', x, 0.6)
    write('sfx_button', click(0.05, 3200, 0.8) + np.pad(pluck(midi(86), 0.2, 0.9) * 0.15, (0, 0))[:int(0.05 * SR)], 0.55)
    tt = t(0.35); x = bell(midi(88), 0.35, 0.6) + np.sin(2 * np.pi * midi(76) * tt) * np.exp(-tt * 12) * 0.3
    write('sfx_arm', x, 0.55)
    x = np.zeros(int(SR * 3.2))
    for k, m in enumerate([62, 66, 69, 74, 78, 81]): place(x, pluck(midi(m), 2.4, 0.75) * 0.5, k * 0.11)
    place(x, pad([midi(m) for m in [62, 66, 69, 74]], 2.6, 0.5), 0.55)
    for k, m in enumerate([86, 90, 93]): place(x, bell(midi(m), 1.6, 0.35), 0.66 + k * 0.09)
    write('sfx_win', reverb(x, 2.2, 0.3), 0.85)
    x = np.zeros(int(SR * 2.4))
    for k, m in enumerate([69, 66, 64, 62, 57]): place(x, pluck(midi(m), 1.6, 0.45) * (0.5 - k * 0.05), k * 0.2)
    place(x, pad([midi(m) for m in [50, 57, 62, 65]], 2.0, 0.35), 0.4)
    write('sfx_lose', reverb(x, 2.0, 0.3), 0.7)
    x = np.zeros(int(SR * 1.0)); place(x, bell(midi(81), 0.9, 0.5), 0); place(x, bell(midi(86), 0.9, 0.45), 0.09)
    write('sfx_star', reverb(x, 1.0, 0.25), 0.65)

def sfx_extra():
    tt = t(0.6)
    crack = hp(rng.uniform(-1, 1, len(tt)), 3000) * np.exp(-tt * 45) * 0.9
    tinkle = np.zeros_like(tt)
    for k in range(6):
        b = bell(midi(int(rng.choice([96, 98, 100, 103]))), 0.4, 0.25)
        place(tinkle, b, 0.02 + k * 0.035 + rng.uniform(0, 0.01))
    write('sfx_thaw', reverb(crack + tinkle, 0.6, 0.2), 0.7)
    tt = t(0.5); x = bell(midi(83), 0.5, 0.5) + bell(midi(90), 0.5, 0.35) * np.concatenate([np.zeros(int(0.08 * SR)), np.ones(len(tt) - int(0.08 * SR))])
    write('sfx_hint', reverb(x, 0.6, 0.25), 0.55)

import sys
if len(sys.argv) > 1 and sys.argv[1] == 'extra':
    sfx_extra()
else:
    sfx()
    sfx_extra()
    music()
