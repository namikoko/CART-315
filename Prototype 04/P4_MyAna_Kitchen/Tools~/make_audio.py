"""Synthesized sounds for the My Ana kitchen level. Writes 16-bit mono WAVs into Assets/PinkBackrooms/Audio/Kitchen."""
import os
import sys
import wave

import numpy as np

OUT = sys.argv[1]
os.makedirs(OUT, exist_ok=True)
SR = 44100
rng = np.random.default_rng(315)


def t(sec):
    return np.arange(int(sec * SR)) / SR


def noise(sec):
    return rng.uniform(-1, 1, int(sec * SR))


def band(x, lo, hi):
    """FFT band-pass with soft edges (lo=0 for low-pass, hi=None for high-pass)."""
    X = np.fft.rfft(x)
    f = np.fft.rfftfreq(len(x), 1 / SR)
    hi = hi or SR / 2
    g = np.clip((f - lo * 0.7) / (lo * 0.3 + 1e-9), 0, 1) if lo > 0 else np.ones_like(f)
    g *= np.clip((hi * 1.3 - f) / (hi * 0.3), 0, 1)
    return np.fft.irfft(X * g, len(x))


def env(n, attack, decay):
    a = int(attack * SR)
    e = np.exp(-np.arange(n) / (decay * SR))
    if a > 0:
        e[:a] *= np.linspace(0, 1, a)
    return e


def norm(x, peak=0.8):
    m = np.max(np.abs(x)) + 1e-9
    return x / m * peak


def loopable(x, fade=0.4):
    """Crossfades the tail into the head so the clip loops without a click."""
    n = int(fade * SR)
    head, tail = x[:n], x[-n:]
    w = np.linspace(0, 1, n)
    x = x[:-n].copy()
    x[:n] = head * w + tail * (1 - w)
    return x


def save(name, x, peak=0.8):
    x = norm(x, peak)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())


def place(dst, src, at):
    i = int(at * SR)
    j = min(len(dst), i + len(src))
    dst[i:j] += src[: j - i]


# ---------------------------------------------------------------- loops

def fridge_hum():
    s = t(8.4)
    x = 0.5 * np.sin(2 * np.pi * 60 * s) + 0.3 * np.sin(2 * np.pi * 120 * s) + 0.12 * np.sin(2 * np.pi * 180 * s)
    x *= 0.8 + 0.2 * np.sin(2 * np.pi * 0.21 * s)
    x += 0.25 * band(noise(8.4), 0, 400)
    save("fridge_hum", loopable(x), 0.6)


def fan_hum():
    s = t(8.4)
    x = band(noise(8.4), 0, 260) * 3 + 0.25 * np.sin(2 * np.pi * 90 * s) + 0.1 * np.sin(2 * np.pi * 180 * s)
    save("fan_hum", loopable(x), 0.6)


# ---------------------------------------------------------------- eating

def crunch_burst(sec=0.09, bright=1.0):
    x = band(noise(sec), 900 * bright, 7000) * env(int(sec * SR), 0.002, sec * 0.35)
    # tiny cracks inside the burst
    for _ in range(rng.integers(3, 8)):
        c = band(noise(0.01), 2000, 9000) * env(int(0.01 * SR), 0, 0.002)
        place(x, c, rng.uniform(0, sec * 0.8))
    return x


def chew(name, n_bites, wet=0.6):
    out = np.zeros(int(1.5 * SR))
    at = 0.04
    for i in range(n_bites):
        place(out, crunch_burst(rng.uniform(0.07, 0.13), rng.uniform(0.7, 1.2)) * rng.uniform(0.6, 1), at)
        # the wet part: a low muffled smack
        sm = band(noise(0.12), 80, 700) * env(int(0.12 * SR), 0.005, 0.04) * wet
        place(out, sm, at + 0.05)
        at += rng.uniform(0.22, 0.34)
    save(name, out, 0.85)


