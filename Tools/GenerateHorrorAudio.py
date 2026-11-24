"""Original ECHO LAB sound design. Regenerate locally; no external samples or music."""
from pathlib import Path
import json
import wave
import numpy as np

RATE = 22050
ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Assets/_EchoLab/Audio/Level01'
OUT.mkdir(parents=True, exist_ok=True)
REPORT = []

def timeline(seconds):
    return np.arange(round(seconds * RATE), dtype=np.float64) / RATE

def sine(t, hz, phase=0):
    return np.sin(2 * np.pi * hz * t + phase)

def colored_noise(n, seed, low=20, high=6000):
    rng = np.random.default_rng(seed)
    spectrum = np.fft.rfft(rng.normal(size=n))
    freq = np.fft.rfftfreq(n, 1 / RATE)
    shape = 1 / np.sqrt(np.maximum(freq, low))
    shape *= np.clip((freq - low) / max(low, 1), 0, 1)
    shape *= np.clip((high - freq) / max(high * .3, 1), 0, 1)
    sound = np.fft.irfft(spectrum * shape, n=n)
    return sound / max(np.std(sound), 1e-8)

def roomy(signal, delays=(.071, .149, .233), feedback=(.23, -.13, .08)):
    result = signal.copy()
    for delay, gain in zip(delays, feedback):
        offset = int(delay * RATE)
        result[offset:] += signal[:-offset] * gain
    return result

