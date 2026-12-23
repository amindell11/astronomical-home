"""Shield sounds, synthesised from scratch: struck-glass modes, shard scatter and an energy rim.
usage: python synth.py <clip folder> <out folder>"""
import subprocess, sys, os
from dataclasses import dataclass, field
import numpy as np
from scipy.signal import butter, sosfilt, fftconvolve
from scipy.io import wavfile

SR = 48000
FF = "C:/Users/amind/Miniconda3/Lib/site-packages/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v7.1.exe"
GLASS = np.array([1.0, 2.32, 2.78, 4.25, 5.43, 6.63, 8.21, 9.38])


@dataclass
class Voice:
    name: str
    pitch: float            # main glass note, Hz
    ring: float             # seconds the main note rings
    damp: float             # how much faster the high notes die
    detune: float           # beating between paired notes, share
    buzz: float             # energy-rim amount
    buzz_hz: float          # energy-rim pitch
    thump: float            # low body amount
    thump_hz: float
    crack: float            # noisy fracture amount
    shard_hz: tuple         # shard pitch range
    shard_ring: float
    steps: list = field(default_factory=list)   # recharge notes, semitones


VOICES = [
    Voice("A_crystal", 1318.5, 0.75, 0.9, 0.0025, 0.25, 164.8, 0.25, 90, 0.35, (2600, 11000), 0.11, [0, 2, 4, 7, 9]),
    Voice("B_charged", 1046.5, 0.40, 1.1, 0.0050, 1.00, 130.8, 0.55, 70, 0.55, (2000, 9000), 0.06, [0, 3, 5, 7, 10]),
    Voice("C_heavy", 587.3, 0.30, 1.3, 0.0040, 0.45, 73.4, 1.00, 52, 1.00, (1100, 6500), 0.05, [0, 5, 7]),
]


def t(sec): return np.arange(int(sec * SR)) / SR
def bp(x, lo, hi, order=2): return sosfilt(butter(order, [lo, min(hi, 23000)], "band", fs=SR, output="sos"), x)
def lp(x, hz, order=2): return sosfilt(butter(order, hz, "low", fs=SR, output="sos"), x)
def hp(x, hz, order=2): return sosfilt(butter(order, hz, "high", fs=SR, output="sos"), x)


def attack(x, ms):
    n = min(len(x), max(2, int(ms * SR / 1000)))
    x = x.copy(); x[:n] *= 0.5 - 0.5 * np.cos(np.linspace(0, np.pi, n)); return x


def tail(x, ms=8):
    n = min(len(x), int(ms * SR / 1000)); x = x.copy(); x[-n:] *= np.linspace(1, 0, n); return x


def glass(rng, f0, ring, damp, detune, sec, bright=1.0):
    """A struck piece of glass: stretched, slightly mistuned partials, each a beating pair."""
    time = t(sec); out = np.zeros_like(time)
    for i, r in enumerate(GLASS):
        f = f0 * r * (1 + rng.normal(0, 0.012))
        if f > 17000: continue
        a = bright ** i * (0.55, 1.0, 0.8, 0.75, 0.6, 0.5, 0.4, 0.3)[i] * rng.uniform(0.6, 1.0)
        tau = ring / 3.0 / r ** damp
        for side in (-1, 1):
            out += 0.5 * a * np.exp(-time / tau) * np.sin(2 * np.pi * f * (1 + side * detune) * time + rng.uniform(0, 6.28))
    return attack(out, 0.6)


def shards(rng, v, sec, count, falloff, ring_scale=1.0):
    """Many tiny pieces, thick at first and thinning out."""
    out = np.zeros(int(sec * SR))
    at = np.minimum(rng.exponential(falloff, count), sec - 0.05)
    lo, hi = np.log(v.shard_hz[0]), np.log(v.shard_hz[1])
    for start in at:
        f = np.exp(rng.uniform(lo, hi)); ring = v.shard_ring * ring_scale * rng.uniform(0.4, 1.8) * (3000 / f) ** 0.3
        piece = glass(rng, f, ring * 3, 0.7, 0.003, min(0.35, ring * 5 + 0.01), 0.7)
        s = int(start * SR); e = min(len(out), s + len(piece))
        out[s:e] += piece[:e - s] * rng.uniform(0.15, 1.0) ** 1.6 * np.exp(-start / (falloff * 3))
    return out


