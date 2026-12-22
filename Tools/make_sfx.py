"""Synthesize the game's sound effects as 16-bit mono WAV files.

    python Tools/make_sfx.py [out_dir]

Everything is generated from sine, saw, square and noise sources with envelopes, one-pole filters, soft
saturation and a small Schroeder reverb, from a fixed seed, so re-running gives byte-identical files.
Combat sounds are built in layers so they land: a transient (the crack you feel), a body (what it is), a
sub drop (the weight) and a tail (the space). Loudness between clips is set in code (`Sfx.Mix`), because
Unity normalizes each clip on import. Default output: Assets/_Project/Audio/
"""
import os
import sys
import wave

import numpy as np

RATE = 44100
rng = np.random.default_rng(1701)


# ---------------------------------------------------------------- building blocks

def n_(seconds):
    return int(RATE * seconds)


def t(seconds):
    return np.arange(n_(seconds)) / RATE


def env(n, attack=0.005, release=0.1, curve=2.0):
    """Linear attack, then a power-curve decay to zero over the rest."""
    e = np.ones(n)
    a = max(1, int(RATE * attack))
    e[:a] = np.linspace(0, 1, a)
    tail = n - a
    if tail > 0:
        e[a:] = np.linspace(1, 0, tail) ** curve
    r = min(n, max(1, int(RATE * release)))
    e[-r:] *= np.linspace(1, 0, r)
    return e


def expdecay(seconds, rate, attack=0.001):
    x = t(seconds)
    e = np.exp(-x * rate)
    a = max(1, n_(attack))
    e[:a] *= np.linspace(0, 1, a)
    return e


def sweep(f0, f1, seconds, shape="sine", curve=1.0):
    """A tone gliding from f0 to f1; curve > 1 drops fast and then settles (a punch), < 1 the reverse."""
    x = np.linspace(0, 1, n_(seconds))
    f = f1 + (f0 - f1) * (1 - x) ** curve
    phase = 2 * np.pi * np.cumsum(f) / RATE
    s = np.sin(phase)
    if shape == "square":
        s = np.sign(s)
    elif shape == "saw":
        s = 2 * ((phase / (2 * np.pi)) % 1.0) - 1
    return s


def noise(seconds):
    return rng.uniform(-1, 1, n_(seconds))


def lowpass(x, cutoff):
    """One-pole low-pass; cutoff may be a number or an array the length of x."""
    c = np.broadcast_to(np.asarray(cutoff, dtype=float), x.shape)
    a = 1.0 - np.exp(-2 * np.pi * c / RATE)
    y = np.zeros_like(x)
    acc = 0.0
    for i in range(len(x)):
        acc += a[i] * (x[i] - acc)
        y[i] = acc
    return y


def highpass(x, cutoff):
    return x - lowpass(x, cutoff)


def band(x, lo, hi):
    return highpass(lowpass(x, hi), lo)


def sat(x, drive=2.0):
    """Soft clipping: glues layers together and makes a hit sound louder than its peak."""
    return np.tanh(x * drive) / np.tanh(drive)


def metal(f, seconds, decay=8.0, gain=1.0):
    """Struck plate: inharmonic partials, the high ones dying first."""
    x = t(seconds)
    out = np.zeros(len(x))
    for i, r in enumerate((1.0, 2.76, 5.40, 8.93, 13.34)):
        out += np.sin(2 * np.pi * f * r * x + rng.uniform(0, 6.28)) * np.exp(-x * decay * (1 + i * 0.7)) / (1 + i * 0.8)
    return out * gain


def click(seconds=0.004, gain=1.0):
    """The transient: a few milliseconds of bright noise."""
    return highpass(noise(seconds), 2500) * env(n_(seconds), 0.0002, seconds * 0.6, 1.0) * gain


def mix(*parts):
    n = max(len(p) for p in parts)
    out = np.zeros(n)
    for p in parts:
        out[:len(p)] += p
    return out


def pad(x, before=0.0):
    return np.concatenate([np.zeros(n_(before)), x])


def _comb(y, delay, g):
    c = y.copy()
    for s in range(delay, len(c), delay):
        e = min(s + delay, len(c))
        c[s:e] += g * c[s - delay:e - delay]
    return c


