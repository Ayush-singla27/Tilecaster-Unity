import numpy as np, sys
sys.argv = ['x', 'none']
exec(open('audio.py').read().split("import sys\nif len")[0])

def drum(freq=70, dur=0.6, amp=1.0):
    tt = t(dur)
    f = freq * (1 + 1.6 * np.exp(-tt * 28))
    ph = 2 * np.pi * np.cumsum(f) / SR
    body = np.sin(ph) * np.exp(-tt * 7)
    noise = lp(rng.normal(0, 1, len(tt)), 900) * np.exp(-tt * 30) * 0.35
    return amp * (body + noise) * env(len(tt), 0.001)

def block(f=1100, dur=0.12, amp=1.0):
    tt = t(dur)
    y = np.sin(2 * np.pi * f * tt) * np.exp(-tt * 55) + 0.5 * np.sin(2 * np.pi * f * 2.3 * tt) * np.exp(-tt * 80)
    return amp * y * env(len(tt), 0.0005)

def shaker(dur=0.09, amp=1.0):
    tt = t(dur)
    y = hp(rng.normal(0, 1, len(tt)), 6000) * np.exp(-tt * 45)
    return amp * y * env(len(tt), 0.004)

def flute(freq, dur, amp=1.0):
    tt = t(dur)
    vib = 1 + 0.006 * np.sin(2 * np.pi * 5.2 * tt) * np.minimum(1, tt / 0.4)
    ph = 2 * np.pi * np.cumsum(freq * vib) / SR
    y = np.sin(ph) + 0.18 * np.sin(2 * ph) + 0.06 * np.sin(3 * ph)
    breath = bp(rng.normal(0, 1, len(tt)), freq * 0.9, min(freq * 3, 12000)) * 0.08
    e = np.minimum(1, tt / 0.06) * np.minimum(1, (dur - tt) / 0.12)
    return amp * (y + breath) * np.clip(e, 0, 1)

def music_game():
    bpm = 100; beat = 60 / bpm; bars = 32; total = bars * 4 * beat
    tail = 3.0
    L = np.zeros(int(SR * (total + tail))); R = np.zeros_like(L)
    # A minor pentatonic: A C D E G
    scale = [57, 60, 62, 64, 67, 69, 72, 74, 76, 79, 81]
    # chord roots (bass midi) + pad notes
    chords = {'Am': (33, [57, 60, 64, 69]), 'F': (29, [53, 57, 60, 65]), 'G': (31, [55, 59, 62, 67]), 'Em': (28, [52, 55, 59, 64]), 'Dm': (26, [50, 53, 57, 62])}
    prog = ['Am', 'Am', 'F', 'G', 'Am', 'Am', 'Dm', 'Em'] * 4
    sect = lambda b: 0 if b < 4 else 1 if b < 16 else 2 if b < 28 else 1   # intensity sections
    for b, cn in enumerate(prog):
        bass, notes = chords[cn]
        s0 = b * 4 * beat
        p = pad([midi(m) for m in notes], beat * 4 + 1.0, 0.07)
        place(L, p, s0); place(R, p * 0.95, s0 + 0.01)
        # driving bass: root on 1, 2.5, 3, 4.5 (syncopated)
        for off, a in [(0, .34), (1.5, .2), (2, .28), (3.5, .2)]:
            s = pluck(midi(bass + 12), 1.2, bright=0.3, decay=0.995) * a
            place(L, s, s0 + off * beat); place(R, s, s0 + off * beat)
        # guzheng ostinato in 8ths from bar 1 (sparser in intro)
        arp = [notes[0], notes[2], notes[1], notes[3], notes[2], notes[1], notes[3] + 0, notes[2]]
        for k, m in enumerate(arp):
            if sect(b) == 0 and k % 2: continue
            s = pluck(midi(m + 12), 0.9, bright=0.55, decay=0.993) * (0.16 if k % 2 else 0.22)
            pan = 0.3 if k % 2 else 0.7
            place(L, s * (1 - pan) * 1.5, s0 + k * beat / 2); place(R, s * pan * 1.5, s0 + k * beat / 2 + 0.003)
        # percussion
        lvl = sect(b)
        if lvl >= 1:
            for off in (0, 2.5):
                d = drum(62, 0.7, 0.55); place(L, d, s0 + off * beat); place(R, d, s0 + off * beat)
            d = drum(95, 0.4, 0.35); place(L, d * 0.8, s0 + 1 * beat); place(R, d, s0 + 3 * beat)
            for k in range(8):
                sh = shaker(amp=0.06 if k % 2 else 0.035); place(L, sh * 0.7, s0 + k * beat / 2); place(R, sh, s0 + k * beat / 2 + 0.002)
        if lvl >= 2:
            for off in (1.75, 3.25):
                bl = block(1250 if off < 3 else 980, amp=0.12); place(L, bl, s0 + off * beat); place(R, bl * 0.6, s0 + off * beat)
            if b % 4 == 3:
                for k in range(4):
                    d = drum(80 + k * 8, 0.35, 0.3 + 0.08 * k); place(L, d, s0 + (3 + k * 0.25) * beat); place(R, d, s0 + (3 + k * 0.25) * beat)
    # flute melody in sections 1-2 (two 8-bar phrases repeated with variation)
    mr = np.random.default_rng(11)
    def phrase(seed):
        r = np.random.default_rng(seed); out = []; idx = 5; tb = 0.0
        while tb < 16:
            step = r.choice([-2, -1, 1, 2, 0, 3, -3], p=[.15, .25, .25, .15, .08, .06, .06])
            idx = int(np.clip(idx + step, 2, len(scale) - 1))
            d = r.choice([0.5, 1, 1.5, 2, 3], p=[.2, .35, .2, .15, .1])
            if tb + d > 16: d = 16 - tb
            out.append((tb, scale[idx], d)); tb += d
            if r.random() < 0.18: tb += r.choice([0.5, 1])
        return out
    A, B = phrase(5), phrase(9)
    for startbar, ph, amp in [(4, A, .2), (8, B, .2), (16, A, .24), (20, B, .24), (24, A, .26), (28, B, .2)]:
        for tb, m, d in ph:
            at = startbar * 4 * beat + tb * beat
            if at > total - beat: continue
            f = flute(midi(m), d * beat * 0.95, amp)
            place(L, f * 0.9, at); place(R, f, at + 0.006)
    for b in range(0, bars, 8):
        c = bell(midi(88), 3.0, 0.1); place(L, c, b * 4 * beat); place(R, c * 0.7, b * 4 * beat + 0.01)
    L = reverb(L, 2.2, 0.24)[:len(L)]; R = reverb(R, 2.3, 0.24)[:len(R)]
    n = int(SR * total)
    for ch in (L, R): ch[:len(ch) - n] += ch[n:]
    L, R = hp(L[:n], 35), hp(R[:n], 35)
    m = max(np.max(np.abs(L)), np.max(np.abs(R)))
    write('music_game', np.stack([L / m, R / m]), peak=0.8, stereo=True)

music_game()