def write(name, left, right=None, peak=.78, loop=False):
    right = left.copy() if right is None else right
    samples = np.column_stack((left, right))
    samples -= samples.mean(axis=0)
    if not loop:
        edge = min(int(.014 * RATE), len(samples) // 8)
        samples[:edge] *= np.linspace(0, 1, edge)[:, None]
        samples[-edge:] *= np.linspace(1, 0, edge)[:, None]
    else:
        # FFT noise is periodic; a small boundary taper also removes discontinuities in composite layers.
        edge = int(.035 * RATE)
        samples[:edge] *= np.linspace(0, 1, edge)[:, None]
        samples[-edge:] *= np.linspace(1, 0, edge)[:, None]
    samples *= peak / max(float(np.abs(samples).max()), 1e-8)
    assert np.isfinite(samples).all()
    pcm = np.round(np.clip(samples, -.98, .98) * 32767).astype('<i2')
    with wave.open(str(OUT / (name + '.wav')), 'wb') as stream:
        stream.setnchannels(2); stream.setsampwidth(2); stream.setframerate(RATE)
        stream.writeframes(pcm.tobytes())
    REPORT.append({'clip': name, 'seconds': round(len(samples) / RATE, 3),
                   'peak': round(float(np.abs(samples).max()), 4),
                   'rms': round(float(np.sqrt(np.mean(samples ** 2))), 4), 'loop': loop})

t = timeline(32)
wind_l = colored_noise(len(t), 919, 70, 3500)
wind_r = colored_noise(len(t), 920, 70, 3500)
drone = .4*sine(t, 38) + .23*sine(t, 57, .3) + .13*sine(t, 76.03125)
choir = .11*sine(t, 112.0, .7*sine(t, .0625)) + .09*sine(t, 118.25, .5*sine(t, .09375))
slow = .7 + .18*sine(t, .0625) + .12*sine(t, .15625)
write('L01_RoomTone', drone + choir + .12*wind_l*slow,
      .95*drone + .8*choir + .12*wind_r*(1.3-slow), peak=.68, loop=True)

harmonics = sum(sine(t, f, .08*sine(t, .125)) * gain for f, gain in
                [(141.125, .16), (149.375, .13), (211.6875, .09), (299.125, .06), (423.5, .03)])
bowed = colored_noise(len(t), 457, 180, 4500) * (.035 + .035*sine(t, .25)**2)
write('L01_Tension', harmonics*(.62+.38*sine(t, .0625)**2) + bowed,
      np.roll(harmonics, 277) + np.roll(bowed, 631), peak=.64, loop=True)

t = timeline(16)
phase = np.mod(t, .625)
beat = np.exp(-phase*29) + .65*np.exp(-np.maximum(phase-.17, 0)*36)*(phase>=.17)
heartbeat = sine(t, 51 - 8*np.exp(-phase*20)) * beat
scrape = colored_noise(len(t), 114, 350, 5500)
drive = .16*sine(t, 92, .18*sine(t, 3.2)) + .13*sine(t, 98.5) + .12*scrape*beat
write('L01_Pursuit', heartbeat*.7+drive, np.roll(heartbeat, 90)*.68+np.roll(drive, 720), peak=.79, loop=True)

t = timeline(3.2)
noise = colored_noise(len(t), 361, 80, 8500)
impact = np.exp(-t*5)*(.6*noise+.8*sine(t, 67)+.3*sine(t, 179))
tail = .17*np.exp(-t*1.9)*sine(t, 313+.8*sine(t, 2))
write('L01_DistantImpact', roomy(impact+tail), roomy(impact+tail, (.1,.193,.29), (.3,.16,.09)), peak=.8)

t = timeline(4.5)
air = colored_noise(len(t), 525, 200, 4800)
inhale = np.exp(-((t-.95)/.55)**2)
exhale = np.exp(-((t-2.55)/.78)**2)
breath = air*(.24*inhale+.32*exhale) + .12*sine(t, 82, 1.3*sine(t, 12))*exhale
write('L01_Breathing', roomy(breath), np.roll(roomy(breath), 150), peak=.62)

t = timeline(2.9)
air = colored_noise(len(t), 712, 90, 7000)
throat = sum(sine(t, f, 1.2*sine(t, 17)) * a for f,a in [(67,.28),(134,.2),(203,.15),(317,.07)])
growl = (throat + air*.16) * np.sin(np.pi*t/t[-1])**.7
write('L01_Creature', roomy(growl), roomy(growl, (.09,.17,.26), (.25,-.2,.1)), peak=.82)

for name, duration, seed, deep in [('L01_DetectionSting',1.05,321,False), ('L01_CaptureSting',1.6,822,True)]:
    t = timeline(duration)
    air = colored_noise(len(t), seed, 80, 9500)
    env = np.exp(-t*(3.2 if not deep else 2.3))
    bass = .42*sine(t, 48, 9*np.exp(-t*20))
    shriek = .18*sine(t, 637, 8*sine(t, 41)) + .13*sine(t, 713, 4*sine(t, 53))
    hit = (.24*air + bass + shriek)*env
    if deep: hit += .22*air*np.exp(-((t-.22)/.12)**2)
    write(name, roomy(hit), roomy(hit, (.046,.121,.204), (.24,-.16,.09)), peak=.87)

t = timeline(1.3)
air = colored_noise(len(t), 190, 100, 8500)
rise = np.sin(np.pi*t/t[-1])**.7
phase = 2*np.pi*(900*t-280*t*t)
write('L01_Rewind', roomy((.19*air+.26*np.sin(phase))*rise),
      roomy((.19*np.roll(air,400)+.26*np.sin(phase+.5))*rise), peak=.75)

t = timeline(1.1)
env = np.minimum(t*35,1) * np.minimum((t[-1]-t)*12,1)
alarm = (.42*sine(t, 420, 4*sine(t, 2.3)) + .18*sine(t, 840))*env
write('L01_Alarm', alarm, np.roll(alarm, 70), peak=.7)

(OUT / 'SOUND_DESIGN.txt').write_text(
    'ECHO LAB Level 01 original sound design\n'
    'The original 10-clip pack below was synthesized for this project.\n'
    'The active capture cue now uses the approved L01_CaptureMonsterScreech.wav instead of L01_CaptureSting.wav.\n'
    'See CAPTURE_AUDIO_CREDITS.txt for its NaturesTemper source, CC0 license and listening-draft edits.\n'
    'Stereo PCM 16 bit, 22050 Hz. Continuous layers and short cues are mixed separately.\n'
    'Regenerate with Tools/GenerateHorrorAudio.py using Python and NumPy.\n\n'
    + json.dumps(REPORT, indent=2), encoding='utf-8')
print(json.dumps(REPORT, indent=2))
