"""What can be said of the effects without ears: python Tools/Audio/check_sounds.py [folder for the pictures]

Measures every WAV in Resources/Sound and fails (exit 1) on a click, a clip, an offset, an uneven category, a tell that does
not climb to its blow, a sound a phone's speaker would lose, or a loop with a seam. With a folder it also draws each sound:
its level over its spectrogram, 0-12 kHz (a dashed line every 2 kHz), a white tick every 0.1 s.
"""
import glob
import os
import sys
import wave

import numpy as np

from forge_sounds import AMBIENT, OUT, SOUNDS
from synth import loudness, shelf

# A phone's speaker says little under this.
PHONE_LOW = 450


def read(path):
    with wave.open(path) as f:
        return np.frombuffer(f.readframes(f.getnframes()), '<i2') / 32768, f.getframerate(), f.getnchannels(), f.getsampwidth()


def envelope(x, sr, window=.004):
    n = max(1, int(window * sr))
    return np.sqrt(np.convolve(x * x, np.ones(n) / n, 'same'))


def measure(x, sr):
    env = envelope(x, sr)
    top = int(np.argmax(env))
    peak = env[top]
    risen = np.nonzero(env >= peak * .9)[0][0]
    start = np.nonzero(env >= peak * .1)[0][0]
    after = np.nonzero(env[top:] < peak * .1)[0]
    power = np.abs(np.fft.rfft(x)) ** 2
    f = np.fft.rfftfreq(len(x), 1 / sr)
    # A steep cut at PHONE_LOW: four of shelf's gentle ones.
    phone = x
    for _ in range(4):
        phone = shelf(phone, PHONE_LOW * .55)
    return {
        'seconds': len(x) / sr,
        'attack': (risen - start) / sr * 1000,
        'fall20': (after[0] / sr if len(after) else (len(x) - top) / sr) * 1000,
        'centroid': float(np.sum(f * power) / np.sum(power)),
        'loud': loudness(x, sr),
        'phone': loudness(phone, sr) - loudness(x, sr),
        'peak': 20 * np.log10(np.max(np.abs(x))),
        'offset': abs(float(np.mean(x))),
        'ends': max(abs(x[0]), abs(x[-1])),
        'flat': int(np.sum(np.abs(x) >= 32766 / 32768)),
    }


