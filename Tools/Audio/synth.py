"""The building blocks of Cryptforge's effects: noise, resonators, bells, filters, a short hall and the finishing.

numpy only. Everything random comes from the generator each sound is handed, so a sound is a function of its seed. A sound
is a float array at SR; nothing here writes a file (forge_sounds.py does).
"""
import numpy as np

SR = 44100
TAU = 2 * np.pi

# Partials as shares of the struck pitch: a free bar (a blade), a thick block (the anvil), a church bell, a glass pane.
BAR = (1.0, 2.756, 5.404, 8.933)
BLOCK = (1.0, 1.47, 2.09, 2.56, 3.42, 4.18, 5.37, 6.71)
BELL = (0.5, 1.0, 1.2, 1.5, 2.0, 2.52, 3.01, 4.07, 5.43)
GLASS = (1.0, 2.32, 4.25, 6.63)


def note(name):
    """'D4' -> hertz."""
    steps = {'C': 0, 'D': 2, 'E': 4, 'F': 5, 'G': 7, 'A': 9, 'B': 11}
    n = steps[name[0]]
    rest = name[1:]
    if rest[0] == '#':
        n, rest = n + 1, rest[1:]
    elif rest[0] == 'b':
        n, rest = n - 1, rest[1:]
    return 440.0 * 2 ** ((n + 12 * (int(rest) + 1) - 69) / 12)


def time(seconds):
    return np.arange(int(round(seconds * SR))) / SR


def fall(seconds, tau, attack=0.001):
    """A struck thing's level: a short straight rise, then an exponential fall."""
    t = time(seconds)
    return np.minimum(1, t / max(attack, 1 / SR)) * np.exp(-np.maximum(0, t - attack) / tau)


def curve(seconds, points):
    """A level or pitch through (second, value) points, straight between them."""
    xs, ys = zip(*points)
    return np.interp(time(seconds), xs, ys)


def glide(seconds, start, end, tau):
    """A pitch falling (or rising) from start toward end."""
    return end + (start - end) * np.exp(-time(seconds) / tau)


def tone(pitch, seconds=None, shape='sine', phase=0.0):
    """An oscillator at a fixed or moving pitch. The saw and the square stop below 14 kHz, so they do not alias."""
    if np.isscalar(pitch):
        pitch = np.full(int(round(seconds * SR)), float(pitch))
    angle = phase + TAU * np.cumsum(pitch) / SR
    if shape == 'sine':
        return np.sin(angle)
    top = max(1, int(14000 / max(pitch.max(), 20)))
    out = np.zeros(len(pitch))
    for k in range(1, min(top, 40) + 1):
        if shape == 'square' and k % 2 == 0:
            continue
        out += np.sin(k * angle) / k
    return out * .6


def fm(pitch, ratio, index, seconds):
    """A two-operator bell: index may be an array (the brightness falling)."""
    t = time(seconds)
    return np.sin(TAU * pitch * t + index * np.sin(TAU * pitch * ratio * t))


def modes(pitch, partials, seconds, tau, rng, bright=.7, damping=.55, detune=.004):
    """A struck resonator: each partial quieter (bright) and shorter (damping) than the one under it."""
    t = time(seconds)
    out = np.zeros(len(t))
    for i, partial in enumerate(partials):
        f = pitch * partial * (1 + detune * rng.uniform(-1, 1))
        if f > 17000:
            continue
        level = bright ** i * rng.uniform(.8, 1.1)
        out += level * np.sin(TAU * f * t) * np.exp(-t / (tau * partial ** -damping))
    return out * np.minimum(1, t / .0008)


def band(seconds, low, high, rng, edge=.35):
    """Noise between two pitches, its edges rolled off over a share of an octave. Repeats without a seam."""
    n = int(round(seconds * SR))
    spectrum = np.fft.rfft(rng.standard_normal(n))
    f = np.maximum(np.fft.rfftfreq(n, 1 / SR), 1e-3)
    octave = np.log2(f)
    shape = 1 / (1 + np.exp(-(octave - np.log2(low)) / (edge * .25))) / (1 + np.exp((octave - np.log2(high)) / (edge * .25)))
    x = np.fft.irfft(spectrum * shape, n)
    return x / (np.sqrt(np.mean(x * x)) + 1e-12) * .3


def swept(x, cutoff, resonance=.9, kind='low'):
    """A state-variable filter whose cutoff moves (an array, one value a sample)."""
    cutoff = np.broadcast_to(np.asarray(cutoff, float), x.shape)
    g = np.tan(np.pi * np.minimum(cutoff, SR * .45) / SR)
    k = 1 / resonance
    a1 = 1 / (1 + g * (g + k))
    out = np.empty(len(x))
    s1 = s2 = 0.0
    which = {'low': 0, 'band': 1, 'high': 2}[kind]
    for i in range(len(x)):
        v3 = x[i] - s2
        v1 = a1[i] * (s1 + g[i] * v3)
        v2 = s2 + g[i] * v1
        s1, s2 = 2 * v1 - s1, 2 * v2 - s2
        out[i] = v2 if which == 0 else v1 if which == 1 else x[i] - k * v1 - v2
    return out


