import numpy as np, sys
exec(open('audio.py').read().split("import sys\nif len")[0])
exec(open('music_game.py').read().split("def music_game")[0].split("exec(open('audio.py')")[1].split('\n',1)[1])  # drum, block, shaker, flute

def music_layer():
    """Intensity layer for in-game: same tempo, key, chords and length as music_main, so it plays in sync on top."""
    bpm = 70; beat = 60 / bpm; bars = 16; total = bars * 4 * beat
    s8 = beat / 2; s16 = beat / 4
    tail = 3.0
    L = np.zeros(int(SR * (total + tail))); R = np.zeros_like(L)
    chords = [([50, 57, 62, 66, 69], 38), ([47, 54, 59, 62, 66], 35), ([43, 50, 55, 59, 62], 31), ([45, 52, 57, 61, 64], 33)]
    prog = [0, 1, 2, 3, 0, 1, 2, 3, 2, 3, 0, 1, 2, 1, 3, 3]
    for b, ci in enumerate(prog):
        notes, bass = chords[ci]
        s0 = b * 4 * beat
        # driving bass pulse in 8ths (root, octave on offbeats)
        for k in range(8):
            m = bass + (12 if k % 2 else 0)
            s = pluck(midi(m + 12), 0.6, bright=0.3, decay=0.993) * (0.30 if k % 4 == 0 else 0.17)
            place(L, s, s0 + k * s8); place(R, s, s0 + k * s8)
        # guzheng ostinato in 16ths over the chord tones (two octaves up), accent pattern 3+3+2
        tones = [notes[2], notes[3], notes[4], notes[3]]
        for k in range(16):
            m = tones[k % 4] + (12 if k in (6, 7, 14) else 0)
            acc = 0.20 if k in (0, 3, 6, 8, 11, 14) else 0.10
            s = pluck(midi(m + 12), 0.5, bright=0.6, decay=0.992) * acc
            pan = 0.25 if k % 2 else 0.75
            place(L, s * (1 - pan) * 1.6, s0 + k * s16); place(R, s * pan * 1.6, s0 + k * s16 + 0.003)
        # taiko-style drums
        for off, f, a in [(0, 58, .6), (1.5, 58, .35), (2, 58, .5), (3, 90, .3), (3.5, 90, .3)]:
            d = drum(f, 0.7, a); place(L, d, s0 + off * beat); place(R, d, s0 + off * beat)
        for k in range(8):
            sh = shaker(amp=0.07 if k % 2 else 0.04); place(L, sh * 0.7, s0 + k * s8); place(R, sh, s0 + k * s8 + 0.002)
        bl = block(1150, amp=0.10); place(L, bl, s0 + 2.75 * beat); place(R, bl * 0.6, s0 + 2.75 * beat)
        if b % 4 == 3:   # fill into each 4-bar phrase
            for k in range(6):
                d = drum(70 + k * 7, 0.35, 0.25 + 0.06 * k); t0 = s0 + (3 * beat) + k * s16 * 0.66
                place(L, d, t0); place(R, d, t0)
    L = reverb(L, 2.2, 0.22)[:len(L)]; R = reverb(R, 2.3, 0.22)[:len(R)]
    n = int(SR * total)
    for ch in (L, R): ch[:len(ch) - n] += ch[n:]
    L, R = hp(L[:n], 35), hp(R[:n], 35)
    m = max(np.max(np.abs(L)), np.max(np.abs(R)))
    write('music_layer', np.stack([L / m, R / m]), peak=0.8, stereo=True)

music_layer()
