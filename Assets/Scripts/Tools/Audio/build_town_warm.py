"""Clean, lighter KO scene cues. Continuous sampled performances, deterministic phrasing.
Render with bundled Python and existing GeneralUser GS / audio_dependencies in WORK.
"""
import sys, math, json
from pathlib import Path
ROOT=Path('C:/Users/User/.codex/visualizations/2026/10/19/01a151a7-b3fb-7f30-b065-52195249c086')
sys.path.insert(0,str(ROOT/'audio_dependencies'))
import numpy as np
import soundfile as sf
from scipy.signal import butter,sosfilt
from tinysoundfont import Synth
WORK=ROOT/'KO_Audio_Rebuild';OUT=WORK/'town_warm';OUT.mkdir(exist_ok=True)
SR=48000

def render_track(events,program,bpm,n,drums=False):
 # Run three passes continuously; keep the middle cycle with established sample tails.
 # Unlike isolated-note rendering, simultaneous notes and overlapping bow releases survive.
 synth=Synth(samplerate=SR,gain=-8);font=synth.sfload(str(WORK/'GeneralUser-GS.sf2'))
 ch=9 if drums else 0;synth.program_select(ch,font,128 if drums else 0,program,is_drums=drums)
 beat=60/bpm;scheduled=[]
 for cycle in range(3):
  for t,key,length,vel in events:
   at=round(t*beat*SR)+cycle*n;off=at+round(length*beat*SR)
   scheduled.extend([(at,1,key,vel),(off,0,key,0)])
 scheduled.sort();audio=np.zeros((3*n,2),np.float32);cursor=0
 for at,on,key,vel in scheduled:
  at=min(3*n,max(0,at))
  if at>cursor:
   audio[cursor:at]=np.frombuffer(synth.generate(at-cursor),np.float32).reshape(-1,2);cursor=at
  if on:synth.noteon(ch,key,vel)
  else:synth.noteoff(ch,key)
 if cursor<3*n:audio[cursor:]=np.frombuffer(synth.generate(3*n-cursor),np.float32).reshape(-1,2)
 return audio[n:2*n].copy()