def rim(rng, v, sec, f0, rough=1.0):
    """The energy edge: a buzzing tone folded through ring modulation, with a live crackle."""
    time = t(sec)
    wob = 1 + 0.004 * np.sin(2 * np.pi * 5.3 * time + rng.uniform(0, 6))
    ph = 2 * np.pi * np.cumsum(np.broadcast_to(f0, time.shape) * wob) / SR
    tone = np.sin(ph + 2.6 * np.sin(2.005 * ph) + 1.1 * np.sin(7.01 * ph))
    tone *= 0.65 + 0.35 * np.sin(2 * np.pi * 47 * time)
    fizz = bp(rng.normal(0, 1, len(time)), 2500, 9000) * (0.5 + 0.5 * np.sign(np.sin(ph))) * 0.35 * rough
    return hp(tone * 0.6 + fizz, 90)


def thump(v, sec, drop=1.9, tau=0.06):
    time = t(sec); f = v.thump_hz * (1 + (drop - 1) * np.exp(-time / 0.02))
    return attack(np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-time / tau), 1.5)


def crack(rng, v, sec, tau):
    time = t(sec); n = rng.normal(0, 1, len(time)) * np.exp(-time / tau)
    return bp(n, v.pitch * 0.9, 9000)


def space(rng, x, sec, wet, hz=6500):
    time = t(sec); ir = rng.normal(0, 1, len(time)) * np.exp(-time / (sec / 5)); ir[:int(.008 * SR)] = 0
    ir = hp(lp(ir, hz), 250); ir /= np.sqrt((ir ** 2).sum())
    y = np.concatenate([x, np.zeros(len(ir) - 1)])
    return y + wet * fftconvolve(x, ir)


def rms10(x):
    return np.sqrt(np.convolve(x ** 2, np.ones(480) / 480, "same").max())


def level(x, db, drive=1.0):
    """Gentle saturation, then the loudest 10 ms sits at db; peaks held under -1 dB."""
    x = np.tanh(drive * x / np.abs(x).max()) / np.tanh(drive)
    x = x * 10 ** (db / 20) / rms10(x)
    top = 10 ** (-1 / 20)
    if np.abs(x).max() > top: x = top * np.tanh(x / top)
    return tail(x)


def mixdown(*parts):
    out = np.zeros(max(len(p) for p in parts))
    for p in parts: out[:len(p)] += p
    return out


def hit(v, seed, heavy):
    rng = np.random.default_rng(seed)
    f = v.pitch * 2 ** (rng.uniform(-1.6, 1.6) / 12) * (0.84 if heavy else 1.12)
    ring = v.ring * (1.0 if heavy else 0.45); sec = max(0.3, ring * 1.6)
    zap = rim(rng, v, 0.22, v.buzz_hz * (1 + 2.2 * np.exp(-t(0.22) / 0.03))) * np.exp(-t(0.22) / (0.06 if heavy else 0.03))
    body = mixdown(
        glass(rng, f, ring, v.damp, v.detune, sec, 0.95) * 0.55,
        crack(rng, v, 0.12, 0.008 if heavy else 0.004) * 0.9 * v.crack,
        attack(zap, 1) * 0.9 * v.buzz,
        thump(v, 0.3, tau=0.07 if heavy else 0.035) * (0.9 if heavy else 0.3) * v.thump,
        shards(rng, v, 0.5, 9 if heavy else 3, 0.06) * 0.5)
    return level(space(rng, body, 0.5, 0.16 if heavy else 0.08), -13 if heavy else -18, 1.4)