def bite():
    out = np.zeros(int(0.6 * SR))
    place(out, crunch_burst(0.16, 1.3), 0.01)
    place(out, band(noise(0.2), 60, 400) * env(int(0.2 * SR), 0.004, 0.05), 0.02)
    save("bite", out, 0.9)


def crunch_dry():
    out = np.zeros(int(0.9 * SR))
    for k in range(4):
        place(out, crunch_burst(0.06, 1.6) * (1 - k * 0.2), 0.02 + k * 0.17)
    save("crunch_dry", out, 0.7)


def sip():
    s = t(0.7)
    x = np.zeros_like(s)
    for k in range(3):
        g = np.sin(2 * np.pi * (220 + 180 * np.sin(np.pi * s / 0.7)) * s) * env(len(s), 0.02, 0.05)
        place(x, g[: int(0.15 * SR)], 0.1 + k * 0.18)
    x += band(noise(0.7), 1500, 6000) * 0.2 * env(len(s), 0.05, 0.3)
    save("sip", x, 0.5)


def can_open():
    out = np.zeros(int(1.0 * SR))
    place(out, band(noise(0.02), 1500, 9000) * env(int(0.02 * SR), 0, 0.004), 0.02)
    place(out, band(noise(0.9), 3000, 12000) * env(int(0.9 * SR), 0.003, 0.18) * 0.6, 0.03)
    save("can_open", out, 0.7)


# ---------------------------------------------------------------- house

def doorbell():
    out = np.zeros(int(2.6 * SR))

    def bell(f0, sec):
        s = t(sec)
        x = sum(a * np.sin(2 * np.pi * f0 * m * s) for m, a in [(1, 1), (2.01, 0.4), (3.02, 0.18), (4.1, 0.08)])
        return x * env(len(s), 0.004, 0.55)

    place(out, bell(659, 1.4), 0.02)
    place(out, bell(523, 1.8), 0.55)
    save("doorbell", out, 0.75)


def phone_buzz():
    out = np.zeros(int(1.6 * SR))
    for k in range(2):
        s = t(0.38)
        x = np.sign(np.sin(2 * np.pi * 172 * s)) * 0.6 + np.sin(2 * np.pi * 344 * s) * 0.3
        x = band(x, 80, 2500) * np.minimum(1, np.minimum(s / 0.02, (0.38 - s) / 0.02))
        x *= 0.85 + 0.15 * rng.uniform(-1, 1, len(s))   # rattling on the counter
        place(out, x, 0.05 + k * 0.6)
    save("phone_buzz", out, 0.6)


def kettle():
    sec = 8.0
    s = t(sec)
    rise = np.clip(s / 6.0, 0, 1) ** 1.5
    x = band(noise(sec), 60, 900) * (0.15 + 0.85 * rise)
    for _ in range(140):
        at = rng.uniform(1.5, 7.5)
        b = band(noise(0.03), 300, 2500) * env(int(0.03 * SR), 0.002, 0.008)
        place(x, b * rng.uniform(0.2, 0.7) * np.clip(at / 6, 0, 1), at)
    save("kettle_boil", x, 0.6)
    w = t(2.2)
    f = 1700 + 500 * np.clip(w / 0.6, 0, 1)
    ph = 2 * np.pi * np.cumsum(f) / SR
    wh = np.sin(ph) * (0.6 + 0.4 * np.sin(2 * np.pi * 5.5 * w)) + band(noise(2.2), 1500, 4000) * 0.3
    wh *= np.minimum(1, np.minimum(w / 0.3, (2.2 - w) / 0.4))
    save("kettle_whistle", wh, 0.45)


def pour():
    x = band(noise(1.6), 400, 3500) * (0.6 + 0.4 * np.sin(2 * np.pi * 9 * t(1.6)) ** 2)
    x *= np.minimum(1, np.minimum(t(1.6) / 0.1, (1.6 - t(1.6)) / 0.3))
    save("pour", x, 0.45)


