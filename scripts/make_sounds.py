"""Make assets/sounds from CC0 recordings in the FSD50K dataset. Needs ffmpeg and NumPy.

  python3 scripts/make_sounds.py DIR      DIR keeps the downloads, about 15 MB

Every recording here is marked CC0 in the dataset's own list (dev_clips_info_FSD50K.json and eval_...), which this checks.
The clicks of the crossing are made from nothing. Loops are cut so that they join without a seam.
"""
import json, os, subprocess, sys, urllib.request
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BASE = "https://huggingface.co/datasets/Fhrozen/FSD50k/resolve/main/"
SOURCES = {"car_open": "dev/86229", "car_shut": "dev/50698", "heavy_rain": "dev/380153", "patter": "eval/238016", "car_roof": "dev/369492", "bus_inside": "dev/379379", "bus_outside": "dev/379383", "door_open": "dev/379372",
           "door_close": "dev/379374", "air": "dev/379368", "bell": "dev/434627", "thunder": "eval/197738", "zip_open": "eval/334984", "zip_shut": "eval/334983", "rustle": "dev/180686", "slide_open": "dev/369500", "slide_shut": "eval/195905", "step1": "dev/32635", "step2": "dev/32642", "step3": "dev/32643", "step4": "dev/32644", "city": "eval/344573",
           "switch": "dev/249931", "faucet": "dev/433886", "flushing": "dev/418018", "shower": "dev/238950", "drawer_out": "dev/427305", "drawer_in": "dev/427300", "tinfoil": "dev/337523", "sliding": "eval/125394", "knob": "dev/232763"}
RATE = 44100
rng = np.random.default_rng(28)


def fetch(path, to):
    if os.path.exists(to): return to
    with urllib.request.urlopen(urllib.request.Request(BASE + path, headers={"User-Agent": "curl"})) as r, open(to + ".part", "wb") as f: f.write(r.read())
    os.rename(to + ".part", to)
    return to


def load(d, name):
    part, i = SOURCES[name].split("/")
    info = json.load(open(fetch(f"metadata/{part}_clips_info_FSD50K.json", os.path.join(d, part + "_info.json"))))[i]
    assert "publicdomain/zero" in info["license"], f"{i} is not CC0"
    f = fetch(f"clips/{part}/{i}.wav", os.path.join(d, i + ".wav"))
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", f, "-ac", "1", "-ar", str(RATE), "-f", "f32le", "-"], check=True, capture_output=True).stdout
    print(f"{name}: {info['title']} by {info['uploader']}, freesound {i}")
    return np.frombuffer(raw, "<f4").astype(float)


def shape(x, points):
    """Equaliser: (hertz, decibels) pairs, joined up."""
    f = np.maximum(np.fft.rfftfreq(len(x), 1 / RATE), 1)
    hz, db = zip(*points)
    return np.fft.irfft(np.fft.rfft(x) * 10 ** (np.interp(np.log(f), np.log(hz), db) / 20), len(x))


def level(x, seconds=2):
    """Even out slow changes, or a loop would swell every time round."""
    n = int(seconds * RATE); p = np.concatenate([[0], np.cumsum(np.pad(x ** 2, n, mode="reflect"))])
    r = np.sqrt((p[2 * n:] - p[:-2 * n])[:len(x)] / (2 * n))
    return x / np.maximum(r, r.mean() * .2)


def loop(x, fade=2.0):
    n = int(fade * RATE); t = np.linspace(0, np.pi / 2, n)
    y = x[:-n].copy(); y[:n] = x[:n] * np.sin(t) + x[-n:] * np.cos(t)
    return y


