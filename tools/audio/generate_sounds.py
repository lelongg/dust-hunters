import math
import pathlib
import wave

import numpy as np

RATE = 44100
OUTPUT = pathlib.Path(__file__).resolve().parents[2] / "Assets/DustHunters/Resources/Audio"
RANDOM = np.random.default_rng(2026)


def timeline(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def envelope(t, attack, decay):
    return np.minimum(t / attack, 1.0) * np.exp(-np.maximum(t - attack, 0.0) / decay)


def tone(t, start, end=None, curve=1.0):
    end = start if end is None else end
    progress = (t / t[-1]) ** curve
    frequency = start * (end / start) ** progress
    return np.sin(2 * math.pi * np.cumsum(frequency) / RATE)


def filtered_noise(count, low, high):
    spectrum = np.fft.rfft(RANDOM.standard_normal(count))
    frequencies = np.fft.rfftfreq(count, 1 / RATE)
    band = np.exp(-(np.log2(np.maximum(frequencies, 1) / math.sqrt(low * high)) / (0.5 * math.log2(high / low))) ** 4)
    signal = np.fft.irfft(spectrum * band, count)
    return signal / np.max(np.abs(signal))


def bell(seconds, frequency, decay, partials=((1, 1.0), (2.01, 0.45), (3.02, 0.22), (4.8, 0.1))):
    t = timeline(seconds)
    return sum(level * tone(t, frequency * ratio) * envelope(t, 0.004, decay / math.sqrt(ratio)) for ratio, level in partials)


def place(total, *parts):
    mix = np.zeros(int(total * RATE))
    for start, level, signal in parts:
        first = int(start * RATE)
        last = min(len(mix), first + len(signal))
        mix[first:last] += level * signal[: last - first]
    return mix


def save(name, signal, peak=0.8, loop=False):
    signal = signal / np.max(np.abs(signal)) * peak
    if not loop:
        fade = min(len(signal) // 4, int(0.01 * RATE))
        signal[-fade:] *= np.linspace(1, 0, fade)
    data = (signal * 32767).astype("<i2").tobytes()
    with wave.open(str(OUTPUT / f"{name}.wav"), "wb") as target:
        target.setnchannels(1)
        target.setsampwidth(2)
        target.setframerate(RATE)
        target.writeframes(data)


def ambience():
    seconds = 24
    t = timeline(seconds)
    chords = [(110, 164.81, 220, 277.18), (98, 146.83, 220, 246.94), (87.31, 130.81, 196, 261.63), (98, 146.83, 196, 293.66)]
    mix = np.zeros_like(t)
    span = seconds / len(chords)
    for index, chord in enumerate(chords):
        center = (index + 0.5) * span
        distance = np.abs((t - center + seconds / 2) % seconds - seconds / 2)
        swell = np.cos(np.clip(distance / span, 0, 1) * math.pi / 2) ** 2
        for voice, note in enumerate(chord):
            note = round(note * seconds) / seconds
            drift = round(0.13 * (voice + 1) * seconds) / seconds
            mix += swell * np.sin(2 * math.pi * note * t + 0.6 * np.sin(2 * math.pi * drift * t)) / (voice + 1.6)
    air = filtered_noise(len(t), 400, 1600) * (0.5 + 0.5 * np.sin(2 * math.pi * t * 3 / seconds))
    return mix + 0.12 * air


def suction():
    seconds = 4
    t = timeline(seconds)
    air = filtered_noise(len(t), 500, 2600)
    whirl = 0.75 + 0.25 * np.sin(2 * math.pi * 5 * t)
    return air * whirl + 0.12 * np.sin(2 * math.pi * 330 * t + 2 * np.sin(2 * math.pi * 2.5 * t))


def main():
    OUTPUT.mkdir(parents=True, exist_ok=True)
    t = timeline(0.05)
    save("hover", tone(t, 1250) * envelope(t, 0.003, 0.012), 0.25)
    save("press", place(0.18, (0, 1, bell(0.15, 660, 0.05)), (0.045, 0.8, bell(0.13, 990, 0.05))), 0.5)
    save("back", place(0.18, (0, 1, bell(0.15, 740, 0.05)), (0.045, 0.8, bell(0.13, 494, 0.05))), 0.45)
    t = timeline(0.09)
    save("point", tone(t, 520, 1040) * envelope(t, 0.004, 0.03), 0.5)
    t = timeline(0.22)
    save("hit", filtered_noise(len(t), 250, 1400) * envelope(t, 0.004, 0.05) + 0.6 * tone(t, 210, 120) * envelope(t, 0.004, 0.06), 0.6)
    t = timeline(0.42)
    save("clear", place(0.5, (0, 0.6, filtered_noise(len(t), 600, 3200) * np.sin(math.pi * t / t[-1]) ** 2 * (t / t[-1])),
                        (0.2, 0.9, bell(0.3, 784, 0.12)), (0.26, 0.8, bell(0.24, 1175, 0.12))), 0.6)
    t = timeline(0.45)
    save("capture", place(1.1, (0, 0.8, tone(t, 380, 1500, 2) * np.sin(math.pi * t / t[-1]) ** 0.6 * (0.7 + 0.3 * np.sin(2 * math.pi * 26 * t))),
                          (0.42, 1, bell(0.68, 1047, 0.2)), (0.5, 0.9, bell(0.6, 1319, 0.2)), (0.58, 0.9, bell(0.52, 1568, 0.25))), 0.7)
    t = timeline(0.2)
    save("squeak", tone(t, 900, 1500, 0.5) * envelope(t, 0.01, 0.06) * (0.8 + 0.2 * np.sin(2 * math.pi * 38 * t)), 0.4)
    save("locked", place(0.35, (0, 1, bell(0.3, 880, 0.09)), (0.09, 1, bell(0.26, 1320, 0.12))), 0.5)
    save("lost", place(0.45, (0, 1, bell(0.4, 440, 0.12, ((1, 1), (2, 0.3)))), (0.14, 1, bell(0.31, 330, 0.15, ((1, 1), (2, 0.3))))), 0.55)
    save("warning", place(0.62, *[(i * 0.2, 1, bell(0.2, 587, 0.07, ((1, 1), (3, 0.3)))) for i in range(3)]), 0.75)
    save("complete", place(2.4, *[(i * 0.13, 0.9, bell(1.7, note, 0.6)) for i, note in enumerate((523, 659, 784, 1047, 1319))]), 0.75)
    save("levelup", place(1.8, *[(i * 0.09, 0.9, bell(1.2, note, 0.4)) for i, note in enumerate((784, 988, 1175, 1568))]), 0.7)
    save("ambience", ambience(), 0.6, loop=True)
    save("suction", suction(), 0.7, loop=True)


if __name__ == "__main__":
    main()
