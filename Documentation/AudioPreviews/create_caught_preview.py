"""Standalone listening draft only. Does not import or modify Unity assets."""
from pathlib import Path
import json
import subprocess
import wave
import numpy as np

ROOT = Path(__file__).resolve().parent
SOURCE = ROOT / "Sources/HighQualityMonsterScreech_NaturesTemper_preview.mp3"
RATE = 44100
decoded = subprocess.run(
    ["ffmpeg", "-v", "error", "-i", str(SOURCE), "-f", "f32le", "-ac", "2", "-ar", str(RATE), "pipe:1"],
    check=True, capture_output=True,
).stdout
original = np.frombuffer(decoded, dtype="<f4").reshape(-1, 2).astype(np.float64)
assert len(original) > RATE * 10 and np.isfinite(original).all()

# Select a strong rising attack; preserve one continuous vocal rather than retrigger it.
hop = RATE // 50
count = len(original) // hop
energy = np.sqrt(np.mean(original[:count * hop].reshape(count, hop, 2) ** 2, axis=(1, 2)))
rise = np.maximum(energy - np.r_[energy[0], energy[:-1]], 0)
score = energy * 0.35 + rise * 1.6
score[int((len(original) / RATE - 2.7) * 50):] = -1
start = max(0, int(np.argmax(score) * hop - RATE * 0.012))
body_seconds = 2.45
size = int(RATE * body_seconds)
t = np.arange(size) / RATE
positions = np.arange(size, dtype=float) + start
frame_indices = np.arange(len(original))
main = np.column_stack([np.interp(positions, frame_indices, original[:, c]) for c in range(2)])
lower = np.column_stack([np.interp(start + np.arange(size) * 0.79, frame_indices, original[:, c]) for c in range(2)])
vocal = main * 0.88 + lower * 0.32
vocal /= max(np.max(np.abs(vocal)), 1e-8)
vocal *= np.minimum(t / 0.004, 1)[:, None]
vocal *= np.clip((body_seconds - t) / 0.55, 0, 1)[:, None]

# One synthesized low impact reinforces the vocal attack; no repeated hits or clipping.
rng = np.random.default_rng(65012)
phase = 2 * np.pi * (43 * t + 78 * 0.03 * (1 - np.exp(-t / 0.03)))
impact = np.sin(phase) * np.exp(-t * 8) * 0.55
noise = rng.normal(0, 1, size)
metal = (noise * 0.16 + np.sin(t * 2 * np.pi * 987) * 0.10) * np.exp(-t * 17)
attack = (impact + metal) * np.minimum(t / 0.0015, 1)
mix = vocal * 0.95 + attack[:, None]
tail_size = int(RATE * 0.35)
wet = np.pad(mix, ((0, tail_size), (0, 0)))
for delay, gain in [(0.047, 0.10), (0.113, 0.07), (0.229, 0.035)]:
    shift = int(delay * RATE)
    wet[shift:shift + size] += mix[:, ::-1] * gain
wet[-int(RATE * 0.12):] *= np.linspace(1, 0, int(RATE * 0.12))[:, None]
wet = np.tanh(wet * 1.25)
wet *= (10 ** (-1.5 / 20)) / max(np.max(np.abs(wet)), 1e-8)
output = np.pad(wet, ((int(RATE * 0.35), 0), (0, 0)))
assert np.isfinite(output).all() and np.max(np.abs(output)) < 0.9
path = ROOT / "EchoLab_Caught_OneStrongScare_Preview.wav"
with wave.open(str(path), "wb") as handle:
    handle.setnchannels(2)
    handle.setsampwidth(2)
    handle.setframerate(RATE)
    handle.writeframes((output * 32767).astype("<i2").tobytes())

metadata = {
    "status": "Listening draft only; not added to Unity or a Windows build",
    "title": "High Quality Monster Screech",
    "author": "NaturesTemper",
    "original_source": "https://freesound.org/people/NaturesTemper/sounds/518297/",
    "public_preview": "https://cdn.freesound.org/previews/518/518297_3862281-hq.mp3",
    "license": "CC0 1.0, as displayed on the original author's Freesound page",
    "license_url": "https://creativecommons.org/publicdomain/zero/1.0/",
    "selection_start_seconds": round(start / RATE, 3),
    "editing": "One continuous vocal excerpt, lower-pitched layer, one original synthesized impact, short echoes, fade and peak normalization",
    "duration_seconds": round(len(output) / RATE, 3),
    "peak_dbfs": round(20 * np.log10(np.max(np.abs(output))), 2),
    "rms_dbfs": round(20 * np.log10(np.sqrt(np.mean(output ** 2))), 2),
}
(ROOT / "CaughtPreview_SOURCE.json").write_text(json.dumps(metadata, ensure_ascii=False, indent=2), encoding="utf-8")
print(json.dumps(metadata, ensure_ascii=False, indent=2))