def _allpass(x, delay, g):
    out = np.zeros_like(x)
    for s in range(0, len(x), delay):
        e = min(s + delay, len(x))
        xd = x[s - delay:e - delay] if s >= delay else np.zeros(e - s)
        yd = out[s - delay:e - delay] if s >= delay else np.zeros(e - s)
        out[s:e] = -g * x[s:e] + xd + g * yd
    return out


def reverb(x, seconds=0.8, wet=0.25, damp=4000):
    """A small dark room: four parallel combs tuned to ring for `seconds`, then two allpass diffusers."""
    y = np.concatenate([x, np.zeros(n_(seconds))])
    w = np.zeros_like(y)
    for ms in (29.7, 37.1, 41.1, 43.7):
        d = n_(ms / 1000)
        w += _comb(y, d, 10 ** (-3 * d / (RATE * seconds)))
    w = lowpass(w, damp)
    for ms in (5.0, 1.7):
        w = _allpass(w, n_(ms / 1000), 0.7)
    peak_dry, peak_wet = np.max(np.abs(y)) or 1, np.max(np.abs(w)) or 1
    return y + w / peak_wet * peak_dry * wet


def jitter(f, amount=0.04):
    return f * (1 + rng.uniform(-amount, amount))


# ---------------------------------------------------------------- weapons

def battery():
    # Three autocannon reports, 50 ms apart like the three tracers: clack, bark, thump.
    out = np.zeros(n_(0.4))
    for i in range(3):
        n = n_(0.16)
        bark = lowpass(noise(0.16), np.linspace(5200, 350, n)) * expdecay(0.16, 30)
        thump = sweep(jitter(170), 45, 0.16, curve=3) * expdecay(0.16, 22) * 0.9
        clack = metal(jitter(1150), 0.05, 60, 0.35)
        shot = mix(click(0.003, 0.8), bark, thump, clack)
        start = n_(i * 0.05)
        out[start:start + len(shot)] += shot * (1.0 - i * 0.12)
    return reverb(sat(out, 1.8), 0.55, 0.18)


def lance():
    # Light gathers (rising whine, 0.14 s), then the beam opens: detuned saws over a sub punch, hiss, a long tail.
    cn = n_(0.14)
    x = t(0.14)
    charge = (sweep(180, 1300, 0.14, curve=0.6) + 0.5 * sweep(360, 2600, 0.14, curve=0.6)) * np.linspace(0, 1, cn) ** 2 * (0.7 + 0.3 * np.sin(2 * np.pi * np.linspace(20, 70, cn) * x)) * 0.4
    bn = n_(0.5)
    saws = sum(sweep(f, f * 0.8, 0.5, "saw") for f in (110.0, 110.9, 165.2, 220.6))
    beam = lowpass(saws, np.linspace(5200, 700, bn)) * env(bn, 0.004, 0.2, 1.3) * 0.55
    sing = sweep(2300, 900, 0.5) * env(bn, 0.004, 0.2, 1.8) * 0.25
    hiss = lowpass(noise(0.5), np.linspace(9000, 1200, bn)) * env(bn, 0.002, 0.2, 2.2) * 0.4
    sub = sweep(95, 32, 0.4, curve=2.5) * expdecay(0.4, 7) * 1.0
    body = sat(mix(click(0.004), beam, sing, hiss, sub), 2.2)
    return reverb(mix(charge, pad(body, 0.14)), 1.1, 0.3)


def plasma():
    # A heavy wet launch: a dropping thoom and a bubbling warble that rides the bolt.
    n = n_(0.5)
    x = t(0.5)
    thoom = sweep(260, 60, 0.5, curve=3) * expdecay(0.5, 6) * 1.0
    wob = np.sin(2 * np.pi * 95 * x + 6 * np.sin(2 * np.pi * 23 * x)) * env(n, 0.03, 0.15, 1.2) * 0.5
    goo = lowpass(noise(0.5), 700 + 500 * np.sin(2 * np.pi * 17 * x)) * env(n, 0.01, 0.15, 1.0) * 0.6
    return reverb(sat(mix(click(0.004, 0.5), thoom, wob, goo), 2.0), 0.7, 0.22)