def bag_rustle():
    x = band(noise(1.4), 1200, 9000)
    am = np.abs(band(noise(1.4), 0, 14)) * 12
    x *= np.clip(am, 0, 1) * np.minimum(1, (1.4 - t(1.4)) / 0.3)
    save("bag_rustle", x, 0.6)


def lights_out():
    out = np.zeros(int(2.0 * SR))
    place(out, band(noise(0.05), 200, 3000) * env(int(0.05 * SR), 0, 0.01), 0.0)
    s = t(1.6)
    thud = np.sin(2 * np.pi * (55 - 20 * s) * s) * env(len(s), 0.002, 0.25)
    place(out, thud, 0.02)
    save("lights_out", out, 0.9)


def tick():
    out = np.zeros(int(0.2 * SR))
    place(out, band(noise(0.01), 2000, 8000) * env(int(0.01 * SR), 0, 0.002), 0.005)
    save("clock_tick", out, 0.5)


def fridge_open():
    out = np.zeros(int(0.9 * SR))
    s = t(0.12)
    place(out, np.sin(2 * np.pi * 70 * s) * env(len(s), 0.002, 0.03), 0.0)
    place(out, band(noise(0.7), 200, 3000) * env(int(0.7 * SR), 0.03, 0.2) * 0.35, 0.03)
    save("fridge_open", out, 0.6)


def cupboard():
    out = np.zeros(int(0.8 * SR))
    s = t(0.4)
    cr = np.sin(2 * np.pi * np.cumsum(300 + 120 * np.sin(2 * np.pi * 3 * s)) / SR) * env(len(s), 0.05, 0.2) * 0.3
    place(out, band(cr + band(noise(0.4), 300, 2000) * 0.2, 150, 3000), 0.0)
    place(out, band(noise(0.08), 80, 900) * env(int(0.08 * SR), 0.002, 0.02), 0.35)
    save("cupboard", out, 0.6)


def static_cut():
    x = rng.uniform(-1, 1, int(0.45 * SR))
    x *= (rng.uniform(0, 1, len(x)) > 0.3)
    save("static_cut", band(x, 300, 9000) * env(len(x), 0.002, 0.2), 0.6)


def pen_click():
    out = np.zeros(int(0.3 * SR))
    place(out, band(noise(0.015), 1500, 8000) * env(int(0.015 * SR), 0, 0.003), 0.01)
    place(out, band(noise(0.2), 2000, 7000) * env(int(0.2 * SR), 0.01, 0.04) * 0.15, 0.03)
    save("pen_empty", out, 0.4)


def growl(name, sec, seed):
    """An empty stomach: a low rumble bed, two or three squeezed, gurgling tones that slide in pitch,
    and little bubbles, all smeared and muffled as if heard from inside the body."""
    r = np.random.default_rng(seed)
    n = int(sec * SR)
    out = band(r.uniform(-1, 1, n), 20, 140) * 0.35
    out *= np.clip(np.abs(band(r.uniform(-1, 1, n), 0, 3)) * 25, 0.2, 1)
    for _ in range(int(r.integers(2, 4))):
        L = r.uniform(0.5, 1.3)
        at = r.uniform(0, max(0.01, sec - L))
        tt = t(L)
        keys = r.uniform(65, 230, 4)
        f0 = np.interp(tt, np.linspace(0, L, 4), keys) + 9 * np.sin(2 * np.pi * r.uniform(4, 7) * tt)
        ph = 2 * np.pi * np.cumsum(f0) / SR
        tone = sum(np.sin(h * ph) / h for h in range(1, 9))
        am = (0.5 + 0.5 * np.sin(2 * np.pi * r.uniform(7, 15) * tt + r.uniform(0, 6))) ** 2
        shape = np.sin(np.pi * tt / L) ** 0.7
        place(out, band(tone * am * shape, 90, 750) * r.uniform(0.7, 1.0), at)
    for _ in range(int(r.integers(12, 28))):
        L = r.uniform(0.03, 0.07)
        tt = t(L)
        f = np.linspace(r.uniform(300, 520), r.uniform(150, 240), len(tt))
        blip = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-tt / (L * 0.35))
        place(out, blip * r.uniform(0.15, 0.45), r.uniform(0, sec - L))
    ir = band(r.uniform(-1, 1, int(0.08 * SR)), 0, 600) * np.exp(-t(0.08) / 0.02)
    out = np.convolve(out, ir)[:n]
    out *= np.minimum(1, np.minimum(t(sec) / 0.15, (sec - t(sec)) / 0.4))
    save(name, band(out, 25, 1100), 0.85)