def problems(name, x, sr, m):
    make, target, _, seconds, _ = SOUNDS[name]
    found = []
    if m['flat'] or m['peak'] > -.8:
        found.append(f"peak {m['peak']:.1f} dB")
    if m['offset'] > .002:
        found.append(f"offset {m['offset']:.4f}")
    if target == AMBIENT:
        # The seam against the loop itself: its step over the usual step, and its hiss in the 10 ms round it.
        step = np.abs(np.diff(x))
        if abs(x[0] - x[-1]) > np.percentile(step, 99.9):
            found.append('a step at the seam')
        ring = np.roll(x, len(x) // 2)
        bright = np.convolve(np.diff(ring, 2) ** 2, np.ones(int(.01 * sr)), 'valid')
        if bright[len(x) // 2 - int(.01 * sr):len(x) // 2 + 1].max() > np.percentile(bright, 99.9):
            found.append('a click at the seam')
        return found
    if m['ends'] > .001:
        found.append('does not start or end at zero')
    if np.abs(x[-int(.002 * sr):]).max() > .03:
        found.append('cut short')
    if abs(m['loud'] - target) > 1.5:
        found.append(f"loudness {m['loud']:.1f}, its category's {target}")
    if m['phone'] < -6:
        found.append(f"a phone loses {-m['phone']:.1f} dB of it")
    if seconds:
        if abs(m['seconds'] - seconds) > .001:
            found.append('not its telegraph long')
        q = len(x) // 4
        first, last = (np.sqrt(np.mean(p * p)) for p in (x[:q], x[-q:]))
        if loudness(x[:int(.2 * sr)], sr) < m['loud'] - 12:
            found.append('is not heard as its mark goes down')
        if last < first * 1.4:
            found.append('does not climb to its blow')
    return found


def spectrogram(x, sr, width, height, top=12000):
    size = 1024
    hop = max(1, len(x) // width)
    padded = np.pad(x, (size // 2, size))
    window = np.hanning(size)
    columns = [np.abs(np.fft.rfft(padded[i * hop:i * hop + size] * window)) for i in range(min(width, len(x) // hop))]
    s = 20 * np.log10(np.array(columns).T + 1e-5)
    rows = np.linspace(0, top / (sr / 2) * (len(s) - 1), height)
    s = np.array([np.interp(rows, np.arange(len(s)), c) for c in s.T]).T
    return np.clip((s - s.max() + 70) / 70, 0, 1)[::-1]


def picture(clips, path):
    from PIL import Image, ImageDraw
    w, h, wave_h, across = 300, 170, 50, 6
    down = -(-len(clips) // across)
    sheet = Image.new('RGB', (across * (w + 10), down * (h + wave_h + 26)), (18, 18, 22))
    draw = ImageDraw.Draw(sheet)
    for i, (label, x, sr, m) in enumerate(clips):
        left, high = i % across * (w + 10) + 5, i // across * (h + wave_h + 26) + 4
        draw.text((left, high), f"{label}  {m['seconds']:.2f}s c{m['centroid']:.0f}", fill=(230, 230, 230))
        s = spectrogram(x, sr, w, h, min(12000, sr // 2))
        rgb = np.stack([np.clip(1.6 * s, 0, 1), np.clip(1.8 * s - .5, 0, 1), np.clip(.5 * s + 2.2 * np.maximum(0, s - .75), 0, 1)], 2)
        pane = Image.fromarray((rgb * 255).astype(np.uint8)).resize((s.shape[1], h))
        sheet.paste(pane, (left, high + 14 + wave_h))
        for k in range(2000, min(12000, sr // 2), 2000):
            y = high + 14 + wave_h + h - int(h * k / min(12000, sr // 2))
            for d in range(0, w, 8):
                draw.line((left + d, y, left + d + 2, y), fill=(90, 90, 110))
        step = max(1, len(x) // w)
        for c in range(min(w, len(x) // step)):
            v = x[c * step:(c + 1) * step]
            mid = high + 14 + wave_h // 2
            draw.line((left + c, mid - v.max() * wave_h / 2, left + c, mid - v.min() * wave_h / 2), fill=(120, 200, 255))
        if m['seconds'] < 5:
            for k in range(1, int(m['seconds'] * 10) + 1):
                c = left + int(k * .1 * sr / step)
                draw.line((c, high + 12 + wave_h, c, high + 16 + wave_h), fill=(255, 255, 255))
    sheet.save(path)


def main(folder):
    bad = 0
    drawn = {}
    print(f"{'':22}   sec  attack  fall20  centre   loud  phone   peak")
    for name in SOUNDS:
        for path in sorted(glob.glob(os.path.join(OUT, name + '_[0-9].wav'))):
            x, sr, channels, width = read(path)
            m = measure(x, sr)
            found = problems(name, x, sr, m)
            if channels != 1 or width != 2:
                found.append('not 16-bit mono')
            bad += len(found)
            label = os.path.basename(path)[:-4]
            print(f"{label:22} {m['seconds']:5.2f} {m['attack']:6.0f}ms {m['fall20']:5.0f}ms {m['centroid']:6.0f}Hz {m['loud']:6.1f} "
                  f"{m['phone']:6.1f} {m['peak']:6.1f}  {'; '.join(found)}")
            drawn.setdefault(SOUNDS[name][1] if SOUNDS[name][1] == AMBIENT else name.split('_')[0] if name.split('_')[0] in ('cast', 'tell', 'slam') else 'rest', []).append((label, x, sr, m))
    if folder:
        os.makedirs(folder, exist_ok=True)
        for sheet, clips in drawn.items():
            picture(clips, os.path.join(folder, f"{'floors' if sheet == AMBIENT else sheet}.png"))
    print('clean' if not bad else f'{bad} problems')
    return 1 if bad else 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1] if len(sys.argv) > 1 else None))
