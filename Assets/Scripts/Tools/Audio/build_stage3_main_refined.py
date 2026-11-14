"""Stage 3 alternate: asymmetric machinery / interrupted foundry / organ overload.
No guitar tracks. Electronic bass and drums only. No recorded sword/metal samples.
"""
from pathlib import Path
base=Path(__file__).with_name('build_scene_bgms_final.py').read_text(encoding='utf-8-sig')
exec(compile(base[:base.index('def make(')],str(__file__)+':engine','exec'))
OUT=WORK/'refined_stage3';OUT.mkdir(exist_ok=True)

def compose(kind,bpm):
 beat=60/bpm;meter=3.5 if kind=='Field' else (5 if kind=='MidBoss' else 4)
 bars=48 if kind!='MidBoss' else 32;n=round(bars*meter*beat*SR)
 tracks={k:[] for k in ('signal','engine','organ','sub','drums')}
 def ev(k,t,key,l,v):tracks[k].append((t,key,l,v))
 root=38 if kind=='Field' else (36 if kind=='MidBoss' else 30)
 for bar in range(bars):
  t=bar*meter;block=bar//8;reduced=block==3;drum_on=kind=='Field' or bar>=4;bass_on=kind=='Field' or bar>=8
  if kind=='Field':
   # Seven eighths, 3+2+2 accents: an uneven conveyor rather than a guitar chug.
   for j,on in enumerate((0,.5,1,1.5,2,2.5,3)):
    if reduced and j%2:continue
    ev('signal',t+on,root+12+(7 if j in (2,6) else 0),.21,56 if j in (0,3,5) else 40)
   if bar%4==3:ev('signal',t+2.5,root+18,.48,44)
   kick=(0,1.5,2.5);snare=(1,3)
  elif kind=='MidBoss':
   # Five beats: a three-hit hammer, pause, then a delayed two-hit answer.
   for on,key,l in ((0,root+12,.45),(.75,root+12,.35),(1.5,root+19,.6),(3.5,root+12,.4),(4.25,root+18,.5)):
    ev('signal',t+on,key,l,62 if on==0 else 50)
   kick=(0,.75,3.5);snare=(2,4.5)
  else:
   # Broad low organ proclamations over a cyclic electronic engine.
   if bar%8<4:
    seq=(root+24,root+31) if bar%2==0 else (root+27,root+24)
   else:
    seq=(root+31,root+36) if bar%2==0 else (root+27,root+31)
   for on,key in zip((0,2),seq):
    ev('organ',t+on,key,1.8,49 if not reduced else 41)
    if block in (2,5) and on==0:ev('organ',t+on,key+7,2.65,30)
   for on in (0,1.5,3):ev('signal',t+on,root+19,.6,39 if reduced else 46)
   kick=(0,1.5,2.75);snare=(2,)
  if bass_on:
   pulse=(0,1.5,2.5) if kind=='Field' else ((0,.75,1.5,3.5,4.25) if kind=='MidBoss' else (0,.5,1.5,2,2.75,3.5))
   for j,on in enumerate(pulse):
    if reduced and j%2:continue
    ev('engine',t+on,root,.30 if kind!='MainBoss' else .45,68 if j==0 else 53)
   ev('sub',t,root,meter-.25,41)
  if drum_on:
   for on in kick:ev('drums',t+on,36,.16,81 if on==0 else 60)
   for on in snare:ev('drums',t+on,38,.15,66)
   for on in np.arange(0,meter,.5):ev('drums',t+float(on),42,.055,27)
 specs=[('signal',39 if kind=='Field' else (38 if kind=='MidBoss' else 39),.13,.46,90,2300),
 ('engine',38,.17,.50,36,1300),('organ',19,.080,.54,100,2600),('sub',33,.070,.5,35,600),('drums',24,.16,.5,45,6000)]
 stems={}
 for name,program,gain,pan,lo,hi in specs:
  if not tracks[name]:continue
  a=render_track(tracks[name],program,bpm,n,name=='drums').astype(np.float64)
  a=sosfilt(butter(2,[lo,hi],btype='bandpass',fs=SR,output='sos'),np.concatenate([a,a]),axis=0)[n:]
  if kind!='Field' and name=='drums':a[:round(4*meter*beat*SR)]=0
  if kind!='Field' and name in ('engine','sub'):a[:round(8*meter*beat*SR)]=0
  a[:,0]*=math.sqrt(2*(1-pan));a[:,1]*=math.sqrt(2*pan);stems[name]=a*gain
 music=sum(a for k,a in stems.items() if k!='drums');drums=stems['drums']
 mr=np.sqrt(np.mean(music**2));dr=np.sqrt(np.mean(drums**2))
 drums*=min(10**(-6/20)*mr/max(dr,1e-12),.9*abs(music).max()/max(abs(drums).max(),1e-12))
 if kind!='Field':
  start=round(4*meter*beat*SR);end=round(8*meter*beat*SR)
  drums[start:end]*=10**(-4/20)*np.sqrt(np.mean(music[start:end]**2))/max(np.sqrt(np.mean(drums[start:end]**2)),1e-12)
 # MIX_BALANCE_MINUS_1_5_DB
 drums*=10**(-1.5/20)
 # SOFTEN_BOSS_DRUMS
 from soften_boss_drums import soften_boss_drums
 drums=soften_boss_drums(drums,SR)
 # STAGE3_DRUMS_EXTRA_MINUS_3_DB
 drums*=10**(-3/20)
 a=music+drums;a-=a.mean(axis=0)
 a*=min(.050/max(np.sqrt(np.mean(a*a)),1e-12),.6/max(abs(a).max(),1e-12))
 edge=round(.006*SR);anchor=(a[0]+a[-1])*.5
 for i in range(edge):
  w=(1-i/edge)**2;a[i]=a[i]*(1-w)+anchor*w;a[-1-i]=a[-1-i]*(1-w)+anchor*w
 path=OUT/f'KO_Stage3_{kind}.wav';sf.write(path,a,SR,subtype='PCM_24')
 preview=a[:40*SR].copy();preview[:2400]*=np.linspace(0,1,2400)[:,None];preview[-SR:]*=np.linspace(1,0,SR)[:,None]
 sf.write(OUT/f'KO_Stage3_{kind}_Preview.wav',preview,SR,subtype='PCM_24')
 a,sr=sf.read(path,always_2d=True)
 report=dict(bpm=bpm,sword_sample_used=False,beats_per_bar=meter,seconds=len(a)/sr,rate=sr,channels=2,drum_entry_seconds=4*meter*beat if kind!='Field' else 0,bass_entry_seconds=8*meter*beat if kind!='Field' else 0,peak=float(abs(a).max()),rms=float(np.sqrt(np.mean(a*a))),loop_jump=float(abs(a[0]-a[-1]).max()),finite=bool(np.isfinite(a).all()),clipped=int((abs(a)>=1).sum()))
 assert report['finite'] and report['clipped']==0 and report['loop_jump']<1e-6
 (OUT/f'{kind}_validation.json').write_text(json.dumps(report,indent=2));print(kind,json.dumps(report),flush=True)
compose('MainBoss',88)
