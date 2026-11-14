"""Stage 2 new-direction sketch: 30s at 96 BPM. No theme/chord templates from prior cues.
Drop-D-like low guitar riff, unison bass, half-time drums. No strings, organ or chord pad.
"""
from pathlib import Path
base=Path(__file__).with_name('build_scene_bgms_final.py').read_text(encoding='utf-8-sig')
exec(compile(base[:base.index('def make(')],str(__file__)+':engine','exec'))
OUT=WORK/'stage2_new_direction';OUT.mkdir(exist_ok=True)
BPM=96;BEAT=60/BPM;N=round(48*BEAT*SR)
# Explicit note-and-rest score, rather than transposing the same melody over four chords.
A=[(0,38,.32),(.5,38,.26),(1.75,38,.42),(2.5,45,.35),(3.25,41,.48)]
B=[(0,38,.60),(1,38,.25),(1.5,39,.30),(2.5,38,.52),(3.5,38,.26)]
C=[(0,39,.48),(.75,39,.26),(1.75,38,.34),(2.5,44,.28),(3.25,38,.52)]
D=[(0,38,.48),(1.5,38,.28),(2,41,.50),(3,37,.65)]
E=[(0,38,1.1),(2.5,38,.80)]
score=[A,B,A,D,C,B,C,D,E,E,A,D]
guitar=[];fifths=[];bass=[];drums=[]
for bar,pattern in enumerate(score):
 t=bar*4
 for j,(on,key,length) in enumerate(pattern):
  vel=81 if j==0 else (70 if key==38 else 65)
  guitar.append((t+on,key,length,vel))
  # Open fifth only on weighted attacks, never a triadic arpeggio or a sung lead.
  if j==0 or (bar in (3,7,11) and j==len(pattern)-1):
   fifths.append((t+on+.012,key+7,length*.95,52))
  bass.append((t+on,key-12,length*.94,65 if j==0 else 55))
 # Half-time backbone: one grounded backbeat, no gallop or busy tom rolls.
 for on,key,vel in [(0,36,79),(1.75,36,51),(2,38,58),(3.25,36,49)]:
  if bar in (8,9) and on in (1.75,3.25):continue
  drums.append((t+on,key,.17,vel))
 if bar in (3,7,11):drums.append((t+3.5,41,.19,46))
tracks={}
for name,events,program,gain,lo,hi in [
 ('riff',guitar,29,.22,75,4500),('fifth',fifths,29,.075,130,3500),
 ('bass',bass,33,.17,38,1000),('drums',drums,0,.15,45,4200)]:
 a=render_track(events,program,BPM,N,name=='drums').astype(np.float64)
 a=sosfilt(butter(2,[lo,hi],btype='bandpass',fs=SR,output='sos'),np.concatenate([a,a]),axis=0)[N:]
 tracks[name]=a*gain
music=tracks['riff']+tracks['fifth']+tracks['bass'];drums=tracks['drums']
mr=np.sqrt(np.mean(music**2));dr=np.sqrt(np.mean(drums**2))
drums*=min(10**(-9/20)*mr/max(dr,1e-12),.65*abs(music).max()/max(abs(drums).max(),1e-12))
a=music+drums
# Dry close sound: no orchestral room, no delay or long reverb.
a-=a.mean(axis=0);a*=min(.055/max(np.sqrt(np.mean(a*a)),1e-12),.65/max(abs(a).max(),1e-12))
a[:round(.008*SR)]*=np.linspace(0,1,round(.008*SR))[:,None]
a[-round(.2*SR):]*=np.linspace(1,0,round(.2*SR))[:,None]
path=OUT/'KO_Stage2_Field_NewDirection_30s.wav';sf.write(path,a,SR,subtype='PCM_24')
decoded,rate=sf.read(path,always_2d=True)
report=dict(bpm=BPM,seconds=len(decoded)/rate,rate=rate,channels=2,peak=float(abs(decoded).max()),rms=float(np.sqrt(np.mean(decoded**2))),finite=bool(np.isfinite(decoded).all()),clipped=int((abs(decoded)>=1).sum()),form='riff A / riff B / stripped break / return',loop=False)
assert report['finite'] and report['clipped']==0
(OUT/'validation.json').write_text(json.dumps(report,indent=2));print(path);print(json.dumps(report))