def glow(v, seed, spread, hold, fade):
    """Heard while the shield is in view: swells as it spreads, holds, leaves with the facets."""
    rng = np.random.default_rng(seed); sec = spread + hold + fade; time = t(sec)
    env = np.clip(time / spread, 0, 1) ** 1.5 * (0.5 + 0.5 * np.cos(np.pi * np.clip((time - spread - hold) / fade, 0, 1)))
    bowed = np.zeros_like(time)
    for r, a in ((0.5, 0.7), (0.75, 0.35), (1.0, 0.6), (1.5, 0.22), (2.0, 0.16)):
        for d in (-1, 1):
            bowed += a * np.sin(2 * np.pi * v.pitch * 0.5 * r * (1 + d * 0.0022 * (1 + r)) * time + rng.uniform(0, 6.28))
    bowed *= 0.8 + 0.2 * np.sin(2 * np.pi * 6.1 * time)
    sweep = rim(rng, v, sec, v.buzz_hz, 0.6)
    band = lp(sweep, 900) * 0.6 + sweep * 0.35 * np.exp(-time / 0.35)
    glint = shards(rng, v, sec, int(10 * sec), sec / 2, 0.8) * 0.18
    return level((bowed * 0.32 + band * 0.8 * v.buzz + glint) * env, -29, 0.8)


def shatter(v, seed):
    """0.05 s of strain, the snap, then pieces scattering as the break sweeps round."""
    rng = np.random.default_rng(seed)
    big = [glass(rng, v.pitch * 2 ** (s / 12), v.ring * 1.3, v.damp, v.detune * 2, 1.2, 0.95) for s in (-9, -4, 1)]
    falling = rim(rng, v, 0.7, v.buzz_hz * (0.45 + 2.6 * np.exp(-t(0.7) / 0.09))) * np.exp(-t(0.7) / 0.16)
    late = np.concatenate([np.zeros(int(.05 * SR)), shards(rng, v, 1.3, 90, 0.17)])
    second = np.concatenate([np.zeros(int(.055 * SR)), crack(rng, v, 0.3, 0.03)])
    body = mixdown(
        crack(rng, v, 0.15, 0.012) * 1.1 * v.crack, second * 0.9 * v.crack, sum(big) * 0.36, late * 0.75,
        attack(falling, 2) * 0.95 * v.buzz, thump(v, 0.7, 2.6, 0.16) * 1.3 * v.thump)
    return level(space(rng, body, 1.0, 0.22), -7.5, 1.8)


