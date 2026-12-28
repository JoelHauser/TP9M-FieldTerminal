"""Makes the PDA's own sounds from scratch (no samples). The handling sounds come from the game itself.
Run: python make_sounds.py <output folder>   (needs numpy)"""
import sys, os, wave
import numpy as np

SR = 48000
out = sys.argv[-1]; os.makedirs(out, exist_ok=True)
rng = np.random.default_rng(7)

def t(sec): return np.arange(int(SR * sec)) / SR
def silence(sec): return np.zeros(int(SR * sec))
def place(total, *parts):
    a = silence(total)
    for at, s in parts:
        i = int(at * SR); n = min(len(s), len(a) - i); a[i:i + n] += s[:n]
    return a
def band(x, lo, hi):
    """Smooth band-pass, done on the spectrum."""
    f = np.fft.rfftfreq(len(x), 1 / SR); X = np.fft.rfft(x)
    g = 1 / np.sqrt(1 + (lo / np.maximum(f, 1)) ** 6) / np.sqrt(1 + (f / hi) ** 6)
    return np.fft.irfft(X * g, len(x))

def tone(freq, sec, decay=0.0, attack=.006, release=.03):
    """A dull field-radio tone: two slightly detuned sines with a little breath. One flat pitch, never a tune."""
    x = t(sec); wob = 1 + .0025 * np.sin(2 * np.pi * 5.3 * x)
    s = np.sin(2 * np.pi * np.cumsum(freq * wob) / SR) + .5 * np.sin(2 * np.pi * freq * 1.006 * x) + .16 * np.sin(2 * np.pi * freq * 2.01 * x)
    s += .10 * band(rng.standard_normal(len(x)), freq * .6, freq * 1.8)
    return s * np.clip(x / attack, 0, 1) * np.clip((sec - x) / release, 0, 1) * np.exp(-decay * x)
def clunk(weight=1.0, sec=.13, bright=1.0):
    """A stiff military switch: snap, metal plate, then the body of the case."""
    x = t(sec); n = rng.standard_normal(len(x))
    snap = band(n, 900, 4200) * np.exp(-700 * x)
    plate = sum(g * np.sin(2 * np.pi * f * x + p) * np.exp(-k * x) for f, g, k, p in ((640, .30, 95, 0), (1130, .16, 150, 1), (1790, .08, 220, 2)))
    body = np.sin(2 * np.pi * (92 + 60 * np.exp(-90 * x)) * x) * np.exp(-38 * x) + .5 * band(n, 120, 420) * np.exp(-60 * x)
    return bright * (.9 * snap + plate) + 1.1 * weight * body
def static(sec, lo=350, hi=2300):
    """Receiver noise, uneven, with crackle."""
    x = t(sec); n = band(rng.standard_normal(len(x)), lo, hi); k = max(3, int(sec * 26))
    flutter = .4 + .6 * np.interp(x, np.linspace(0, sec, k), rng.random(k))
    pops = np.zeros(len(x)); pops[rng.integers(0, len(x), int(sec * 28))] = rng.uniform(-9, 9, int(sec * 28))
    return 1.6 * n * flutter + .6 * band(pops, 400, 3000)
def hum(sec):
    """Power supply under load."""
    x = t(sec); return np.sin(2*np.pi*100*x) + .6 * np.sin(2*np.pi*200*x + 1) + .3 * np.sin(2*np.pi*300*x + 2) + .12 * np.sin(2*np.pi*500*x)
def fade(s, a, b):
    n = len(s); x = np.arange(n) / SR; return s * np.clip(x / a, 0, 1) * np.clip((n / SR - x) / b, 0, 1)

def speaker(s, lo=190, hi=2300):
    """Small speaker behind a steel grille: muffled, slightly overdriven, with a short case echo."""
    s = band(s, lo, hi); s = s + .5 * band(s, 450, 950); e = np.zeros(len(s))
    for d, g in ((.0017, .28), (.0043, .20), (.0091, .12), (.017, .06)):
        k = int(d * SR); e[k:] += g * s[:-k]
    return np.tanh(1.5 * (s + e)) / 1.2

