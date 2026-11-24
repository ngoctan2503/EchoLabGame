"""Level 07 soundscape (flooding pump hall); writes only the Level07 audio folder, preserving Levels 01-06."""
from pathlib import Path
import json
import wave
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Assets/_EchoLab/Audio/Level07'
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
        signal = np.column_stack((signal, np.roll(signal, int(.013 * RATE))))
    signal = signal - signal.mean(axis=0)
    edge = int((.04 if loop else .008) * RATE)
    signal[:edge] *= np.linspace(0, 1, edge)[:, None]
    signal[-edge:] *= np.linspace(1, 0, edge)[:, None]
    signal *= peak / max(np.abs(signal).max(), 1e-8)
    assert np.isfinite(signal).all() and np.abs(signal).max() < .95
    with wave.open(str(OUT / (name + '.wav')), 'wb') as handle:
        handle.setnchannels(2); handle.setsampwidth(2); handle.setframerate(RATE)
        handle.writeframes((signal * 32767).astype('<i2').tobytes())
    report.append({'clip': name, 'seconds': round(len(signal) / RATE, 3), 'peak': peak, 'loop': loop})

# Room tone: dripping pipes, distant groaning metal and a low pressure rumble.
t = np.arange(RATE * 32) / RATE
rumble = .24 * np.sin(2 * np.pi * 34 * t) + .12 * np.sin(2 * np.pi * 68.4 * t + .5 * np.sin(2 * np.pi * .07 * t))
air = noise(len(t), 7071, 60, 1800) * (.08 + .035 * np.sin(2 * np.pi * .0625 * t) ** 2)
drips = np.zeros_like(t)
rng = np.random.default_rng(17)
for start in np.sort(rng.uniform(.4, 31.2, 14)):
    index = int(start * RATE); length = int(.4 * RATE); local = np.arange(length) / RATE
    hz = 900 + 900 * rng.random()
    drips[index:index + length] += np.sin(2 * np.pi * hz * local * (1 - local * .7)) * np.exp(-local * 42) * .1
groan = np.sin(2 * np.pi * (140 + 22 * np.sin(2 * np.pi * .047 * t)) * t) * (np.sin(2 * np.pi * .031 * t) ** 8) * .06
write('L07_RoomTone', np.column_stack((rumble + air + drips + groan, rumble * .95 + air + np.roll(drips, 2100) + groan)), .62, True)

# Tension: submerged low choir with slow beating.
tension = sum(gain * np.sin(2 * np.pi * hz * t + .3 * np.sin(2 * np.pi * .08 * t)) for hz, gain in
              [(73.4, .22), (74.2, .2), (110.1, .12), (146.9, .08), (293.6, .04), (440.4, .02)])
tension += noise(len(t), 1313, 200, 5200) * .03 * (.4 + .6 * np.sin(2 * np.pi * .125 * t) ** 2)
write('L07_Tension', tension * (.72 + .28 * np.sin(2 * np.pi * .0625 * t) ** 2), .58, True)

t = np.arange(RATE * 16) / RATE
phase = t % .5
beat = np.exp(-phase * 30) + .65 * np.exp(-np.maximum(phase - .15, 0) * 38) * (phase >= .15)
pursuit = np.sin(2 * np.pi * 51 * t) * beat * .62 + np.sin(2 * np.pi * 102 * t + .7 * np.sin(2 * np.pi * 5 * t)) * .1
pursuit += noise(len(t), 715, 260, 6800) * beat * .09
write('L07_Pursuit', pursuit, .78, True)

# Water loop: rushing and lapping water (seamless 8 s), volume is driven by the rising level.
t = np.arange(RATE * 8) / RATE
rush = noise(len(t), 4242, 120, 3800) * (.5 + .2 * np.sin(2 * np.pi * (1 / 4) * t))
lap = noise(len(t), 4243, 40, 500) * (.4 + .35 * np.sin(2 * np.pi * (1 / 2) * t) ** 2)
bubbles = np.zeros_like(t)
rng = np.random.default_rng(99)
for start in np.sort(rng.uniform(.2, 7.6, 22)):
    index = int(start * RATE); length = int(.12 * RATE); local = np.arange(length) / RATE
    bubbles[index:index + length] += np.sin(2 * np.pi * (500 + 1800 * rng.random()) * local * (1 + local * 8)) * np.exp(-local * 40) * .12
write('L07_WaterLoop', rush + lap + bubbles, .6, True)

# Pump loop: a heavy electric motor with a rhythmic piston thump (seamless 4 s).
t = np.arange(RATE * 4) / RATE
thump = np.exp(-(t % .5) * 22) * np.sin(2 * np.pi * 62 * t)
motor = .5 * np.sin(2 * np.pi * 96 * t) + .25 * np.sin(2 * np.pi * 192.3 * t) + .1 * np.sin(2 * np.pi * 288.6 * t)
whine = .05 * np.sin(2 * np.pi * (1200 + 80 * np.sin(2 * np.pi * .5 * t)) * t)
write('L07_PumpLoop', thump * .9 + motor * .6 + whine + noise(len(t), 77, 200, 4500) * .05, .62, True)

(OUT / 'SOUND_CREDITS.txt').write_text(
    'ECHO LAB Level 07 / Pump hall\n'
    'All Level 07 clips are original synthesized sound design (Tools/GenerateLevel07Audio.py).\n'
    'Creature growl and detection sting reuse Level02 clips (NaturesTemper, CC0). Overhead footsteps use the generated monster-step cue. Capture screech is the approved Level01 clip.\n'
    'All generated files are stereo PCM16, 22050 Hz.\n\n' + json.dumps(report, indent=2), encoding='utf-8')
print(json.dumps(report, indent=2))