def acid():
    # The plasma launch, higher and thinner, and then it fizzes.
    n = n_(0.6)
    x = t(0.6)
    gulp = sweep(420, 120, 0.3, curve=3) * expdecay(0.3, 10) * 0.8
    pops = (rng.uniform(0, 1, n) > 0.985) * rng.uniform(-1, 1, n)
    fizz = highpass(lowpass(noise(0.6) * (0.4 + 0.6 * np.abs(np.sin(2 * np.pi * 9 * x))) + pops * 2, 7000), 1800) * env(n, 0.05, 0.25, 0.8) * 0.5
    return reverb(sat(mix(gulp, pad(fizz, 0.06)), 1.8), 0.5, 0.18)


def ion():
    # Crackle: noise gated on and off every few milliseconds, over a mains buzz and a falling zap.
    n = n_(0.4)
    gate = np.zeros(n)
    i = 0
    while i < n:
        step = int(rng.uniform(0.003, 0.014) * RATE)
        gate[i:i + step] = rng.uniform(0.1, 1.0) if rng.uniform() > 0.25 else 0.0
        i += step
    crackle = band(noise(0.4), 1200, 7000) * gate * env(n, 0.002, 0.12, 0.8) * 0.8
    x = t(0.4)
    buzz = lowpass(np.sign(np.sin(2 * np.pi * 62 * x)) + 0.5 * np.sign(np.sin(2 * np.pi * 124.5 * x)), 1400) * env(n, 0.01, 0.12, 1.0) * 0.45
    zap = sweep(3400, 300, 0.12, curve=2) * expdecay(0.12, 25) * 0.5
    return reverb(sat(mix(click(0.003), zap, crackle, buzz), 1.6), 0.45, 0.2)


def slug():
    # A mass driver: a hard crack, the whip of something supersonic, a deep thud, and a long echo.
    whip = lowpass(sweep(5200, 180, 0.08, "saw", curve=2), 6000) * expdecay(0.08, 30) * 0.5
    thud = sweep(110, 28, 0.6, curve=3) * expdecay(0.6, 5) * 1.2
    blast = lowpass(noise(0.3), np.linspace(8000, 300, n_(0.3))) * expdecay(0.3, 14) * 0.7
    return reverb(sat(mix(click(0.005, 1.4), whip, thud, blast), 2.5), 1.6, 0.35, 3000)


def missile():
    # Launch: an ignition pop and a rising rush as the motor lights.
    n = n_(0.6)
    ign = sweep(300, 90, 0.12, curve=3) * expdecay(0.12, 18) * 0.8
    rush = lowpass(noise(0.6), np.linspace(400, 5500, n)) * np.sin(np.linspace(0, np.pi, n)) ** 0.6 * 0.8
    roar = lowpass(noise(0.6), 220) * np.sin(np.linspace(0, np.pi, n)) * 1.4
    return reverb(sat(mix(click(0.003, 0.6), ign, pad(rush + roar, 0.03)), 1.8), 0.6, 0.2)


# ---------------------------------------------------------------- impacts

def hit():
    # Hull struck: a crunch, a clang of plate, a sub drop and debris rattling off.
    n = n_(0.35)
    crunch = lowpass(noise(0.35), np.linspace(7000, 300, n)) * expdecay(0.35, 14) * 0.9
    plate = metal(260, 0.5, 9, 0.55)
    sub = sweep(120, 38, 0.3, curve=3) * expdecay(0.3, 10) * 1.0
    rattle = np.zeros(n_(0.45))
    for _ in range(6):
        s = n_(rng.uniform(0.05, 0.35))
        bit = metal(rng.uniform(1500, 3800), 0.04, 70, rng.uniform(0.08, 0.2))
        rattle[s:s + len(bit)] += bit[:len(rattle) - s]
    return reverb(sat(mix(click(0.004, 1.2), crunch, plate, sub, rattle), 2.2), 0.6, 0.2)