def ear_ring():
    """The head rush: a thin ringing that swells and fades, with the room going far away."""
    s = t(4.0)
    x = np.sin(2 * np.pi * 5200 * s) * 0.5 + np.sin(2 * np.pi * 5231 * s) * 0.5
    x *= np.minimum(1, s / 0.6) * np.exp(-np.maximum(0, s - 1.2) / 1.1)
    thud = np.sin(2 * np.pi * 48 * t(0.4)) * env(int(0.4 * SR), 0.005, 0.12)
    place(x, thud * 2.0, 0.0)
    place(x, thud * 1.4, 0.55)
    save("ear_ring", x, 0.5)


def full_groan(name, sec, seed):
    """Overfull: lower, longer, with liquid sloshing under it."""
    r = np.random.default_rng(seed)
    n = int(sec * SR)
    out = band(r.uniform(-1, 1, n), 20, 110) * 0.5
    for _ in range(int(r.integers(2, 4))):
        L = r.uniform(0.8, 1.6)
        at = r.uniform(0, max(0.01, sec - L))
        tt = t(L)
        f0 = np.interp(tt, np.linspace(0, L, 4), r.uniform(40, 120, 4)) + 6 * np.sin(2 * np.pi * r.uniform(3, 5) * tt)
        ph = 2 * np.pi * np.cumsum(f0) / SR
        tone = sum(np.sin(h * ph) / h for h in range(1, 10))
        am = (0.5 + 0.5 * np.sin(2 * np.pi * r.uniform(4, 9) * tt)) ** 2
        place(out, band(tone * am * np.sin(np.pi * tt / L) ** 0.6, 50, 500), at)
    slosh = band(r.uniform(-1, 1, n), 200, 900) * (0.5 + 0.5 * np.sin(2 * np.pi * 2.6 * t(sec))) ** 3 * 0.35
    out += slosh
    ir = band(r.uniform(-1, 1, int(0.1 * SR)), 0, 500) * np.exp(-t(0.1) / 0.025)
    out = np.convolve(out, ir)[:n]
    out *= np.minimum(1, np.minimum(t(sec) / 0.2, (sec - t(sec)) / 0.5))
    save(name, band(out, 20, 900), 0.9)


def heave(name, seed):
    """A sharp breath in, then her throat tightening: strained, low and wet, twice."""
    r = np.random.default_rng(seed)
    out = np.zeros(int(2.0 * SR))
    inh = band(r.uniform(-1, 1, int(0.3 * SR)), 1200, 6000) * np.linspace(0, 1, int(0.3 * SR)) ** 2
    place(out, inh * 0.5, 0.0)
    for k, (at, L, amp) in enumerate(((0.32, 0.6, 1.0), (1.1, 0.45, 0.7))):
        tt = t(L)
        f0 = 85 - 25 * tt / L + 6 * np.sin(2 * np.pi * 11 * tt)
        ph = 2 * np.pi * np.cumsum(f0) / SR
        pulses = (np.sin(ph) > 0.92).astype(float)
        throat = band(pulses + r.uniform(-1, 1, len(tt)) * 0.6, 150, 1100)
        throat *= np.sin(np.pi * tt / L) ** 0.5 * amp
        place(out, throat, at)
    save(name, out, 0.75)


