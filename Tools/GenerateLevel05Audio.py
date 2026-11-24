"""Level 05 soundscape (control center / decoders); writes only the Level05 audio folder, preserving Levels 01-04."""
from pathlib import Path
import json
import wave
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Assets/_EchoLab/Audio/Level05'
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
        signal = np.column_stack((signal, np.roll(signal, int(.01 * RATE))))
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

# Room tone: server fans, mains hum and sparse data chirps.
t = np.arange(RATE * 32) / RATE
fans = noise(len(t), 5051, 70, 3000) * (.12 + .04 * np.sin(2 * np.pi * .125 * t) ** 2)
hum = .26 * np.sin(2 * np.pi * 50 * t) + .1 * np.sin(2 * np.pi * 150.2 * t) + .06 * np.sin(2 * np.pi * 250.4 * t)
chirps = np.zeros_like(t)
rng = np.random.default_rng(31)
for start in np.sort(rng.uniform(1, 30, 9)):
    index = int(start * RATE); length = int(.12 * RATE)
    local = np.arange(length) / RATE
    hz = 1500 + 1800 * rng.random()
    chirps[index:index + length] += np.sin(2 * np.pi * hz * local * (1 + local * 3)) * np.exp(-local * 22) * .07
write('L05_RoomTone', np.column_stack((fans + hum + chirps, fans * .93 + hum + np.roll(chirps, 1500))), .62, True)

# Tension: cold digital choir with an uneven pulse, as if the screens were breathing.
tension = sum(gain * np.sin(2 * np.pi * hz * t + .25 * np.sin(2 * np.pi * .1 * t)) for hz, gain in
              [(130.8, .2), (131.9, .18), (196.0, .1), (261.9, .08), (523.7, .03), (1047.5, .014)])
tension += noise(len(t), 716, 500, 8000) * .03 * (.3 + .7 * np.sin(2 * np.pi * .1875 * t) ** 2)
write('L05_Tension', tension * (.7 + .3 * np.sin(2 * np.pi * .0625 * t) ** 2), .58, True)

t = np.arange(RATE * 16) / RATE
phase = t % .52
beat = np.exp(-phase * 30) + .6 * np.exp(-np.maximum(phase - .15, 0) * 38) * (phase >= .15)
pursuit = np.sin(2 * np.pi * 54 * t) * beat * .6 + np.sin(2 * np.pi * 108 * t + .6 * np.sin(2 * np.pi * 5.5 * t)) * .1
pursuit += noise(len(t), 713, 260, 6800) * beat * .09
write('L05_Pursuit', pursuit, .78, True)

# Surveillance replay stinger: tape-wind sweep, static burst and a low reversed swell.
t = np.arange(int(RATE * 3.2)) / RATE
sweep = np.sin(2 * np.pi * (1400 * t - 340 * t * t)) * np.exp(-t * .9) * .5
static = noise(len(t), 881, 600, 9800) * (np.exp(-t * 3.2) * .6 + .12 * np.where((t > .9) & (t < 1.3), 1, 0))
swell = np.sin(2 * np.pi * 58 * t) * (np.sin(np.pi * np.clip((t - .5) / 2.5, 0, 1)) ** 2) * .8
tick = np.zeros_like(t)
for start in (.62, .88, 1.1, 1.3, 1.5):
    index = int(start * RATE); length = int(.03 * RATE)
    tick[index:index + length] += np.sin(2 * np.pi * 2100 * np.arange(length) / RATE) * np.exp(-np.arange(length) / RATE * 200) * .4
write('L05_ReplayStinger', sweep + static + swell + tick, .85)

(OUT / 'SOUND_CREDITS.txt').write_text(
    'ECHO LAB Level 05 / Control center\n'
    'All Level 05 clips are original synthesized sound design (Tools/GenerateLevel05Audio.py).\n'
    'Creature growl and detection sting reuse Level02 clips (NaturesTemper, CC0). Capture screech is the approved Level01 clip.\n'
    'All generated files are stereo PCM16, 22050 Hz.\n\n' + json.dumps(report, indent=2), encoding='utf-8')
print(json.dumps(report, indent=2))