def hit_heavy():
    # A hard hit: the same, lower, longer, with a groan of bending structure.
    n = n_(0.7)
    crunch = lowpass(noise(0.7), np.linspace(8000, 200, n)) * expdecay(0.7, 7) * 1.0
    plate = metal(170, 0.9, 5, 0.6)
    sub = sweep(95, 26, 0.6, curve=3) * expdecay(0.6, 5) * 1.3
    groan = lowpass(sweep(150, 70, 0.7, "saw"), 500) * env(n, 0.08, 0.2, 1.0) * 0.35
    rattle = np.zeros(n_(0.8))
    for _ in range(12):
        s = n_(rng.uniform(0.06, 0.6))
        bit = metal(rng.uniform(1200, 4200), 0.05, 60, rng.uniform(0.08, 0.22))
        rattle[s:s + len(bit)] += bit[:len(rattle) - s]
    return reverb(sat(mix(click(0.006, 1.5), crunch, plate, sub, groan, rattle), 2.6), 0.9, 0.25)


def armor():
    # Glances off: a short ping and a ricochet whine.
    ping = metal(1350, 0.25, 18, 0.7)
    ric = sweep(2900, 1500, 0.2, curve=0.7) * env(n_(0.2), 0.005, 0.08, 1.5) * 0.25
    tunk = sweep(200, 90, 0.08, curve=2) * expdecay(0.08, 35) * 0.6
    return reverb(mix(click(0.002, 0.6), tunk, ping, pad(ric, 0.02)), 0.5, 0.2)


def shield():
    # Caught by the shield: a resonant low vwom and a glassy shimmer over it.
    n = n_(0.5)
    x = t(0.5)
    vwom = sweep(210, 120, 0.5, curve=1.5) * (0.6 + 0.4 * np.sin(2 * np.pi * 28 * x)) * env(n, 0.004, 0.2, 1.4) * 0.8
    glass = (np.sin(2 * np.pi * 1320 * x) + np.sin(2 * np.pi * 1987 * x) * 0.6 + np.sin(2 * np.pi * 2640 * x) * 0.3 + np.sin(2 * np.pi * 3510 * x) * 0.2)
    glass = glass * (0.6 + 0.4 * np.sin(2 * np.pi * 41 * x)) * env(n, 0.002, 0.25, 2.0) * 0.3
    zap = lowpass(noise(0.06), 6000) * expdecay(0.06, 50) * 0.6
    return reverb(sat(mix(zap, vwom, glass), 1.4), 0.8, 0.3)


def blast(seconds=0.9):
    # A warhead bursting: crack, boom, rumble.
    n = n_(seconds)
    boom = sweep(110, 30, seconds, curve=3) * expdecay(seconds, 4.5) * 1.2
    rumble = lowpass(noise(seconds), np.linspace(5000, 120, n)) * env(n, 0.002, 0.3, 1.6) * 1.1
    return reverb(sat(mix(click(0.006, 1.5), boom, rumble), 2.4), 1.0, 0.25)


def explosion():
    # A ship dying: the crack and drop, a long rumble, secondary blasts as it breaks up, and the hull groaning.
    secs = 2.4
    n = n_(secs)
    boom = sweep(85, 22, 1.5, curve=3) * expdecay(1.5, 2.2) * 1.4
    rumble = lowpass(noise(secs), np.linspace(4500, 80, n)) * env(n, 0.003, 0.6, 1.4) * 1.2
    groan = lowpass(sweep(140, 55, 1.6, "saw", curve=0.8), 450) * env(n_(1.6), 0.2, 0.5, 1.0) * 0.3
    out = mix(click(0.008, 1.8), boom, rumble, pad(groan, 0.25))
    for at, g in ((0.22, 0.6), (0.48, 0.45), (0.8, 0.3), (1.15, 0.2)):
        sec = sweep(jitter(150, 0.2), 40, 0.35, curve=3) * expdecay(0.35, 9) + lowpass(noise(0.35), 3000) * expdecay(0.35, 12)
        out = mix(out, pad(sec * g, at))
    return reverb(sat(out, 2.4), 1.8, 0.3, 3000)


def pop():
    # A small craft or a salvo going up.
    return blast(0.4)