def breath_heavy():
    """Slow, heavy, full breathing. Loops."""
    sec = 6.0
    s = t(sec)
    x = np.zeros_like(s)
    for c in range(3):
        a = c * 2.0
        inn = (s >= a) & (s < a + 0.8)
        out_ = (s >= a + 0.9) & (s < a + 1.9)
        x += band(rng.uniform(-1, 1, len(s)), 500, 3500) * inn * np.sin(np.pi * np.clip((s - a) / 0.8, 0, 1)) ** 2 * 0.6
        x += band(rng.uniform(-1, 1, len(s)), 180, 1400) * out_ * np.sin(np.pi * np.clip((s - a - 0.9) / 1.0, 0, 1)) ** 2
    save("breath_heavy", loopable(x, 0.2), 0.5)


# ---------------------------------------------------------------- the binge: wetter, messier, more of it

def chew_wet(name, seed):
    r = np.random.default_rng(seed)
    out = np.zeros(int(1.0 * SR))
    at = 0.02
    for _ in range(int(r.integers(3, 6))):
        L = r.uniform(0.08, 0.14)
        burst = band(r.uniform(-1, 1, int(L * SR)), 300, 3200) * env(int(L * SR), 0.004, L * 0.3)
        burst *= 0.6 + 0.4 * (r.uniform(0, 1, len(burst)) > 0.6)
        place(out, burst, at)
        # squelch: wet, fast-modulated mids
        sq = band(r.uniform(-1, 1, int(0.12 * SR)), 700, 2400) * (0.5 + 0.5 * np.sin(2 * np.pi * r.uniform(35, 60) * t(0.12))) ** 4
        place(out, sq * env(len(sq), 0.01, 0.04) * 0.8, at + 0.04)
        # lip smack
        sm = band(r.uniform(-1, 1, int(0.015 * SR)), 1800, 6000) * env(int(0.015 * SR), 0, 0.003)
        place(out, sm * 0.9, at + r.uniform(0.1, 0.16))
        at += r.uniform(0.15, 0.22)
    save(name, out, 0.9)


def swallow(name, seed):
    r = np.random.default_rng(seed)
    out = np.zeros(int(0.6 * SR))
    tt = t(0.2)
    f = np.linspace(190, 85, len(tt))
    gulp = np.sin(2 * np.pi * np.cumsum(f) / SR) * env(len(tt), 0.01, 0.06)
    place(out, gulp, 0.08)
    place(out, band(r.uniform(-1, 1, int(0.08 * SR)), 80, 700) * env(int(0.08 * SR), 0.003, 0.02) * 0.8, 0.1)
    place(out, band(r.uniform(-1, 1, int(0.01 * SR)), 1500, 5000) * env(int(0.01 * SR), 0, 0.002) * 0.5, 0.05)
    save(name, out, 0.85)


def slurp(name, seed):
    r = np.random.default_rng(seed)
    sec = 0.7
    n = int(sec * SR)
    x = r.uniform(-1, 1, n)
    out = np.zeros(n)
    for k in range(6):
        seg = slice(k * n // 6, (k + 1) * n // 6)
        out[seg] = band(x[seg], 900 + 300 * k, 2200 + 400 * k)
    out *= (0.5 + 0.5 * np.sin(2 * np.pi * 28 * t(sec))) ** 3 * np.sin(np.pi * t(sec) / sec)
    save(name, out, 0.6)


def crinkle(name, seed):
    r = np.random.default_rng(seed)
    out = np.zeros(int(0.8 * SR))
    for _ in range(int(r.integers(60, 110))):
        at = abs(r.normal(0.3, 0.18))
        if at > 0.75:
            continue
        c = band(r.uniform(-1, 1, int(0.006 * SR)), 2000, 9000) * env(int(0.006 * SR), 0, 0.0015)
        place(out, c * r.uniform(0.2, 1), at)
    save(name, out, 0.7)


def gasp(name, seed):
    r = np.random.default_rng(seed)
    sec = 0.4
    s = t(sec)
    x = band(r.uniform(-1, 1, len(s)), 800, 5000) * (s / sec) ** 1.5
    x += np.sin(2 * np.pi * 170 * s) * 0.15 * (s / sec)
    x *= np.minimum(1, (sec - s) / 0.05)
    save(name, x, 0.7)


def zap():
    """The binge snaps off: an electric crack, a buzz, a pitch falling away."""
    r = np.random.default_rng(5)
    out = np.zeros(int(1.2 * SR))
    s = t(0.6)
    buzz = sum(np.sin(2 * np.pi * 60 * h * s) / h for h in range(1, 14)) * np.exp(-s / 0.18)
    place(out, buzz * 0.6, 0.0)
    for _ in range(40):
        c = r.uniform(-1, 1, int(0.004 * SR)) * env(int(0.004 * SR), 0, 0.001)
        place(out, c * r.uniform(0.5, 1), abs(r.normal(0.08, 0.08)))
    s2 = t(0.9)
    f = 2400 * np.exp(-s2 / 0.15) + 70
    place(out, np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-s2 / 0.35) * 0.7, 0.02)
    save("zap", out, 0.95)


