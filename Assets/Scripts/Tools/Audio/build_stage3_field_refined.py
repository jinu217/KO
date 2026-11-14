"""Stage 3 alternate: asymmetric machinery / interrupted foundry / organ overload.
No guitar tracks. Electronic bass and drums only. No recorded sword/metal samples.
"""
from pathlib import Path
base=Path(__file__).with_name('build_scene_bgms_final.py').read_text(encoding='utf-8-sig')
exec(compile(base[:base.index('def make(')],str(__file__)+':engine','exec'))
OUT=WORK/'refined_stage3';OUT.mkdir(exist_ok=True)

def compose(kind,bpm):
 beat=60/bpm;meter=3 if kind=='Field' else (5 if kind=='MidBoss' else 4)
 bars=48 if kind!='MidBoss' else 32;n=round(bars*meter*beat*SR)
 tracks={k:[] for k in ('signal','engine','organ','sub','drums','pianoPoint','stringPoint')}
 def ev(k,t,key,l,v):tracks[k].append((t,key,l,v))
 root=35 if kind=='Field' else (32 if kind=='MidBoss' else 30)
 for bar in range(bars):
  t=bar*meter;block=bar//8;reduced=block==3;drum_on=kind=='Field' or bar>=4;bass_on=kind=='Field' or bar>=8
  if kind=='Field':
   # Stable 6/8 downbeats, with alternating sixteenth-note questions and answers.
   cells=(0,1,3,4,6,7,9,11) if bar%2==0 else (0,2,3,5,6,8,9,10)
   for cell in cells:
    on=cell*.25
    accent=cell in (0,6)
    key=root+7+(1 if (bar%2==0 and cell==11) or (bar%2==1 and cell==5) else 0)
    ev('signal',t+on,key,.17 if not accent else .34,(53 if block%2==0 else 56) if accent else (39 if cell in (3,9) else 30))
   kick=(0,1.5) if bar%2==0 else (0,1.25,1.5)
   snare=(1,2.5)
  elif kind=='MidBoss':
   # Five beats: a three-hit hammer, pause, then a delayed two-hit answer.
   for on,key,l in ((0,root+12,.85),(.75,root+12,.5),(1.5,root+15,.8),(3.5,root+12,.65),(4.25,root+13,.9)):
    ev('signal',t+on,key,l,62 if on==0 else 50)
   kick=(0,.75,3.5);snare=(2,4.5)
  else:
   # Broad low organ proclamations over a cyclic electronic engine.
   seq=(root+24,root+31) if bar%2==0 else (root+27,root+24)
   for on,key in zip((0,2),seq):
    ev('organ',t+on,key,1.8,49 if not reduced else 41)
    if block in (1,2,4,5):ev('organ',t+on,key+7,1.75,34)
   for on in (0,1.5,3):ev('signal',t+on,root+19,.6,46)
   kick=(0,1.5,2.75);snare=(2,)
  if bass_on:
   pulse=((0,1.5) if bar%2==0 else (0,1.5,2.75)) if kind=='Field' else ((0,.75,1.5,3.5,4.25) if kind=='MidBoss' else (0,.5,1.5,2,2.75,3.5))
   for j,on in enumerate(pulse):
    if kind!='Field' and reduced and j%2:continue
    ev('engine',t+on,root,.30 if kind!='MainBoss' else .45,68 if j==0 else 53)
   ev('sub',t,root,meter-.25,45)
  if kind in ('Field','MidBoss') and bar%4==0:
   ev('organ',t,root+19,meter*3.7,24 if block in (0,3) else 29)
  if drum_on:
   for on in kick:ev('drums',t+on,36,.16,81 if on==0 else 60)
   for on in snare:ev('drums',t+on,38,.15,66)
   for on in np.arange(0,meter,.5):ev('drums',t+float(on),42,.055,18)
   if kind=='Field' and bar%2:
    for on in (1.25,2.75):ev('drums',t+on,42,.045,15)
  if kind=='Field' and bar%8==3:
   # Short piano punctuation, alternating the question each eight bars.
   notes=(root+19,root+12) if (bar//8)%2==0 else (root+15,root+12)
   for on,key,length in zip((1.5,2.5),notes,(.42,.35)):
    ev('pianoPoint',t+on,key,length,38 if on==1.5 else 32)
  if kind=='Field' and bar%8==7:
   # A low bowed answer at the next transition; no continuous new background layer.
   for on,key,length in ((0,root+12,1.15),(1.5,root+15,1.05)):
    ev('stringPoint',t+on,key,length,35 if on==0 else 31)
 specs=[('signal',38,.13,.46,75,1250),
 ('engine',38,.18,.50,32,950),('organ',19,.033,.54,100,1600),('sub',33,.070,.5,35,600),('drums',24,.15,.5,45,3800),('pianoPoint',0,.055,.52,170,1800),('stringPoint',42,.045,.48,150,2000)]
 stems={}
 for name,program,gain,pan,lo,hi in specs:
  if not tracks[name]:continue
  a=render_track(tracks[name],program,bpm,n,name=='drums').astype(np.float64)
  a=sosfilt(butter(2,[lo,hi],btype='bandpass',fs=SR,output='sos'),np.concatenate([a,a]),axis=0)[n:]
  if kind!='Field' and name=='drums':a[:round(4*meter*beat*SR)]=0
  if kind!='Field' and name in ('engine','sub'):a[:round(8*meter*beat*SR)]=0
  a[:,0]*=math.sqrt(2*(1-pan));a[:,1]*=math.sqrt(2*pan);stems[name]=a*gain
 base_music=sum(a for k,a in stems.items() if k not in ('drums','pianoPoint','stringPoint'))
 points=stems['pianoPoint']+stems['stringPoint']
 point_scale=min(1,.18*abs(base_music).max()/max(abs(points).max(),1e-12),10**(-25/20)*np.sqrt(np.mean(base_music**2))/max(np.sqrt(np.mean(points**2)),1e-12))
 # POINTS_PLUS_1_5_DB
 point_scale*=10**(1.5/20)
 stems['pianoPoint']*=point_scale;stems['stringPoint']*=point_scale
 music=sum(a for k,a in stems.items() if k!='drums');drums=stems['drums']
 mr=np.sqrt(np.mean(music**2));dr=np.sqrt(np.mean(drums**2))
 drums*=min(10**(-6/20)*mr/max(dr,1e-12),.9*abs(music).max()/max(abs(drums).max(),1e-12))
 if kind!='Field':
  start=round(4*meter*beat*SR);end=round(8*meter*beat*SR)
  drums[start:end]*=10**(-4/20)*np.sqrt(np.mean(music[start:end]**2))/max(np.sqrt(np.mean(drums[start:end]**2)),1e-12)
 # STAGE3_DRUMS_EXTRA_MINUS_3_DB
 drums*=10**(-3/20)
 # FIELD_DRUMS_ADDITIONAL_MINUS_3_DB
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
 report=dict(time_signature='6/8' if kind=='Field' else '5/4',subdivision='sixteenths, alternating two-bar rhythm',bpm=bpm,sword_sample_used=False,accent_instruments=['piano','cello'],beats_per_bar=meter,seconds=len(a)/sr,rate=sr,channels=2,drum_entry_seconds=4*meter*beat if kind!='Field' else 0,bass_entry_seconds=8*meter*beat if kind!='Field' else 0,peak=float(abs(a).max()),rms=float(np.sqrt(np.mean(a*a))),loop_jump=float(abs(a[0]-a[-1]).max()),finite=bool(np.isfinite(a).all()),clipped=int((abs(a)>=1).sum()))
 assert report['finite'] and report['clipped']==0 and report['loop_jump']<1e-6
 (OUT/f'{kind}_validation.json').write_text(json.dumps(report,indent=2));print(kind,json.dumps(report),flush=True)
compose('Field',94)