def torpedo():
    # Whoosh into a heavy impact.
    n = n_(0.3)
    whoosh = lowpass(noise(0.3), np.linspace(400, 3200, n)) * np.linspace(0, 1, n) ** 2 * 0.5
    return mix(whoosh, pad(blast(0.6), 0.28))


def shot():
    n = n_(0.12)
    return (sweep(1200, 300, 0.12, "square") * 0.25 + lowpass(noise(0.12), 3000) * 0.5) * env(n, 0.001, 0.04, 2.5)


# ---------------------------------------------------------------- damage and alarms

def crit():
    # Something vital goes: an electrical short and two alarm blips.
    n = n_(0.2)
    short = band(noise(0.2), 800, 6000) * (rng.uniform(0, 1, n) > 0.6) * expdecay(0.2, 14) * 0.8
    x = t(0.09)
    blip = lambda f: lowpass(np.sign(np.sin(2 * np.pi * f * x)), 3000) * env(len(x), 0.003, 0.02, 0.3) * 0.35
    return reverb(mix(click(0.004), short, pad(blip(880), 0.12), pad(blip(660), 0.24)), 0.6, 0.25)


def overheat():
    # Venting steam and a low alarm pulsing under it.
    n = n_(0.9)
    x = t(0.9)
    steam = highpass(noise(0.9), 2500) * np.sin(np.linspace(0, np.pi, n)) ** 0.5 * 0.6
    alarm = lowpass(sweep(220, 200, 0.9, "saw"), 1200) * (np.sin(2 * np.pi * 4 * x) > 0) * env(n, 0.02, 0.2, 0.6) * 0.35
    return reverb(mix(steam, alarm), 0.7, 0.2)


def fire():
    # A fire on deck: a low roar with crackles.
    n = n_(0.7)
    roar = lowpass(noise(0.7), 900) * env(n, 0.05, 0.3, 1.0) * 0.8
    crackle = highpass(noise(0.7) * (rng.uniform(0, 1, n) > 0.992) * 6, 2000)
    crackle = lowpass(crackle, 7000) * env(n, 0.01, 0.2, 0.6) * 0.5
    return reverb(sat(mix(roar, crackle), 1.5), 0.5, 0.2)


def engine():
    # A fleet under way: a low thrum that swells and dies, quiet enough to hear every turn.
    secs = 1.0
    n = n_(secs)
    x = t(secs)
    shape = np.sin(np.linspace(0, np.pi, n)) ** 1.5
    thrum = (np.sin(2 * np.pi * 55 * x) + 0.5 * np.sin(2 * np.pi * 110.4 * x)) * (0.8 + 0.2 * np.sin(2 * np.pi * 11 * x))
    air = lowpass(noise(secs), np.linspace(300, 1400, n)) * 0.6
    return (thrum * 0.6 + air) * shape


# ---------------------------------------------------------------- interface and run

def ui_click():
    n = n_(0.05)
    return (sweep(900, 500, 0.05, "square") * 0.3 + lowpass(noise(0.05), 4000) * 0.4) * env(n, 0.001, 0.02, 3.0)


def card():
    # A plate sliding onto a console: short filtered swish and a soft tick.
    n = n_(0.14)
    swish = lowpass(noise(0.14), np.linspace(800, 4200, n)) * env(n, 0.03, 0.05, 1.2) * 0.5
    tick = sweep(660, 440, 0.04) * env(n_(0.04), 0.001, 0.02, 2.0) * 0.5
    return mix(swish, pad(tick, 0.1))


def type_blip():
    # One letter of a comms line: a short square blip through a narrow band, like an old teletype on a radio.
    n = n_(0.03)
    tone = sweep(1250, 1150, 0.03, "square") * env(n, 0.001, 0.018, 2.5) * 0.35
    return band(mix(tone, click(0.003, 0.25)), 600, 3500)


def deny():
    n = n_(0.16)
    return sweep(180, 140, 0.16, "square") * env(n, 0.002, 0.05, 1.2) * 0.35


def turn():
    n = n_(0.22)
    return lowpass(noise(0.22), np.linspace(500, 1800, n)) * env(n, 0.05, 0.1, 1.0) * 0.5


