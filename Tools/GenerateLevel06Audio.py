"""Level 06 soundscape (optics lab); writes only the Level06 audio folder, preserving Levels 01-05."""
from pathlib import Path
import json
import wave
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Assets/_EchoLab/Audio/Level06'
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

# Room tone: cold optical-bench air, capacitor whine and slow glass ticks.
t = np.arange(RATE * 32) / RATE
air = noise(len(t), 6061, 80, 2400) * (.09 + .04 * np.sin(2 * np.pi * .09375 * t) ** 2)
whine = .05 * np.sin(2 * np.pi * 4100 * t + 2 * np.sin(2 * np.pi * .05 * t)) * (.4 + .6 * np.sin(2 * np.pi * .0625 * t) ** 2)
hum = .22 * np.sin(2 * np.pi * 60 * t) + .09 * np.sin(2 * np.pi * 180.3 * t)
ticks = np.zeros_like(t)
for start in np.arange(1.5, 31, 3.9):
    index = int(start * RATE); length = int(.04 * RATE); local = np.arange(length) / RATE
    ticks[index:index + length] += np.sin(2 * np.pi * 2600 * local) * np.exp(-local * 180) * .1
write('L06_RoomTone', np.column_stack((air + whine + hum + ticks, air * .92 + whine + hum + np.roll(ticks, 1100))), .62, True)

# Tension: shimmering high partials over a low drone, like light bending in glass.
tension = sum(gain * np.sin(2 * np.pi * hz * t + .3 * np.sin(2 * np.pi * .11 * t)) for hz, gain in
              [(87.3, .2), (88.4, .17), (174.6, .1), (523.2, .05), (1046.6, .035), (1568.4, .02)])
tension += noise(len(t), 922, 600, 9000) * .028 * (.3 + .7 * np.sin(2 * np.pi * .1875 * t) ** 2)
write('L06_Tension', tension * (.7 + .3 * np.sin(2 * np.pi * .0625 * t) ** 2), .58, True)

t = np.arange(RATE * 16) / RATE
phase = t % .5
beat = np.exp(-phase * 31) + .65 * np.exp(-np.maximum(phase - .14, 0) * 38) * (phase >= .14)
pursuit = np.sin(2 * np.pi * 53 * t) * beat * .6 + np.sin(2 * np.pi * 106 * t + .7 * np.sin(2 * np.pi * 5 * t)) * .1
pursuit += noise(len(t), 714, 260, 6800) * beat * .09
write('L06_Pursuit', pursuit, .78, True)

# Beam hum: a steady, slightly beating mains drone with a bright laser sheen (seamless 4 s loop).
t = np.arange(RATE * 4) / RATE
beam = .5 * np.sin(2 * np.pi * 120 * t) + .3 * np.sin(2 * np.pi * 120.5 * t) + .16 * np.sin(2 * np.pi * 360 * t) + .05 * np.sin(2 * np.pi * 2400 * t)
beam += noise(len(t), 33, 800, 5200) * .04
write('L06_BeamHum', beam, .5, True)

# Sensor alarm: a hard two-tone siren (seamless 2 s loop).
t = np.arange(RATE * 2) / RATE
tone = np.where((t % 1.0) < .5, 880, 660)
siren = np.sin(2 * np.pi * np.cumsum(tone) / RATE) * .6 + np.sin(2 * np.pi * np.cumsum(tone * 2) / RATE) * .15
siren += noise(len(t), 91, 500, 7000) * .05
write('L06_SensorAlarm', siren, .62, True)

(OUT / 'SOUND_CREDITS.txt').write_text(
    'ECHO LAB Level 06 / Optics lab\n'
    'All Level 06 clips are original synthesized sound design (Tools/GenerateLevel06Audio.py).\n'
    'Creature growl and detection sting reuse Level02 clips (NaturesTemper, CC0). The glass slam reuses Level04. Capture screech is the approved Level01 clip.\n'
    'All generated files are stereo PCM16, 22050 Hz.\n\n' + json.dumps(report, indent=2), encoding='utf-8')
print(json.dumps(report, indent=2))
