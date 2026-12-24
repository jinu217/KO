"""Original KO tutorial cue. GeneralUser GS sampled instruments; no title changes."""
import sys,math,json
from pathlib import Path
ROOT=Path('C:/Users/User/.codex/visualizations/2026/10/19/01a151a7-b3fb-7f30-b065-52195249c086')
sys.path.insert(0,str(ROOT/'audio_dependencies'))
import numpy as np
import soundfile as sf
from scipy.signal import butter,sosfilt
from tinysoundfont import Synth
OUT=ROOT/'KO_Audio_Rebuild/tutorial_cohesive';OUT.mkdir(exist_ok=True)
SR=48000;BPM=72;BEAT=60/BPM;N=round(24*4*BEAT*SR)
synth=Synth(samplerate=SR,gain=-8);font=synth.sfload(str(ROOT/'KO_Audio_Rebuild/GeneralUser-GS.sf2'))
cache={};mix=np.zeros((N,2),dtype=np.float64)
def note(prog,key,beats,vel):
 ident=(prog,key,beats,vel)
 if ident not in cache:
  synth.sounds_off();synth.program_select(0,font,0,prog)
  synth.noteon(0,key,vel)
  a=np.frombuffer(synth.generate(round(beats*BEAT*SR)),np.float32).copy().reshape(-1,2)
  synth.noteoff(0,key)
  b=np.frombuffer(synth.generate(round(2*SR)),np.float32).copy().reshape(-1,2)
  v=np.concatenate([a,b]).astype(np.float64)
  fade=min(len(v),round(.16*SR));v[-fade:]*=np.linspace(1,0,fade)[:,None]
  cache[ident]=v
 return cache[ident]
def add(prog,key,when,length,gain,vel=55,pan=.5):
 a=note(prog,key,length,vel).copy();a[:,0]*=math.sqrt(2*(1-pan));a[:,1]*=math.sqrt(2*pan)
 indices=(round(when*BEAT*SR)+np.arange(len(a)))%N
 mix[indices]+=a*gain
# Three voices share the same two-bar rhythm and plain minor harmony.
# One motif recurs with small chord-tone changes; no independent counterline.
roots=[38,34,31,33]
chords=[(50,53,57),(46,50,53),(43,46,50),(45,48,52)]
melodies=[(62,65,64,62,57),(62,65,62,58,53),
          (62,65,62,58,55),(60,64,62,60,57)]
onsets=[0,1,2,4,6]
lengths=[.85,.85,1.7,1.7,1.7]
for phrase in range(12):
 ci=phrase%4;start=phrase*8;section=phrase//4
 strength=.9 if section!=1 else 1
 # Piano carries both the melody and its quiet accompaniment on identical attacks.
 for i,(beat,key,length) in enumerate(zip(onsets,melodies[ci],lengths)):
  add(0,key,start+beat,length,.18*strength,52 if i in (0,3) else 47,.5)
  if i in (0,3,4):
   # One soft lower interval, rather than an unrelated arpeggio.
   add(0,chords[ci][0],start+beat,length,.055*strength,42,.48)
   add(0,chords[ci][2],start+beat,length,.035*strength,39,.52)
 # Cello moves only with the phrase's two main accents.
 for beat in (0,4):
  add(43,roots[ci],start+beat,3.5,.10*strength,46,.5)
 # Restrained sustained triads provide one harmonic bed, without added organ or viola.
 for j,key in enumerate(chords[ci]):
  add(49,key,start,7.4,.022*strength,40,.35+j*.15)
# A short diffuse room with circular tails, avoiding long muddy echoes.
room=mix.copy()
for sec,g in [(.071,.10),(.139,.075),(.223,.055),(.371,.04),(.527,.025)]:
 room+=np.roll(mix[:,::-1],round(sec*SR),axis=0)*g
room=sosfilt(butter(2,[38,10500],btype='bandpass',fs=SR,output='sos'),room,axis=0)
room-=room.mean(axis=0)
# Match a deliberately restrained level, with no clipping or distortion processing.
rms=float(np.sqrt(np.mean(room*room)));room*=min(.040/max(rms,1e-9),.62/max(abs(room).max(),1e-9))
# Smooth the exact loop seam without adding silence to the loop.
n=round(.008*SR);anchor=(room[0]+room[-1])*.5
for i in range(n):
 w=(1-i/n)**2
 room[i]=room[i]*(1-w)+anchor*w;room[-1-i]=room[-1-i]*(1-w)+anchor*w
path=OUT/'KO_Tutorial_QuietResolve.wav';sf.write(path,room,SR,subtype='PCM_24')
preview=room[:round(32*SR)].copy();preview[:round(.15*SR)]*=np.linspace(0,1,round(.15*SR))[:,None];preview[-SR:]*=np.linspace(1,0,SR)[:,None]
sf.write(OUT/'KO_Tutorial_Preview.wav',preview,SR,subtype='PCM_24')
report=dict(bpm=BPM,seconds=N/SR,sample_rate=SR,channels=2,peak=float(abs(room).max()),rms=float(np.sqrt(np.mean(room*room))),loop_jump=float(abs(room[0]-room[-1]).max()),clipped=int((abs(room)>=1).sum()),finite=bool(np.isfinite(room).all()))
assert report['finite'] and report['clipped']==0 and report['loop_jump']<1e-6
(OUT/'validation.json').write_text(json.dumps(report,indent=2))
print(path);print(json.dumps(report))