def launch():
    n = n_(0.25)
    return (lowpass(noise(0.25), np.linspace(600, 3600, n)) * 0.5 + sweep(220, 660, 0.25) * 0.25) * env(n, 0.02, 0.1, 1.4)


def victory():
    # Cold rising fifths, like a choir pad cut short.
    out = np.zeros(n_(1.3))
    for i, f in enumerate((196.0, 293.66, 392.0)):
        n = n_(0.9)
        x = t(0.9)
        tone = (np.sin(2 * np.pi * f * x) + 0.4 * np.sin(2 * np.pi * f * 2 * x) + 0.2 * np.sin(2 * np.pi * f * 3.01 * x)) * env(n, 0.06, 0.4, 1.3)
        start = n_(i * 0.16)
        out[start:start + n] += tone * 0.3
    return out


def defeat():
    n = n_(1.4)
    x = t(1.4)
    drone = (np.sin(2 * np.pi * 110 * x) + np.sin(2 * np.pi * 116.5 * x) * 0.8 + sweep(220, 98, 1.4) * 0.5) * env(n, 0.05, 0.6, 1.2)
    return mix(drone * 0.4, lowpass(noise(1.4), 300) * env(n, 0.1, 0.6, 1.0) * 0.6)


def jump():
    # Travelling between map nodes: a low swell that cuts off.
    n = n_(0.6)
    return (lowpass(noise(0.6), np.linspace(200, 2400, n)) * 0.5 + sweep(60, 240, 0.6) * 0.5) * np.linspace(0, 1, n) ** 1.5 * env(n, 0.01, 0.03, 0.3)


def coin():
    n = n_(0.2)
    x = t(0.2)
    return (np.sin(2 * np.pi * 1568 * x) + np.sin(2 * np.pi * 2349 * x) * 0.5) * env(n, 0.001, 0.1, 2.2) * 0.35


# ---------------------------------------------------------------- each fleet's own controls

def bell(f, seconds, decay=5.0, gain=1.0):
    """A small cast bell: a hum note, the strike and a minor third over it."""
    x = t(seconds)
    out = np.zeros(len(x))
    for r, g, d in ((0.5, .35, .6), (1.0, 1.0, 1.0), (1.2, .55, 1.3), (1.5, .3, 1.5), (2.0, .5, 1.9), (2.67, .22, 2.6), (4.1, .12, 3.6)):
        out += g * np.sin(2 * np.pi * f * r * x) * np.exp(-x * decay * d)
    out[:n_(0.002)] *= np.linspace(0, 1, n_(0.002))
    return out * gain


def asc_click():   # a heavy stamp: the die falls, the plate answers
    return mix(sweep(190, 58, 0.09, curve=2.5) * expdecay(0.09, 34), click(0.004, .5), metal(410, 0.16, 26, .22), pad(metal(260, 0.10, 34, .15), 0.028))


def asc_hover(f):   # a ceremonial chime, far off
    return bell(f, 0.34, 10)


def con_click():    # a relay: it closes, and the armature lands
    return mix(click(0.003, .9), metal(1900, 0.03, 120, .30), pad(mix(click(0.003, .6), sweep(320, 180, 0.02) * expdecay(0.02, 130) * .6), 0.024))


def con_hover(f):   # a toggle under the finger, with a breath of carrier
    return mix(click(0.002, .8), metal(f, 0.02, 160, .5), band(noise(0.045), 1400, 3200) * env(n_(0.045), 0.004, 0.02) * .16)


def hum(notes, seconds, attack, rate=5.0):
    """Voices close enough to beat against each other."""
    x = t(seconds)
    out = sum(np.sin(2 * np.pi * f * x + .5 * np.sin(2 * np.pi * rate * x + i)) / (1 + i * .5) for i, f in enumerate(notes))
    return out * env(len(x), attack, seconds * .5, 2.2)


def cho_click():    # a soft pulse that swells and lets go
    return mix(hum((196, 197.6, 294, 393), 0.20, 0.012, 9), sweep(150, 90, 0.09) * expdecay(0.09, 30) * .7)