def grains(seconds, count, low, high, tau, rng, spread=None, ring=False):
    """Embers or rubble: short damped pings at random moments. spread: how thick and how loud they fall, as (second, weight)
    points, so no lone loud one lands in a tail. ring: a ping past the end comes round to the start (a loop)."""
    n = int(round(seconds * SR))
    out = np.zeros(n)
    weight = np.ones(n) if spread is None else curve(seconds, spread)[:n]
    at = rng.choice(n, size=count, p=weight / weight.sum())
    length = int(tau * 7 * SR)
    t = np.arange(length) / SR
    for i in at:
        f = np.exp(rng.uniform(np.log(low), np.log(high)))
        ping = np.sin(TAU * f * t + rng.uniform(0, TAU)) * np.exp(-t / (tau * rng.uniform(.5, 1.4))) * rng.uniform(.2, 1)
        ping[:16] *= np.linspace(0, 1, 16)
        ping *= (weight[i] / weight.max()) ** .7
        if ring:
            out[(i + np.arange(length)) % n] += ping
            continue
        end = min(n, i + length)
        out[i:end] += ping[:end - i]
    return out


def layer(*parts):
    """Parts laid over one another: each an array, or (array, level), or (array, level, start second)."""
    laid = [(p, 1, 0) if isinstance(p, np.ndarray) else (tuple(p) + (0,))[:3] for p in parts]
    out = np.zeros(max(len(x) + int(at * SR) for x, _, at in laid))
    for x, level, at in laid:
        i = int(at * SR)
        out[i:i + len(x)] += x * level
    return out


def drive(x, amount):
    """Soft clipping: overtones for a low sound, so a phone's speaker still says it."""
    return np.tanh(x * amount) / np.tanh(amount)


def shelf(x, low=None, high=None):
    """Rolls off below low and above high (12 dB an octave), for tone rather than effect."""
    f = np.maximum(np.fft.rfftfreq(len(x) * 2, 1 / SR), 1e-3)
    gain = np.ones(len(f))
    if low:
        gain /= 1 + (low / f) ** 2
    if high:
        gain /= 1 + (f / high) ** 2
    return np.fft.irfft(np.fft.rfft(x, len(x) * 2) * gain, len(x) * 2)[:len(x)]


def hall(x, wet, seconds, rng, dark=4200, before=.012):
    """A short stone hall: the sound against a burst of falling noise, darker as it dies."""
    n = int(seconds * SR)
    t = np.arange(n) / SR
    room = rng.standard_normal(n) * np.exp(-t / (seconds / 5))
    room = shelf(room, 180, dark)
    room *= np.minimum(1, t / .004)
    room /= np.sqrt(np.sum(room * room))
    size = 1 << int(np.ceil(np.log2(len(x) + n)))
    tail = np.fft.irfft(np.fft.rfft(x, size) * np.fft.rfft(room, size), size)[:len(x) + n]
    return layer(x, (tail, wet, before))


def turned(x):
    return x[::-1].copy()


# ---- measures, shared by the finishing and by check_sounds.py ----

def weigh(x, sr=SR):
    """The ear's weighting for loudness (the shape of BS.1770's: the low end out, a lift above 1.5 kHz)."""
    n = max(len(x) * 2, 4096)
    f = np.maximum(np.fft.rfftfreq(n, 1 / sr), 1e-3)
    gain = (f / 60) ** 2 / (1 + (f / 60) ** 2) * (1 + .585 * (f / 1500) ** 2 / (1 + (f / 1500) ** 2))
    return np.fft.irfft(np.fft.rfft(x, n) * gain, n)[:len(x)]


def loudness(x, sr=SR, window=.1):
    """The loudest window's level, dB: a short sound is as loud as its body, not as its average."""
    y = weigh(x, sr) ** 2
    n = int(window * sr)
    if len(y) < n:
        y = np.pad(y, (0, n - len(y)))
    total = np.concatenate(([0], np.cumsum(y)))
    return 10 * np.log10(max(np.max(total[n:] - total[:-n]) / n, 1e-12)) - .69


def finish(x, target, peak=-1.0, tail=None, floor=-58, seconds=None):
    """Trimmed, faded, without an offset, at the category's loudness; a peak over the ceiling is rounded, not cut.
    seconds: a boss's tell, which must last exactly as long as its telegraph, is cut to it instead of trimmed."""
    x = shelf(x, 35)
    if seconds is None:
        top = np.max(np.abs(x))
        loud = np.nonzero(np.abs(x) > top * 10 ** (floor / 20))[0]
        x = x[max(0, loud[0] - 8):loud[-1] + 1]
    else:
        n = int(round(seconds * SR))
        x = np.pad(x, (0, max(0, n - len(x))))[:n]
    out = min(len(x) // 4, int((tail if tail is not None else .02) * SR))
    x = x * np.concatenate((np.ones(len(x) - out), .5 + .5 * np.cos(np.linspace(0, np.pi, out))))
    x[:24] *= .5 - .5 * np.cos(np.linspace(0, np.pi, 24))
    ceiling = 10 ** (peak / 20)
    for _ in range(6):
        x = x * 10 ** ((target - loudness(x)) / 20)
        if np.max(np.abs(x)) > ceiling:
            x = ceiling * np.tanh(x / ceiling)
    x = x * min(1, ceiling / np.max(np.abs(x)))
    ends = np.ones(len(x))
    ends[0] = ends[-1] = 0
    return x * ends