def mukbang_loop():
    """What comes out of the laptop: a streamer eating close to the mic, through tiny speakers. Loops."""
    r = np.random.default_rng(9)
    sec = 12.0
    n = int(sec * SR)
    out = np.zeros(n)
    at = 0.1
    while at < sec - 1.0:
        for _ in range(int(r.integers(3, 6))):
            L = r.uniform(0.06, 0.11)
            place(out, band(r.uniform(-1, 1, int(L * SR)), 600, 5000) * env(int(L * SR), 0.003, L * 0.3), at)
            place(out, band(r.uniform(-1, 1, int(0.1 * SR)), 900, 2600) * (0.5 + 0.5 * np.sin(2 * np.pi * 45 * t(0.1))) ** 4 * 0.5, at + 0.03)
            at += r.uniform(0.16, 0.24)
        # a little "mm" between mouthfuls
        if r.uniform() < 0.6:
            L = r.uniform(0.3, 0.55)
            tt = t(L)
            f0 = 210 + 30 * np.sin(np.pi * tt / L)
            hum = sum(np.sin(2 * np.pi * f0 * h * tt) / h for h in range(1, 6))
            place(out, band(hum, 250, 1500) * np.sin(np.pi * tt / L) * 0.35, at)
            at += L
        if r.uniform() < 0.3:
            place(out, band(r.uniform(-1, 1, int(0.4 * SR)), 1200, 3000) * (0.5 + 0.5 * np.sin(2 * np.pi * 26 * t(0.4))) ** 3 * 0.4, at)
            at += 0.4
        at += r.uniform(0.3, 0.9)
    out = np.tanh(band(out, 350, 5500) * 2.2)    # small laptop speakers
    save("mukbang_loop", loopable(out, 0.3), 0.6)


for fn in (fridge_hum, fan_hum, bite, crunch_dry, sip, can_open, doorbell, phone_buzz, kettle, pour,
           bag_rustle, lights_out, tick, fridge_open, cupboard, static_cut, pen_click):
    fn()
for i in range(5):
    chew(f"chew_{i}", int(rng.integers(3, 6)), rng.uniform(0.4, 1.0))
growl("stomach_0", 2.6, 11)
growl("stomach_1", 2.0, 22)
growl("stomach_2", 3.2, 33)
ear_ring()
full_groan("full_0", 3.4, 44)
full_groan("full_1", 2.8, 55)
heave("heave_0", 66)
heave("heave_1", 77)
breath_heavy()
for i in range(4):
    chew_wet(f"chew_wet_{i}", 100 + i)
for i in range(2):
    swallow(f"swallow_{i}", 110 + i); slurp(f"slurp_{i}", 120 + i); crinkle(f"crinkle_{i}", 130 + i); gasp(f"gasp_{i}", 140 + i)
zap()
mukbang_loop()
print("sounds:", len(os.listdir(OUT)))