def chip(v, seed, step, of):
    """One piece landing back in the rim; the notes climb as the shield fills."""
    rng = np.random.default_rng(seed)
    degree = int(step / of * (len(v.steps) * 2 - 0.01))
    semis = v.steps[degree % len(v.steps)] + 12 * (degree // len(v.steps))
    f = v.pitch * 0.5 * 2 ** (semis / 12)
    body = mixdown(glass(rng, f, v.ring * 0.55, v.damp, v.detune, 0.45, 0.8) * 0.6,
                   crack(rng, v, 0.03, 0.002) * 0.5 * v.crack,
                   thump(v, 0.12, tau=0.012) * 0.2 * v.thump)
    return level(space(rng, body, 0.35, 0.10), -26 + 5 * step / of, 1.1)


def charge(v, seed, sec):
    """The bed under the chips: the rim powering back up."""
    rng = np.random.default_rng(seed); time = t(sec); k = time / sec
    tone = rim(rng, v, sec, v.buzz_hz * (0.5 + 0.5 * k), 0.4)
    body = lp(tone, 700) * (0.4 + 0.6 * k) * v.buzz + 0.25 * np.sin(2 * np.pi * v.pitch * 0.25 * time) * k
    return level(attack(tail(body, 60), 250), -29, 0.8)


def full(v, seed):
    """The ring closes: a clear chord and one flash of the rim."""
    rng = np.random.default_rng(seed)
    third = v.steps[2]
    notes = [glass(rng, v.pitch * 2 ** (s / 12), v.ring * 1.8, v.damp, v.detune, 1.6, 0.85) for s in (0, third, 12)]
    late = mixdown(notes[0], np.concatenate([np.zeros(int(.02 * SR)), notes[1]]) * .8, np.concatenate([np.zeros(int(.04 * SR)), notes[2]]) * .6)
    flash = attack(rim(rng, v, 0.6, v.buzz_hz * 2) * np.exp(-t(0.6) / 0.13), 25)
    return level(space(rng, mixdown(late * 0.4, flash * 0.7 * v.buzz, thump(v, 0.3) * 0.3 * v.thump), 1.0, 0.25), -15, 1.2)


def write(path, x):
    wavfile.write(path, SR, (np.clip(x, -1, 1) * 32767).astype(np.int16))


def track(v, clips):
    """Lays the set over the four clips, at the moments measured in their frames."""
    lengths = [n / 30 for n in (132, 118, 59, 157)]
    starts = np.concatenate([[0], np.cumsum(lengths)]); mix = np.zeros((int((starts[-1] + 1) * SR), 2))
    def put(x, at, pan=0.0, gain=1.0):
        s = int(at * SR); e = min(len(mix), s + len(x)); a = (pan + 1) * np.pi / 4
        mix[s:e, 0] += x[:e - s] * np.cos(a) * 1.414 * gain; mix[s:e, 1] += x[:e - s] * np.sin(a) * 1.414 * gain
    rng = np.random.default_rng(5)
    one = starts[0] + 61 / 30
    put(clips["hit_heavy_1"], one); put(glow(v, 40, .25, .55, .7), one)
    many = starts[1] + 11 / 30
    put(glow(v, 41, .25, 2.55, .7), many)
    last = -1
    for i in range(20):
        pick = rng.choice([k for k in range(1, 6) if k != last]); last = pick
        put(clips[f"hit_light_{pick}"], many + 0.1 * i, rng.uniform(-.15, .15), rng.uniform(.8, 1))
    put(clips["break"], starts[2] + 16 / 30)
    refill = starts[3] + 13 / 30; close = starts[3] + 110 / 30
    put(charge(v, 60, close - refill), refill)
    for i in range(28):
        put(clips[f"chip_{i + 1:02d}"], refill + .3 + (close - refill - .35) * i / 27, rng.uniform(-.25, .25))
    put(clips["full"], close); put(glow(v, 42, .05, .75, .7), close)
    return mix


def main(src, out):
    os.makedirs(out, exist_ok=True)
    listing = os.path.join(out, "clips.txt")
    with open(listing, "w") as f:
        for n in ("single_hit", "sustained_fire", "break_turning", "recharge"): f.write(f"file '{src}/{n}.mp4'\n")
    for v in VOICES:
        folder = os.path.join(out, v.name); os.makedirs(folder, exist_ok=True); clips = {}
        for i in range(1, 6): clips[f"hit_light_{i}"] = hit(v, 100 + i, False)
        for i in range(1, 4): clips[f"hit_heavy_{i}"] = hit(v, 200 + i, True)
        clips["break"] = shatter(v, 301)
        for i in range(28): clips[f"chip_{i + 1:02d}"] = chip(v, 400 + i, i, 27)
        clips["full"] = full(v, 500)
        clips["glow"] = glow(v, 40, .25, .55, .7); clips["charge"] = charge(v, 60, 3.2)
        for name, x in clips.items(): write(f"{folder}/{name}.wav", x)
        mix = track(v, clips); print(v.name, "mix peak dB", round(20 * np.log10(np.abs(mix).max()), 1))
        mix *= min(1, 10 ** (-1 / 20) / np.abs(mix).max()); write(f"{out}/{v.name}.wav", mix)
        subprocess.run([FF, "-y", "-v", "error", "-f", "concat", "-safe", "0", "-i", listing, "-i", f"{out}/{v.name}.wav",
                        "-map", "0:v", "-map", "1:a", "-c:v", "libx264", "-crf", "18", "-pix_fmt", "yuv420p", "-r", "30",
                        "-c:a", "aac", "-b:a", "256k", "-shortest", "-movflags", "+faststart", f"{out}/{v.name}.mp4"], check=True)


main(sys.argv[1], sys.argv[2])
