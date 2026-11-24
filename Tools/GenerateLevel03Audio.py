"""Level 03 soundscape (cold specimen storage); writes only the Level03 audio folder, preserving Levels 01-02."""
from pathlib import Path
import json
import wave
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Assets/_EchoLab/Audio/Level03'
OUT.mkdir(parents=True, exist_ok=True)
RATE = 22050
report = []

def noise(n, seed, lo=40, hi=6000):
    values = np.random.default_rng(seed).normal(size=n)
    frequencies = np.fft.rfftfreq(n, 1 / RATE)
    shape = np.clip((frequencies - lo) / max(lo, 1), 0, 1) * np.clip((hi - frequencies) / (hi * .3), 0, 1)
    filtered = np.fft.irfft(np.fft.rfft(values) * shape / np.sqrt(np.maximum(frequencies, lo)), n=n)
    return filtered / max(np.std(filtered), 1e-8)

def write(name, signal, peak, loop=False):
    if signal.ndim == 1:
        signal = np.column_stack((signal, np.roll(signal, int(.011 * RATE))))
    signal = signal - signal.mean(axis=0)
    edge = int((.03 if loop else .008) * RATE)
    signal[:edge] *= np.linspace(0, 1, edge)[:, None]
    signal[-edge:] *= np.linspace(1, 0, edge)[:, None]
    signal *= peak / max(np.abs(signal).max(), 1e-8)
    assert np.isfinite(signal).all() and np.abs(signal).max() < .95
    with wave.open(str(OUT / (name + '.wav')), 'wb') as handle:
        handle.setnchannels(2); handle.setsampwidth(2); handle.setframerate(RATE)
        handle.writeframes((signal * 32767).astype('<i2').tobytes())
    report.append({'clip': name, 'seconds': round(len(signal) / RATE, 3), 'peak': peak, 'loop': loop})

# Room tone: refrigeration compressors, a breathing vent and sparse dripping water.
t = np.arange(RATE * 32) / RATE
fridge = .30 * np.sin(2 * np.pi * 60 * t) + .16 * np.sin(2 * np.pi * 120.4 * t + .3 * np.sin(2 * np.pi * .0625 * t))
fridge += .07 * np.sin(2 * np.pi * 31.5 * t)
vent = noise(len(t), 3031, 90, 2600) * (.06 + .05 * np.sin(2 * np.pi * .125 * t) ** 2)
drips = np.zeros_like(t)
rng = np.random.default_rng(77)
for start in np.sort(rng.uniform(.5, 31, 11)):
    index = int(start * RATE)
    length = int(.35 * RATE)
    if index + length < len(t):
        local = np.arange(length) / RATE
        drips[index:index + length] += np.sin(2 * np.pi * (1500 + 600 * rng.random()) * local) * np.exp(-local * 55) * .09
write('L03_RoomTone', np.column_stack((fridge + vent + drips, fridge * .92 + np.roll(vent, 701) + np.roll(drips, 1900))), .66, True)

# Tension: slow, detuned choir of glass-like partials, as if the specimens were humming.
swarm = sum(gain * np.sin(2 * np.pi * hz * t + .3 * np.sin(2 * np.pi * .09375 * t)) for hz, gain in
            [(110, .2), (116.5, .16), (233.1, .1), (349.9, .06), (587.5, .03), (880.4, .018)])
swarm += noise(len(t), 913, 300, 7000) * .04 * (.5 + .5 * np.sin(2 * np.pi * .0625 * t) ** 2)
write('L03_Tension', swarm * (.7 + .3 * np.sin(2 * np.pi * .125 * t) ** 2), .62, True)

# Pursuit: faster heartbeat with a dragging, wet scrape.
t = np.arange(RATE * 16) / RATE
phase = t % .46
beat = np.exp(-phase * 31) + .7 * np.exp(-np.maximum(phase - .13, 0) * 40) * (phase >= .13)
pursuit = np.sin(2 * np.pi * 55 * t) * beat * .62
pursuit += np.sin(2 * np.pi * 108 * t + .8 * np.sin(2 * np.pi * 5 * t)) * .1
pursuit += noise(len(t), 452, 240, 6500) * beat * .1
write('L03_Pursuit', pursuit, .80, True)

# The lure: a distorted public-address voice calling a name over and over, 12 seconds.
t = np.arange(RATE * 12) / RATE
call_phase = t % 3.0
envelope = np.where(call_phase < 1.9, np.sin(np.pi * np.clip(call_phase / 1.9, 0, 1)) ** .6, 0)
pitch = 205 - 38 * np.clip(call_phase / 1.9, 0, 1) + 4 * np.sin(2 * np.pi * 5.5 * t)
glottal = np.cumsum(2 * np.pi * pitch / RATE)
voice = sum(np.sin(glottal * k) * (1.0 / k ** 1.15) * g for k, g in
            [(1, 1), (2, .9), (3, .8), (4, .62), (5, .45), (6, .3), (8, .2), (11, .12)])
vowel_mix = .5 + .5 * np.sin(2 * np.pi * (call_phase / 1.9) * 1.0)
formant = np.sin(2 * np.pi * (650 + 350 * vowel_mix) * t) * .08 * envelope
static = noise(len(t), 604, 800, 9000) * (.05 + .08 * (1 - envelope))
crackle = np.where(np.random.default_rng(5).random(len(t)) > .9994, 1.0, 0.0) * noise(len(t), 12, 200, 9000) * .7
speaker = np.tanh(2.6 * (voice * envelope * .45 + formant)) * .8 + static + crackle * .3
tail = np.convolve(speaker, np.exp(-np.arange(int(RATE * .35)) / (RATE * .09)) * .02)[:len(speaker)]
write('L03_SpeakerCall', np.column_stack((speaker + tail, np.roll(speaker + tail, 211))), .86)

(OUT / 'SOUND_CREDITS.txt').write_text(
    'ECHO LAB Level 03 / Specimen storage\n'
    'Room tone, tension, pursuit and the speaker lure are original synthesized sound design (Tools/GenerateLevel03Audio.py).\n'
    'Creature growl and detection sting reuse Level02 clips (NaturesTemper, CC0). Capture screech is the approved Level01 clip.\n'
    'All generated files are stereo PCM16, 22050 Hz.\n\n' + json.dumps(report, indent=2), encoding='utf-8')
print(json.dumps(report, indent=2))
