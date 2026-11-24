"""Level 09 soundscape (power-feed block); writes only the Level09 audio folder, preserving Levels 01-08."""
from pathlib import Path
import json
import wave
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Assets/_EchoLab/Audio/Level09'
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
    edge = int((.04 if loop else .008) * RATE)
    signal[:edge] *= np.linspace(0, 1, edge)[:, None]
    signal[-edge:] *= np.linspace(1, 0, edge)[:, None]
    signal *= peak / max(np.abs(signal).max(), 1e-8)
    assert np.isfinite(signal).all() and np.abs(signal).max() < .95
    with wave.open(str(OUT / (name + '.wav')), 'wb') as handle:
        handle.setnchannels(2); handle.setsampwidth(2); handle.setframerate(RATE)
        handle.writeframes((signal * 32767).astype('<i2').tobytes())
    report.append({'clip': name, 'seconds': round(len(signal) / RATE, 3), 'peak': peak, 'loop': loop})

# Room tone: a heavy transformer hum with breaker relays clicking off in the distance.
t = np.arange(RATE * 32) / RATE
hum = .22 * np.sin(2 * np.pi * 50 * t) + .1 * np.sin(2 * np.pi * 100.3 * t) + .05 * np.sin(2 * np.pi * 150.9 * t)
air = noise(len(t), 9091, 90, 2400) * (.08 + .03 * np.sin(2 * np.pi * .0625 * t) ** 2)
glitch = np.zeros_like(t)
rng = np.random.default_rng(99)
for start in np.sort(rng.uniform(1, 30, 7)):
    index = int(start * RATE); length = int(rng.uniform(.06, .22) * RATE)
    burst = noise(length, int(start * 100), 300, 5000)
    held = np.repeat(burst[::70], 70)[:length]
    glitch[index:index + length] += held * np.exp(-np.arange(length) / RATE * 9) * .1
write('L09_RoomTone', np.column_stack((hum + air + glitch, hum * .94 + air + np.roll(glitch, 1700))), .62, True)

# Tension: detuned, slightly wrong-sounding choir (a copy that is not quite the original).
tension = sum(gain * np.sin(2 * np.pi * hz * t + .3 * np.sin(2 * np.pi * .07 * t)) for hz, gain in
              [(82.4, .22), (83.7, .2), (123.5, .1), (126.2, .09), (164.8, .06), (329.3, .03)])
tension += noise(len(t), 2424, 400, 8000) * .03 * (.3 + .7 * np.sin(2 * np.pi * .15 * t) ** 2)
write('L09_Tension', tension * (.7 + .3 * np.sin(2 * np.pi * .0625 * t) ** 2), .58, True)

t = np.arange(RATE * 16) / RATE
phase = t % .48
beat = np.exp(-phase * 31) + .65 * np.exp(-np.maximum(phase - .14, 0) * 40) * (phase >= .14)
pursuit = np.sin(2 * np.pi * 53 * t) * beat * .62 + np.sin(2 * np.pi * 106 * t + .7 * np.sin(2 * np.pi * 5 * t)) * .1
pursuit += noise(len(t), 818, 260, 6800) * beat * .09
write('L09_Pursuit', pursuit, .78, True)

(OUT / 'SOUND_CREDITS.txt').write_text(
    'ECHO LAB Level 09 / Power-feed block\n'
    'All Level 09 clips are original synthesized sound design (Tools/GenerateLevel09Audio.py).\n'
    'Creature growl and detection sting reuse Level02 clips (NaturesTemper, CC0). Capture screech is the approved Level01 clip.\n'
    'All generated files are stereo PCM16, 22050 Hz.\n\n' + json.dumps(report, indent=2), encoding='utf-8')
print(json.dumps(report, indent=2))
