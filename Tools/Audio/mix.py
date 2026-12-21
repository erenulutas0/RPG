"""Renders what the SoundDirector decided (Tools/CombatChecks SoundMinuteResearch) as the phone's mixer would: every play on
its voice at its pitch, cut when the voice is taken, its category's level of that frame on it. Nothing is limited or made
louder, so a clipped mix shows as one.

  python mix.py <folder of the tapes> <folder for the WAVs>     renders minute, catalogue, horde and horde-tells
  python mix.py <folder of the tapes> --masking                 how far each tell stands out of the horde
"""
import csv
import os
import sys
import wave

import numpy as np

from check_sounds import read
from synth import SR as RATE

CLIPS = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets', '_Project', 'Resources', 'Sound')
CATEGORIES = ('crowd', 'reward', 'hero', 'danger', 'ui')
FIRST = (0, 5, 8, 12, 16)  # SoundBook's voices
FLOOR = 'floor_foundry_1'
BANDS = ((450, 900), (900, 1800), (1800, 3600), (3600, 7200))  # where a phone's speaker plays


def clip(name):
    x, rate, _, _ = read(os.path.join(CLIPS, name + '.wav'))
    if rate != RATE:
        x = np.interp(np.arange(int(len(x) * RATE / rate)) * rate / RATE, np.arange(len(x)), x)
    return x


def write(path, x):
    with wave.open(path, 'wb') as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(RATE)
        f.writeframes((np.clip(x, -1, 1) * 32767).astype('<i2').tobytes())


def tape(folder, name):
    with open(os.path.join(folder, name + '-plays.csv')) as f:
        plays = list(csv.DictReader(f))
    with open(os.path.join(folder, name + '-levels.csv')) as f:
        levels = list(csv.DictReader(f))
    return plays, levels


def render(folder, name, floor=True):
    """The mix and, apart, each category's share of it."""
    plays, levels = tape(folder, name)
    times = np.array([float(l['time']) for l in levels])
    n = int((times[-1] + 1 / 60) * RATE)
    at = np.arange(n) / RATE
    gains = {c: np.interp(at, times, [float(l[c]) for l in levels]) for c in CATEGORIES + ('ambient',)}
    parts = {c: np.zeros(n) for c in CATEGORIES}
    loaded = {}
    taken = {}
    for p in reversed(plays):  # backwards, so a voice's next play is known: it ends this one
        start, voice = int(float(p['start']) * RATE), int(p['voice'])
        if p['clip'] not in loaded:
            loaded[p['clip']] = clip(p['clip'])
        x = loaded[p['clip']]
        pitch = float(p['pitch'])
        if pitch != 1:
            x = np.interp(np.arange(int(len(x) / pitch)) * pitch, np.arange(len(x)), x)
        end = min(n, start + len(x), taken.get(voice, n))
        taken[voice] = start
        category = CATEGORIES[sum(voice >= f for f in FIRST) - 1]
        parts[category][start:end] += x[:end - start] * float(p['volume'])
    for c in CATEGORIES:
        parts[c] *= gains[c]
    if floor:
        loop = clip(FLOOR)
        parts['ambient'] = np.resize(loop, n) * gains['ambient']
    return sum(parts.values()), parts, plays


def power(x, low, high):
    spectrum = np.abs(np.fft.rfft(x * np.hanning(len(x)))) ** 2
    f = np.fft.rfftfreq(len(x), 1 / RATE)
    return 10 * np.log10(spectrum[(f >= low) & (f < high)].sum() + 1e-12)


def masking(folder):
    """Each tell over everything else that sounds with it, band by band, as it begins and over its whole length."""
    _, parts, plays = render(folder, 'horde-tells')
    _, plain, _ = render(folder, 'horde')
    others = sum(parts[c] for c in parts if c != 'danger')
    unducked = sum(plain[c] for c in plain if c != 'danger')
    worst = 99
    print('%-20s %-36s %-36s %s' % ('dB over the horde', 'its first 300 ms, by band', 'all of it, by band', 'best band without ducking'))
    for p in plays:
        if not p['clip'].startswith('tell_'):
            continue
        start = int(float(p['start']) * RATE)
        length = len(clip(p['clip']))
        rows = []
        for n in (int(.3 * RATE), length):
            here = slice(start, start + n)
            rows.append([power(parts['danger'][here], *b) - power(others[here], *b) for b in BANDS])
        bare = max(power(parts['danger'][start:start + length], *b) - power(unducked[start:start + length], *b) for b in BANDS)
        worst = min(worst, max(rows[0]), max(rows[1]))
        print('%-20s %-36s %-36s %5.1f' % (p['clip'], ' '.join('%7.1f' % r for r in rows[0]), ' '.join('%7.1f' % r for r in rows[1]), bare))
    print('the least a tell stands out in its best band: %.1f dB' % worst)


def main():
    folder, out = sys.argv[1], sys.argv[2]
    if out == '--masking':
        masking(folder)
        return
    os.makedirs(out, exist_ok=True)
    for name in ('minute', 'catalogue', 'horde', 'horde-tells'):
        mix, _, plays = render(folder, name, floor=name != 'catalogue')
        over = np.count_nonzero(np.abs(mix) > 1)
        write(os.path.join(out, name + '.wav'), mix)
        print('%-12s %5.1f s, %4d plays, peak %5.1f dBFS, %d samples over full' %
              (name, len(mix) / RATE, len(plays), 20 * np.log10(np.abs(mix).max()), over))


if __name__ == '__main__':
    main()
