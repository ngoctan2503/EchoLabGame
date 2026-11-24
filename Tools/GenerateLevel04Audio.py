"""Level 04 soundscape (isolation chamber); writes only the Level04 audio folder, preserving Levels 01-03."""
from pathlib import Path
import json
import wave
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Assets/_EchoLab/Audio/Level04'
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
        signal = np.column_stack((signal, np.roll(signal, int(.012 * RATE))))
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

# Room tone: air handlers, a sealed-room pressure tone and slow relay clicks.
t = np.arange(RATE * 32) / RATE
air = noise(len(t), 4041, 60, 2200) * (.1 + .05 * np.sin(2 * np.pi * .0625 * t) ** 2)
pressure = .24 * np.sin(2 * np.pi * 43 * t) + .12 * np.sin(2 * np.pi * 86.3 * t + .4 * np.sin(2 * np.pi * .09 * t))
clicks = np.zeros_like(t)
for start in np.arange(2.5, 31, 4.75):
    index = int(start * RATE); length = int(.05 * RATE)
    local = np.arange(length) / RATE
    clicks[index:index + length] += np.sin(2 * np.pi * 1900 * local) * np.exp(-local * 160) * .12
write('L04_RoomTone', np.column_stack((air + pressure + clicks, air * .9 + pressure * .95 + np.roll(clicks, 900))), .64, True)

# Tension: narrow, metallic partials that beat against each other.
tension = sum(gain * np.sin(2 * np.pi * hz * t + .35 * np.sin(2 * np.pi * .0781 * t)) for hz, gain in
              [(96, .22), (97.5, .2), (192.6, .12), (288.3, .07), (577, .035), (1154, .016)])
tension += noise(len(t), 818, 350, 7600) * .035 * (.4 + .6 * np.sin(2 * np.pi * .125 * t) ** 2)
write('L04_Tension', tension * (.72 + .28 * np.sin(2 * np.pi * .0625 * t) ** 2), .6, True)

# Pursuit bed (only used when a creature chase is possible): relentless low pulse.
t = np.arange(RATE * 16) / RATE
phase = t % .5
beat = np.exp(-phase * 30) + .65 * np.exp(-np.maximum(phase - .15, 0) * 38) * (phase >= .15)
pursuit = np.sin(2 * np.pi * 52 * t) * beat * .62 + np.sin(2 * np.pi * 104 * t + .7 * np.sin(2 * np.pi * 6 * t)) * .1
pursuit += noise(len(t), 612, 260, 6800) * beat * .09
write('L04_Pursuit', pursuit, .78, True)

# Decontamination steam: pressurised hiss with a faint pulsing valve, seamless loop.
t = np.arange(RATE * 6) / RATE
hiss = noise(len(t), 2024, 900, 9500) * (.55 + .2 * np.sin(2 * np.pi * (1 / 3) * t))
valve = .12 * np.sin(2 * np.pi * 118 * t) * (.5 + .5 * np.sin(2 * np.pi * 2 * t) ** 2)
steam = hiss + valve + noise(len(t), 2025, 150, 1200) * .22
write('L04_SteamHiss', steam, .55, True)

# Glass slam: a heavy body hitting glass, a crack and a ringing tail.
t = np.arange(int(RATE * 2.4)) / RATE
body = np.sin(2 * np.pi * (58 - 18 * np.minimum(t * 6, 1)) * t) * np.exp(-t * 7) * .9
crack = noise(len(t), 77, 1800, 9800) * np.exp(-t * 28) * .55
ring = sum(np.sin(2 * np.pi * hz * t) * g for hz, g in [(1240, .09), (1873, .06), (2630, .04)]) * np.exp(-t * 4.2)
thud2 = np.where(t > .26, np.sin(2 * np.pi * 52 * (t - .26)) * np.exp(-(t - .26) * 9) * .55, 0)
write('L04_GlassSlam', body + crack + ring + thud2, .88)

(OUT / 'SOUND_CREDITS.txt').write_text(
    'ECHO LAB Level 04 / Isolation chamber\n'
    'All Level 04 clips are original synthesized sound design (Tools/GenerateLevel04Audio.py).\n'
    'Creature growl and detection sting reuse Level02 clips (NaturesTemper, CC0). Capture screech is the approved Level01 clip.\n'
    'All generated files are stereo PCM16, 22050 Hz.\n\n' + json.dumps(report, indent=2), encoding='utf-8')
print(json.dumps(report, indent=2))