def save(name, s, peak_db):
    s = s - s.mean(); s = s / np.max(np.abs(s)) * 10 ** (peak_db / 20)
    a, n = 10, int(.002 * SR); s[:a] *= np.linspace(0, 1, a); s[-n:] *= np.linspace(1, 0, n)
    with wave.open(os.path.join(out, name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((s * 32767).astype("<i2").tobytes())
    f = np.fft.rfftfreq(len(s), 1 / SR); p = np.abs(np.fft.rfft(s)) ** 2
    print(f"{name:12} {len(s)/SR:5.2f}s  peak {20*np.log10(np.abs(s).max()):6.1f} dB  rms {20*np.log10(np.sqrt((s**2).mean())):6.1f} dB  centre {(f*p).sum()/p.sum():5.0f} Hz  above 2.5 kHz {100*p[f>2500].sum()/p.sum():4.1f}%")
    return s

S = {}
def button(sec=.10, weight=1.0):
    """A sprung metal button: the dome snaps in, and lets go a little later."""
    x = t(sec); n = rng.standard_normal(len(x))
    ring = sum(g * np.sin(2*np.pi*f*x + p) * np.exp(-k*x) for f, g, k, p in ((1480, .20, 210, 0), (2350, .12, 300, 1), (760, .22, 150, 2)))
    return .8 * band(n, 1100, 5200) * np.exp(-900*x) + ring + .7 * weight * np.sin(2*np.pi*(130 + 70*np.exp(-120*x)) * x) * np.exp(-65*x)
def sweep(f0, f1, sec, bend=2.0):
    """A coil or a picture tube changing its load."""
    x = t(sec); f = f1 + (f0 - f1) * (1 - x / sec) ** bend; return np.sin(2*np.pi*np.cumsum(f) / SR)
def blip(freq, sec=.030): return tone(freq, sec, decay=18, attack=.002, release=.012)

# power on: button, and the page is there: one short soft tone as it unlocks
S["on"] = save("pda_on", place(.36, (0, 1.0 * button()), (.115, .30 * button(.06, .5)), (.05, speaker(place(.24, (0, .22 * fade(static(.05), .002, .03)), (.02, .30 * tone(784, .11, decay=7)))))), -8)
# power off: button, the picture falls together, the receiver cuts out
S["off"] = save("pda_off", place(.62, (0, 1.0 * button()), (.115, .35 * button(.06, .5)), (.02, .16 * fade(sweep(3400, 240, .30, 1.6), .004, .10)),
    (.05, speaker(place(.50, (0, .30 * tone(466, .07, decay=5)), (.10, .30 * tone(311, .11, decay=6)), (.24, .20 * fade(static(.10), .004, .07)))))), -8)
# pad: mechanical only, no beeps
S["tab"] = save("pda_tab", place(.17, (0, .9 * button(.08, .7)), (.07, .28 * button(.05, .3))), -12)
for i, b in enumerate((.9, 1.0, .8), 1):
    S[f"scroll{i}"] = save(f"pda_scroll{i}", b * button(.040, .4), -19)
# objective update: radio keys up, the same flat tone twice, radio drops
S["message"] = save("pda_message", speaker(place(.95, (0, .7 * clunk(.4, .05)), (.02, .30 * fade(static(.20), .004, .12)), (.24, .45 * tone(466, .11)), (.42, .45 * tone(466, .11)),
    (.58, .26 * fade(static(.24), .01, .16)), (.80, .5 * clunk(.3, .05)))), -8)
# refused: one low buzz
S["denied"] = save("pda_denied", speaker(place(.34, (0, .5 * np.tanh(2.2 * tone(147, .27, attack=.004, release=.04)))), lo=110, hi=1500), -10)

# What the plugin gets. Three were picked from make_candidates.py by ear, three are the ones above, and all have the
# loudness at which they were picked. The first versions of the others are not used any more.
import make_candidates as C
final = {}
folder = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "assets", "sounds", "candidates")
def heard(name):
    with wave.open(os.path.join(folder, name + ".wav")) as w: return np.frombuffer(w.readframes(w.getnframes()), "<i2") / 32767
for name, event, sound in (("pda_on", "power", heard("power-made-rubber")), ("pda_pad", "pad", heard("pad-made-rubber")), ("pda_scroll", "scroll", heard("scroll-made-wheel")),
                           ("pda_off", "off", S["off"]), ("pda_denied", "refused", S["denied"]), ("pda_message", "entry", S["message"])):
    final[name], _, short = C.finish(sound, event); C.save(os.path.join(out, name + ".wav"), final[name]); print(f"{name:12} {C.loudness(final[name]):6.1f} dB, {short:.1f} under its level")
for old in ("tab", "scroll1", "scroll2", "scroll3"): os.remove(os.path.join(out, f"pda_{old}.wav"))
gap = silence(.7)
C.save(os.path.join(out, "preview_all.wav"), np.concatenate([np.concatenate((final["pda_" + k], silence(.09) if k == "scroll" else gap)) for k in ("on", "pad", "scroll", "scroll", "scroll", "pad", "message", "denied", "off")]))
# the camera's shutter: the curtain opens and closes, a spring in a small metal box. Last, so that it changes no random number of the others
shut = place(.26, (0, .9 * button(.05, .55)), (.012, .30 * fade(static(.05), .001, .035)), (.085, .8 * button(.07, .8)), (.095, .22 * fade(static(.07), .002, .05)))
final["pda_shutter"], _, short = C.finish(shut, "pad"); C.save(os.path.join(out, "pda_shutter.wav"), final["pda_shutter"]); print(f"pda_shutter  {C.loudness(final['pda_shutter']):6.1f} dB, {short:.1f} under its level")
