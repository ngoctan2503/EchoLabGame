"""Level 02 soundscape; writes only the Level02 audio folder, preserving Level01."""
from pathlib import Path
import json
import subprocess
import wave
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Assets/_EchoLab/Audio/Level02'
OUT.mkdir(parents=True, exist_ok=True)
RATE = 22050
report = []

def noise(n, seed, lo=40, hi=6000):
    values = np.random.default_rng(seed).normal(size=n)
    frequencies = np.fft.rfftfreq(n, 1/RATE)
    shape = np.clip((frequencies-lo)/max(lo, 1), 0, 1) * np.clip((hi-frequencies)/(hi*.3), 0, 1)
    filtered = np.fft.irfft(np.fft.rfft(values)*shape/np.sqrt(np.maximum(frequencies, lo)), n=n)
    return filtered/max(np.std(filtered), 1e-8)

def write(name, signal, peak, loop=False):
    if signal.ndim == 1:
        signal = np.column_stack((signal, np.roll(signal, int(.009*RATE))))
    signal -= signal.mean(axis=0)
    edge = int((.025 if loop else .008)*RATE)
    signal[:edge] *= np.linspace(0, 1, edge)[:, None]
    signal[-edge:] *= np.linspace(1, 0, edge)[:, None]
    signal *= peak/max(np.abs(signal).max(), 1e-8)
    assert np.isfinite(signal).all() and np.abs(signal).max() < .95
    with wave.open(str(OUT/(name+'.wav')), 'wb') as handle:
        handle.setnchannels(2); handle.setsampwidth(2); handle.setframerate(RATE)
        handle.writeframes((signal*32767).astype('<i2').tobytes())
    report.append({'clip':name, 'seconds':round(len(signal)/RATE,3), 'peak':peak, 'loop':loop})

t = np.arange(RATE*32)/RATE
hum = .28*np.sin(2*np.pi*50*t)+.14*np.sin(2*np.pi*100*t+.22*np.sin(2*np.pi*.125*t))
hum += .10*np.sin(2*np.pi*49.9375*t)+.06*np.sin(2*np.pi*151.375*t)
wire = noise(len(t), 2026, 120, 4200)*(.04+.04*np.sin(2*np.pi*.25*t)**10)
write('L02_RoomTone', np.column_stack((hum+wire, hum*.93+np.roll(wire,607))), .67, True)
swarm = sum(gain*np.sin(2*np.pi*hz*t+.2*np.sin(2*np.pi*.125*t)) for hz,gain in [(83,.22),(87.125,.16),(174.25,.12),(249,.06),(508.5,.025)])
swarm += noise(len(t), 775, 250, 6700)*.045
write('L02_Tension', swarm*(.75+.25*np.sin(2*np.pi*.0625*t)**2), .66, True)
t = np.arange(RATE*16)/RATE
phase = t % .5
heartbeat = np.exp(-phase*30)+.65*np.exp(-np.maximum(phase-.14,0)*38)*(phase>=.14)
pursuit = np.sin(2*np.pi*53*t)*heartbeat*.6
pursuit += np.sin(2*np.pi*103*t+.6*np.sin(2*np.pi*6*t))*.11+noise(len(t),386,220,7000)*heartbeat*.09
write('L02_Pursuit', pursuit, .80, True)
t = np.arange(int(RATE*2.5))/RATE
impact = (np.sin(2*np.pi*(48*t+3*(1-np.exp(-t*20))))*.65+noise(len(t),523,60,8500)*.25)*np.exp(-t*5)
impact += .06*np.sin(2*np.pi*701*t)*np.exp(-t*2)
write('L02_BreakerImpact', impact, .84)

def decode(path):
    result = subprocess.run(['ffmpeg','-v','error','-i',str(path),'-ar',str(RATE),'-ac','2','-f','f32le','pipe:1'], capture_output=True, check=True)
    return np.frombuffer(result.stdout,dtype='<f4').reshape(-1,2).astype(float)

source = ROOT/'Documentation/AudioPreviews/Sources/HighQualityMonsterScreech_NaturesTemper_preview.mp3'
original = decode(source)
positions = RATE*6.2+np.arange(int(RATE*3.8))*.82
growl = np.column_stack([np.interp(positions,np.arange(len(original)),original[:,c]) for c in range(2)])
growl *= np.minimum(np.arange(len(growl))/int(RATE*.12),1)[:,None]
growl[-int(RATE*.4):] *= np.linspace(1,0,int(RATE*.4))[:,None]
write('L02_CreatureGrowl', growl, .75)
preview = decode(ROOT/'Documentation/AudioPreviews/EchoLab_Caught_OneStrongScare_Preview.wav')
sting = preview[int(RATE*.18):int(RATE*1.38)].copy()
sting[-int(RATE*.15):] *= np.linspace(1,0,int(RATE*.15))[:,None]
write('L02_DetectionSting', sting, .86)

(OUT/'SOUND_CREDITS.txt').write_text(
    'ECHO LAB Level 02 / Distribution station\n'
    'Room, tension, pursuit and breaker impact: original synthesized sound design, no commercial music.\n'
    'Creature and detection vocals derive from High Quality Monster Screech by NaturesTemper (CC0 1.0).\n'
    'Original: https://freesound.org/people/NaturesTemper/sounds/518297/\n'
    'Public preview: https://cdn.freesound.org/previews/518/518297_3862281-hq.mp3\n'
    'License: https://creativecommons.org/publicdomain/zero/1.0/\n'
    'Creature edit: 6.2s source offset, pitch ratio .82, attack and tail fades.\n'
    'Detection edit: .18s to 1.38s of the approved capture draft, short fade.\n'
    'The full approved capture cue is shared from Level01/L01_CaptureMonsterScreech.wav, without modification.\n'
    'Breathing, alarm and rewind cues reuse Level01. All generated files are stereo PCM16, 22050 Hz.\n\n'
    +json.dumps(report,indent=2),encoding='utf-8')
print(json.dumps(report,indent=2))