def cho_hover(f):   # crystal, two partials beating
    return mix(hum((f, f * 1.006, f * 1.5, f * 2.76), 0.30, 0.006, 6))


def seal():         # the Prime's seal: weight, wax, and the bell after it
    thud = mix(sweep(140, 38, 0.26, curve=2.6) * expdecay(0.26, 13), lowpass(noise(0.10), 900) * expdecay(0.10, 38) * .8, click(0.004, .5))
    return reverb(mix(sat(thud, 1.8), pad(bell(294, 1.1, 3.2, .30), 0.03), pad(metal(640, 0.2, 18, .10), 0.01)), 0.9, 0.24)


def seal_break():   # a seal cracked: dry snaps and a low fall
    snaps = [pad(mix(click(0.004, .9), metal(1500 - i * 260, 0.05, 60, .35)), at) for i, at in enumerate((0, 0.035, 0.09))]
    return reverb(mix(*snaps, pad(sweep(120, 44, 0.3, curve=1.6) * expdecay(0.3, 10) * .8, 0.05)), 0.6, 0.2)


def vote_tick():    # one lamp on the division board
    return mix(click(0.003, .7), metal(1300, 0.03, 100, .4))


def vote_carried(): # the chair's block, then the all-stations tone
    knock = lambda f: mix(sweep(f, f * .55, 0.07, curve=2) * expdecay(0.07, 40), click(0.003, .5))
    tone = (np.sin(2 * np.pi * 523 * t(0.16)) + .6 * np.sin(2 * np.pi * 784 * t(0.16))) * env(n_(0.16), 0.004, 0.05, .8) * .20
    return reverb(mix(knock(330), pad(knock(300), 0.11), pad(tone, 0.24), pad(band(noise(0.06), 1200, 3000) * env(n_(0.06), .002, .03) * .2, 0.42)), 0.35, 0.16)


def cho_grow():     # something closes round the frame
    n = 0.62
    wet = band(noise(n), 260, 1300) * env(n_(n), 0.18, 0.3, 1.6) * (0.55 + 0.45 * np.sin(2 * np.pi * 13 * t(n))) * .45
    return reverb(mix(hum((131, 132.2, 196, 262), n, 0.16, 4) * .7, wet), 0.6, 0.25)


# ---------------------------------------------------------------- the shipyard

