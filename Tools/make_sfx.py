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


SOUNDS = {
    "sfx_lance": lance, "sfx_battery": battery, "sfx_plasma": plasma, "sfx_acid": acid, "sfx_ion": ion,
    "sfx_slug": slug, "sfx_missile": missile, "sfx_torpedo": torpedo, "sfx_shot": shot,
    "sfx_hit": hit, "sfx_hit_heavy": hit_heavy, "sfx_armor": armor, "sfx_shield": shield,
    "sfx_blast": blast, "sfx_explosion": explosion, "sfx_pop": pop,
    "sfx_crit": crit, "sfx_overheat": overheat, "sfx_fire": fire, "sfx_engine": engine,
    "sfx_click": ui_click, "sfx_card": card, "sfx_deny": deny, "sfx_type": type_blip, "sfx_turn": turn, "sfx_launch": launch,
    "sfx_victory": victory, "sfx_defeat": defeat, "sfx_jump": jump, "sfx_coin": coin,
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