def make(scene,bpm):
 beat=60/bpm;n=round(128*beat*SR);tracks={name:[] for name in ('lead','bass','pluck','pad','pulse')}
 def ev(track,t,key,length,vel):tracks[track].append((t,key,length,vel))
 tutorial=scene=='Tutorial'
 roots=[38,41,34,36] if tutorial else [39,36,32,34]
 chords=[(50,53,57),(48,53,57),(46,50,53),(48,52,55)] if tutorial else [(51,55,58),(48,51,55),(44,48,51),(46,50,53)]
 melodies=[(57,62,65,64,62,57),(60,65,69,67,65,60),(58,62,65,62,58,53),(60,64,67,65,64,60)] if tutorial else [(67,65,63,58),(67,63,60,58),(63,60,56,60),(65,62,58,62)]
 for phrase in range(16):
  ci=phrase%4;section=phrase//4;t=phrase*8
  strength=(.92,1,.78,.9)[section]
  # One recurring rhythmic identity for each scene; all other voices support it.
  onsets=(0,1.5,3,4,5.5,7) if tutorial else (0,2,4,6.5)
  lengths=(1.46,1.46,.95,1.46,1.46,.95) if tutorial else (1.85,1.85,2.30,1.30)
  for i,(on,length,key) in enumerate(zip(onsets,lengths,melodies[ci])):
   # Small deterministic expression, rather than independently random timing.
   velocity=(57 if i in (0,3) else 51) if tutorial else (52 if i in (0,2) else 46)
   if section==2:velocity-=5
   ev('lead',t+on,key,length,velocity)
   if tutorial:
    ev('pluck',t+on,chords[ci][0 if i in (0,3) else 2],.47,43 if i in (0,3) else 36)
   else:
    # Subdued picked body follows the held melody; no separate wandering arpeggio.
    for j,k in enumerate((chords[ci][0],chords[ci][2])):
     ev('pluck',t+on+j*.012,k,min(length,1.7),41-j*3)
  for on in (0,4):
   ev('bass',t+on,roots[ci],2.1 if tutorial else 1.35,43 if tutorial else 36)
  # Slow chord changes and close voicings avoid bright decorative extensions.
  if tutorial:
   for j,k in enumerate(chords[ci]):ev('pad',t+j*.014,k,6.2,34 if section!=2 else 30)
 stems={}
 for name,program,gain,pan,lo,hi in [
  ('lead',24 if tutorial else 0,.23 if tutorial else .17,.50,150,10000),
  ('bass',42 if tutorial else 32,.075 if tutorial else .040,.50,90,2600),('pluck',45 if tutorial else 24,.060 if tutorial else .045,.48,200,8500),
  ('pad',49,.035,.52,250,6500),('pulse',0,.07,.50,45,1500)]:
  if not tracks[name]:continue
  a=render_track(tracks[name],program,bpm,n,name=='pulse').astype(np.float64)
  a=sosfilt(butter(2,[lo,hi],btype='bandpass',fs=SR,output='sos'),np.concatenate((a,a)),axis=0)[n:]
  a[:,0]*=math.sqrt(2*(1-pan));a[:,1]*=math.sqrt(2*pan)
  # Long tones breathe as phrases, without chopping up individual samples.
  if name in ('lead','pad'):
   phase=np.arange(n)/(8*beat*SR)*2*np.pi
   a*= (1+.045*np.sin(phase-.8))[:,None]
  stems[name]=a*gain
 mix=sum(stems.values());room=mix.copy()
 # Shared short room glues the voices together. The melodic part receives a little depth.
 for sec,gain in ((.047,.018),):
  room+=np.roll(mix[:,::-1],round(sec*SR),axis=0)*gain
 room-=room.mean(axis=0)
 room*=min(.038/np.sqrt(np.mean(room**2)),.5/max(abs(room).max(),1e-9))
 # Fixed eight-bar sections, small contrast in B, and return to the original texture.
 envelope=np.interp(np.arange(n),[0,n*.25,n*.5,n*.75,n-1],[.94,1,.88,.98,.94])
 room*=envelope[:,None]
 # A millisecond-scale splice suppresses numerical filter boundary residuals.
 edge=round(.006*SR);anchor=(room[0]+room[-1])*.5
 for i in range(edge):
  w=(1-i/edge)**2;room[i]=room[i]*(1-w)+anchor*w;room[-1-i]=room[-1-i]*(1-w)+anchor*w
 full=OUT/f'KO_{scene}_BGM.wav';sf.write(full,room,SR,subtype='PCM_24')
 preview=room[:round(32*SR)].copy();preview[:4800]*=np.linspace(0,1,4800)[:,None];preview[-SR:]*=np.linspace(1,0,SR)[:,None]
 sf.write(OUT/f'KO_{scene}_Preview.wav',preview,SR,subtype='PCM_24')
 decoded,sr=sf.read(full,always_2d=True)
 report={'bpm':bpm,'seconds':len(decoded)/sr,'channels':2,'rate':sr,'peak':float(abs(decoded).max()),'rms':float(np.sqrt(np.mean(decoded**2))),'loop_jump':float(abs(decoded[0]-decoded[-1]).max()),'finite':bool(np.isfinite(decoded).all()),'clipped_samples':int((abs(decoded)>=1).sum()),'section_rms':[float(np.sqrt(np.mean(s*s))) for s in np.array_split(decoded,4)]}
 assert report['finite'] and report['clipped_samples']==0 and report['loop_jump']<1e-6
 (OUT/f'{scene}_validation.json').write_text(json.dumps(report,indent=2));print(scene,json.dumps(report),flush=True)
make('Town',68)