def yard_work():    # a welding arc: it strikes, crackles along the plate and is let go
    n = 0.95
    x = t(n)
    rng = np.random.default_rng(11)
    grain = np.repeat(rng.random(len(x) // 420 + 1) ** 2.2, 420)[:len(x)]      # the arc spits about a hundred times a second
    spit = band(noise(n), 1500, 6500) * lowpass(grain, 900) * 1.5
    buzz = np.sign(np.sin(2 * np.pi * 100 * x)) * lowpass(np.abs(noise(n)), 60)
    return reverb(mix((spit + lowpass(buzz, 1400) * .32) * env(len(x), 0.012, 0.22, .55), click(0.004, .5), metal(720, 0.10, 34, .10)), 0.5, 0.18)


def yard_work_cho():    # something knits: a wet closing, and a chord that settles
    n = 0.95
    wet = band(noise(n), 300, 1500) * (0.5 + 0.5 * np.sin(2 * np.pi * 9 * t(n))) ** 2 * env(n_(n), 0.10, 0.35, 1.2) * .5
    return reverb(mix(wet, hum((220, 221.4, 330, 440), n, 0.22, 3) * .6), 0.7, 0.26)


def yard_dock():    # clamps: two jaws close on a hull, then the pressure is let off
    jaw = lambda f: mix(sweep(f, f * .4, 0.16, curve=2.4) * expdecay(0.16, 20), lowpass(noise(0.05), 1600) * expdecay(0.05, 60) * .6, metal(f * 3.1, 0.22, 17, .20), click(0.004, .5))
    hiss = highpass(noise(0.42), 2600) * env(n_(0.42), 0.02, 0.3, 2.2) * .13
    return reverb(mix(sat(jaw(150), 1.7), pad(sat(jaw(118), 1.7), 0.085), pad(hiss, 0.17)), 0.8, 0.24)


def yard_dock_cho():    # it is taken hold of, gently
    squeeze = band(noise(0.30), 180, 900) * env(n_(0.30), 0.09, 0.15, 1.6) * .6
    return reverb(mix(sweep(130, 62, 0.28, curve=1.8) * expdecay(0.28, 11), squeeze, pad(hum((262, 263.6, 393), 0.5, 0.08, 5) * .28, 0.10)), 0.7, 0.24)


def yard_stamp():   # rubber on a docket, on a steel desk
    return mix(sweep(210, 66, 0.10, curve=2.6) * expdecay(0.10, 30), lowpass(noise(0.05), 1300) * expdecay(0.05, 70) * .8, pad(metal(330, 0.09, 40, .12), 0.012))


def yard_stamp_cho():   # a mark that grows in
    return mix(hum((165, 166.4, 247), 0.24, 0.02, 8), sweep(120, 70, 0.10) * expdecay(0.10, 26) * .8)


SOUNDS = {
    "sfx_lance": lance, "sfx_battery": battery, "sfx_plasma": plasma, "sfx_acid": acid, "sfx_ion": ion,
    "sfx_slug": slug, "sfx_missile": missile, "sfx_torpedo": torpedo, "sfx_shot": shot,
    "sfx_hit": hit, "sfx_hit_heavy": hit_heavy, "sfx_armor": armor, "sfx_shield": shield,
    "sfx_blast": blast, "sfx_explosion": explosion, "sfx_pop": pop,
    "sfx_crit": crit, "sfx_overheat": overheat, "sfx_fire": fire, "sfx_engine": engine,
    "sfx_click": ui_click, "sfx_card": card, "sfx_deny": deny, "sfx_type": type_blip, "sfx_turn": turn, "sfx_launch": launch,
    "sfx_victory": victory, "sfx_defeat": defeat, "sfx_jump": jump, "sfx_coin": coin,
    "sfx_click_asc": asc_click, "sfx_click_con": con_click, "sfx_click_cho": cho_click,
    "sfx_ui_hover_a_asc": lambda: asc_hover(1175), "sfx_ui_hover_b_asc": lambda: asc_hover(1397),
    "sfx_ui_hover_a_con": lambda: con_hover(2300), "sfx_ui_hover_b_con": lambda: con_hover(2700),
    "sfx_ui_hover_a_cho": lambda: cho_hover(880), "sfx_ui_hover_b_cho": lambda: cho_hover(988),
    "sfx_seal": seal, "sfx_seal_break": seal_break, "sfx_vote_tick": vote_tick, "sfx_vote_carried": vote_carried, "sfx_cho_grow": cho_grow,
    "sfx_yard_work": yard_work, "sfx_yard_work_cho": yard_work_cho, "sfx_yard_dock": yard_dock, "sfx_yard_dock_cho": yard_dock_cho,
    "sfx_yard_stamp": yard_stamp, "sfx_yard_stamp_cho": yard_stamp_cho,
}


def write(path, samples):
    # cut the reverb's silent tail (below -60 dB), then a 3 ms fade at each end so nothing clicks
    loud = np.nonzero(np.abs(samples) > np.max(np.abs(samples)) * 0.001)[0]
    samples = samples[:min(len(samples), (loud[-1] if len(loud) else 0) + n_(0.02))].copy()
    f = min(len(samples) // 2, n_(0.003))
    samples[:f] *= np.linspace(0, 1, f)
    samples[-f:] *= np.linspace(1, 0, f)
    peak = np.max(np.abs(samples))
    if peak > 0:
        samples = samples / peak * 0.89
    data = (np.clip(samples, -1, 1) * 32767).astype("<i2")
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(data.tobytes())


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join("Assets", "_Project", "Audio")
    only = set(sys.argv[2:])
    os.makedirs(out, exist_ok=True)
    for name, make in SOUNDS.items():
        if only and name not in only:
            continue
        samples = make()
        write(os.path.join(out, name + ".wav"), samples)
        print(f"{name}.wav  {len(samples) / RATE:.2f}s")


if __name__ == "__main__":
    main()