def wide(x):
    """One recording heard twice, half a loop apart: all round instead of from one point."""
    return np.stack([x, np.roll(x, len(x) // 2)], 1)


def save(name, x, rms=None, peak=None, q=4):
    x = x * (rms / np.sqrt((x ** 2).mean()) if rms else peak / np.abs(x).max())
    x = np.clip(x, -.98, .98)
    out = os.path.join(ROOT, "assets/sounds", name + ".ogg")
    ch = 1 if x.ndim == 1 else 2
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(RATE), "-ac", str(ch), "-i", "-", "-c:a", "libvorbis", "-q:a", str(q), "-bitexact", "-map_metadata", "-1", out],
                   input=x.astype("<f4").tobytes(), check=True)
    print(f"  {name}.ogg {len(x) / RATE:.1f} s, {os.path.getsize(out) // 1024} KB")


def ends(x, a=.005, b=.15):
    x = x.copy(); n, m = int(a * RATE), int(b * RATE)
    x[:n] *= np.linspace(0, 1, n); x[-m:] *= np.linspace(1, 0, m)
    return x


def main(d):
    os.makedirs(d, exist_ok=True); os.makedirs(os.path.join(ROOT, "assets/sounds"), exist_ok=True)
    x = lambda n: load(d, n)
    # Drops on the ground close by over a steady roar further off. The roar alone sounds like a waterfall.
    near = loop(level(shape(x("patter"), [(60, -30), (160, -6), (400, 0), (16000, 0)]))); near = np.tile(near / np.sqrt((near ** 2).mean()), 2)
    far = loop(level(shape(x("heavy_rain"), [(60, -30), (160, -6), (400, 0), (6000, 0), (16000, -6)]))[:len(near) + 2 * RATE]); far = far / np.sqrt((far ** 2).mean())
    n = min(len(near), len(far)); assert n == len(near)
    # The near drops are tiled twice, so a quarter turn keeps the two ears apart.
    save("rain_street", np.stack([near + .5 * far, np.roll(near, n // 4) + .5 * np.roll(far, n // 2)], 1), rms=.09)
    save("rain_roof", wide(loop(level(shape(x("car_roof"), [(60, -20), (150, 0), (9000, 0), (16000, -4)])))), rms=.08)
    # Small speakers cannot play the deepest part of the engine; what lies above it is lifted so that they have something.
    save("engine_inside", loop(level(shape(x("bus_inside"), [(25, -12), (45, 0), (110, 0), (220, 9), (900, 10), (4000, 4)]))), rms=.12)
    save("engine_outside", loop(level(shape(x("bus_outside"), [(30, -12), (60, 0), (5000, 0), (12000, -6)])), 1.5), rms=.09)
    save("city", wide(loop(level(shape(x("city"), [(40, -24), (90, 0), (3000, 0), (9000, -12)]), 4), 3)), rms=.05)
    air = shape(x("air"), [(300, -30), (1500, 0), (20000, -6)]); air = air / np.abs(air).max()
    for name, src, at in (("door_open", "door_open", .0), ("door_close", "door_close", .25)):
        y = shape(x(src), [(40, -24), (90, 0), (20000, 0)]); y = y / np.abs(y).max()
        i = int(at * len(y)); n = min(len(air), len(y) - i); y[i:i + n] += .35 * ends(air, b=.2)[:n]
        save(name, ends(y), peak=.7)
    b = x("bell"); b = b[max(0, np.argmax(np.abs(b) > .05 * np.abs(b).max()) - 100):]
    save("bell", ends(b, .001, .3), peak=.6)
    t = shape(x("thunder"), [(25, -12), (45, 6), (300, 0), (1200, -8), (4000, -36)])
    save("thunder", ends(t, 1.5, 5), peak=.8)
    for i in range(1, 5):                   # one shoe at a time; the game varies and alternates them
        k = shape(x(f"step{i}"), [(50, -18), (110, 0), (3500, 0), (9000, -14)]); k = k[max(0, np.argmax(np.abs(k) > .08 * np.abs(k).max()) - 150):][:int(.42 * RATE)]
        save(f"step{i}", ends(k, .002, .12), peak=.7)
    car(d)
    bag(d)
    shop(d)
    made()
    key()
    home(d)


def car(d):
    """The door of a taxi: the catch, and the thud."""
    for name, long in (("car_open", .9), ("car_shut", .8)):
        y = shape(load(d, name), [(40, -18), (80, 0), (6000, 0), (14000, -10)]); at = int(np.argmax(np.abs(y))); a = max(0, at - int((.35 if name == "car_open" else .12) * RATE))
        save(name, ends(y[a:a + int(long * RATE)], .01, .25), peak=.7)


def bag(d):
    """The bag: its zip, and something moving in it."""
    for name in ("zip_open", "zip_shut"):
        y = shape(load(d, name), [(60, -24), (200, 0), (7000, 0), (15000, -8)]); on = np.flatnonzero(np.abs(y) > .08 * np.abs(y).max())
        y = y[max(0, on[0] - 400):on[-1] + 2000]; save(name, ends(y[:int(.75 * RATE)], .01, .12), peak=.6)
    # The liveliest third of a second that is not the loudest: cloth, not something knocking about.
    y = shape(load(d, "rustle"), [(80, -24), (300, 0), (7000, 0), (15000, -8)]); n = int(.34 * RATE)
    parts = [y[i:i + n] for i in range(0, len(y) - n, n // 3)]; loud = np.array([np.sqrt((p ** 2).mean()) for p in parts]); peaky = np.array([np.abs(p).max() for p in parts]) / np.maximum(loud, 1e-9)
    save("rustle", ends(parts[int(np.argmin(np.where(loud > np.median(loud), peaky, 1e9)))], .04, .20), peak=.6)


def shop(d):
    """An automatic glass door."""
    for name, long in (("slide_open", 1.3), ("slide_shut", 1.6)):
        y = shape(load(d, name), [(50, -18), (110, 0), (6000, 0), (14000, -10)]); n = int(long * RATE); hop = RATE // 10
        loud = [np.sqrt((y[i:i + n] ** 2).mean()) for i in range(0, max(1, len(y) - n), hop)]; a = int(np.argmax(loud)) * hop
        save(name, ends(y[a:a + n], .05, .35), peak=.6)


def made():
    """Sounds made from nothing."""
    # The card reader: two short tones.
    s = np.arange(int(.30 * RATE)) / RATE; tone = lambda f, a, b: np.sin(2 * np.pi * f * s) * np.clip((s - a) * 300, 0, 1) * np.clip((b - s) * 200, 0, 1)
    save("tap", tone(1975, .01, .11) + .8 * tone(2637, .125, .26) + .12 * tone(3950, .01, .11), peak=.5)
    # The bell of the shop: two soft strokes, high and low.
    s = np.arange(int(1.5 * RATE)) / RATE; stroke = lambda f, a: np.where(s > a, sum(g * np.sin(2 * np.pi * f * k * (s - a)) * np.exp(-(s - a) * (3.2 + 1.6 * k)) for k, g in ((1, 1), (2.76, .22), (5.4, .08))) * np.clip((s - a) * 500, 0, 1), 0)
    save("chime", ends(stroke(740, .02) + .9 * stroke(587, .48), .001, .3), peak=.5)
    # The box at the crossing knocks: ten a second for the green man, five while he flashes, slowly for the red.
    n = int(.045 * RATE); s = np.arange(n) / RATE
    knock = (np.sin(2 * np.pi * 1180 * s) * np.exp(-s * 160) + .5 * np.sin(2 * np.pi * 2630 * s) * np.exp(-s * 260) + .25 * rng.standard_normal(n) * np.exp(-s * 900)) * np.minimum(1, s * 4000)
    for name, seconds, count in (("knock_green", 2, 20), ("knock_flash", 2, 10), ("knock_red", 4, 4)):
        y = np.zeros(seconds * RATE)
        for i in range(count): j = i * len(y) // count + 200; y[j:j + n] += knock
        save(name, y, peak=.6)


def key():
    """A bunch of keys, one of them pushed into a lock and turned twice. Made from nothing too."""
    r = np.random.default_rng(7); y = np.zeros(int(1.75 * RATE))
    def ring(at, parts, loud, noise=0, quick=900):
        n = min(int(.35 * RATE), len(y) - int(at * RATE)); s = np.arange(n) / RATE
        y[int(at * RATE):int(at * RATE) + n] += loud * np.minimum(1, s * 6000) * (sum(g * np.sin(2 * np.pi * f * s + r.uniform(0, 6)) * np.exp(-s * k) for f, g, k in parts) + noise * r.standard_normal(n) * np.exp(-s * quick))
    for at in np.sort(np.concatenate([r.uniform(.02, .50, 13), r.uniform(1.0, 1.35, 5)])): ring(at, [(f, 1 / (i + 1), r.uniform(28, 70)) for i, f in enumerate(r.uniform(2900, 8800, 4))], r.uniform(.10, .30))
    for i in range(6): ring(.60 + i * .032 + r.uniform(0, .006), [(r.uniform(2200, 3400), .4, 300)], .22, .8, 700)       # over the pins
    for at, loud in ((1.02, .75), (1.36, 1)): ring(at, [(170, .9, 38), (410, .7, 60), (1150, .5, 110), (2300, .25, 160)], loud, .7, 260)
    save("key_turn", ends(y, .003, .15), peak=.6)


def liveliest(x, long):
    """The loudest stretch of this many seconds."""
    n = int(long * RATE); hop = RATE // 20; loud = [np.sqrt((x[i:i + n] ** 2).mean()) for i in range(0, max(1, len(x) - n), hop)]; a = int(np.argmax(loud)) * hop; return x[a:a + n]


def home(d):
    """A flat: switches, water, drawers, a window, a blind, a duck."""
    y = shape(load(d, "switch"), [(80, -24), (200, 0), (9000, 0), (15000, -8)]); at = int(np.argmax(np.abs(y))); y = y[max(0, at - int(.012 * RATE)):][:int(.13 * RATE)]
    save("switch_on", ends(y, .002, .05), peak=.5); save("switch_off", ends(np.interp(np.arange(0, len(y), .90), np.arange(len(y)), y), .002, .05), peak=.42)
    # Running water, long enough to go round without being noticed.
    for name, src, eq in (("water", "faucet", [(90, -24), (250, 0), (7000, 0), (15000, -6)]), ("shower", "shower", [(90, -24), (220, 0), (9000, 0), (16000, -4)])): save(name, loop(level(shape(liveliest(load(d, src), 7), eq), 1), 1), rms=.07)
    y = shape(load(d, "flushing"), [(50, -24), (110, 0), (7000, 0), (15000, -8)]); on = np.flatnonzero(np.abs(y) > .10 * np.abs(y).max()); save("flush", ends(y[max(0, on[0] - 800):][:int(7.5 * RATE)], .02, 2.5), peak=.6)
    for name, src, long in (("drawer_open", "drawer_out", .95), ("drawer_shut", "drawer_in", .9), ("foil", "tinfoil", .75), ("window_open", "sliding", 1.35), ("knob", "knob", .6)):
        y = shape(load(d, src), [(60, -24), (130, 0), (8000, 0), (15000, -8)]); save(name, ends(liveliest(y, long), .02, .2), peak=.55)
    y = shape(load(d, "sliding"), [(60, -24), (130, 0), (8000, 0), (15000, -8)]); y = liveliest(y, 1.35)[::-1].copy(); r = np.random.default_rng(3); s = np.arange(int(.25 * RATE)) / RATE
    thud = (np.sin(2 * np.pi * 95 * s) * np.exp(-s * 34) + .35 * np.sin(2 * np.pi * 420 * s) * np.exp(-s * 60) + .25 * r.standard_normal(len(s)) * np.exp(-s * 220)) * np.minimum(1, s * 3000); y /= np.abs(y).max(); y = np.concatenate([y * .6, np.zeros(len(thud))]); y[-len(thud) - 2000:-2000] += thud; save("window_shut", ends(y, .15, .1), peak=.6)
    # Made from nothing: slats of wood knocking together, a lid of china, something put down on wood, a flap, a squeeze.
    def knocks(long, count, hz, ring, spread, loud=lambda t: 1):
        y = np.zeros(int(long * RATE))
        for a in np.sort(r.uniform(.01, long - .12, count)): n = int(.1 * RATE); t = np.arange(n) / RATE; f = hz * r.uniform(1 - spread, 1 + spread); y[int(a * RATE):int(a * RATE) + n] += r.uniform(.3, 1) * loud(a / long) * (np.sin(2 * np.pi * f * t) + .5 * np.sin(2 * np.pi * f * 2.63 * t) + .3 * r.standard_normal(n) * np.exp(-t * 900)) * np.exp(-t * ring) * np.minimum(1, t * 5000)
        return y
    save("blind_turn", ends(knocks(.42, 26, 1500, 190, .35, lambda t: .4 + t), .003, .08), peak=.4); save("blind_move", loop(np.concatenate([knocks(1.2, 60, 1350, 170, .4)] * 2), .3), rms=.05)
    save("lid_up", ends(knocks(.30, 2, 900, 60, .2), .003, .1), peak=.35); n = int(.32 * RATE); s = np.arange(n) / RATE; save("lid_down", ends((np.sin(2 * np.pi * 210 * s) * np.exp(-s * 26) + .6 * np.sin(2 * np.pi * 1180 * s) * np.exp(-s * 44) + .4 * r.standard_normal(n) * np.exp(-s * 420)) * np.minimum(1, s * 4000), .001, .1), peak=.6)
    n = int(.22 * RATE); s = np.arange(n) / RATE; save("put_down", ends((np.sin(2 * np.pi * 150 * s) * np.exp(-s * 46) + .3 * np.sin(2 * np.pi * 640 * s) * np.exp(-s * 80) + .3 * r.standard_normal(n) * np.exp(-s * 380)) * np.minimum(1, s * 3000), .001, .08), peak=.5)
    s = np.arange(int(.36 * RATE)) / RATE; f = 900 + 520 * np.sin(np.pi * np.minimum(1, s / .30)) ** .7; ph = np.cumsum(2 * np.pi * f / RATE); q = np.sin(ph) + .55 * np.sin(2 * ph) + .3 * np.sin(3 * ph) + .12 * r.standard_normal(len(s)); save("duck", ends(q * np.sin(np.pi * np.minimum(1, s / .33)) ** .5 * (1 + .25 * np.sin(2 * np.pi * 34 * s)), .01, .06), peak=.4)
    s = np.arange(int(.09 * RATE)) / RATE; save("ac_on", ends(np.sin(2 * np.pi * 2350 * s), .004, .02), peak=.22); save("ac_hum", wide(loop(shape(r.standard_normal(int(7 * RATE)), [(40, -30), (110, 0), (400, -4), (1400, -18), (6000, -40)]), 1.5)), rms=.05); save("tap_shut", ends(knocks(.17, 1, 1700, 110, .05), .001, .05), peak=.3)


if __name__ == "__main__": main(sys.argv[1]) if len(sys.argv) == 2 else sys.exit(__doc__)
