"""KO Stage 2: occupied stone outskirts, first mechanized enemies, compulsive safety.
Original scores; existing GeneralUser GS production samples. No Stage 1 melody reuse.
"""
from pathlib import Path
base=Path(__file__).with_name('build_scene_bgms_final.py').read_text(encoding='utf-8-sig')
exec(compile(base[:base.index('def make(')],str(__file__)+':engine','exec'))
OUT=WORK/'stage2';OUT.mkdir(exist_ok=True)

def compose(kind,bpm):
 beat=60/bpm;n=round(192*beat*SR)
 tracks={k:[] for k in ('theme','mechanism','bass','arch','organ','drums')}
 def ev(k,t,key,l,v):tracks[k].append((t,key,l,v))
 if kind=='Field':
  roots=[31,31,32,29,31,27,32,26]
  themes=[(62,58,57,55),(58,57,55,50),(63,60,58,56),(60,56,53,55),
          (65,62,58,57),(63,58,55,51),(63,60,56,55),(62,57,54,55)]
  onsets=(0,2,3.5,6);lengths=(1.6,1.0,1.9,1.6)
 elif kind=='MidBoss':
  roots=[36,31,36,37,32,29,31,31]
  themes=[(60,55,58,54,55),(59,55,50,54,55),(63,60,55,58,55),(61,56,60,58,56),
          (63,60,56,58,60),(60,56,53,55,56),(62,59,55,54,55),(59,55,50,59,60)]
  onsets=(0,1,2.5,4.5,6.5);lengths=(.75,1.1,1.4,1.5,1.15)
 else:
  roots=[30,30,26,35,30,31,26,25]
  themes=[(66,61,57),(64,61,56),(66,62,57),(66,62,59),
          (69,66,61),(67,62,59),(66,62,57),(65,61,58)]
  onsets=(0,3,5.5);lengths=(2.6,2.1,2.1)
 for phrase in range(24):
  ci=phrase%8;t=phrase*8;root=roots[ci];section=phrase//4;reduced=section==3
  # Cold, regular machinery underneath a separate measured orchestral statement.
  for j,(on,key,l) in enumerate(zip(onsets,themes[ci],lengths)):
   ev('theme',t+on,key,l,56 if j==0 else 50)
  if kind=='Field':
   for j,on in enumerate((0,1,2,3,4,5,6,7)):
    if reduced and j%2:continue
    ev('mechanism',t+on,root+24+(7 if j in (2,6) else 0),.42,46 if j%2==0 else 37)
  elif kind=='MidBoss':
   # Guard and burst: five firm pulses, then a gap, rather than a skittish solo line.
   for on in (0,1,2,4,5):ev('mechanism',t+on,root+24,.58,48 if on in (0,4) else 40)
  else:
   # Slow recurring boundary, echoing the boss's insistence on returning to safety.
   for on in (0,2,4,6):ev('mechanism',t+on,root+24,1.25,45)
  for on in (0,4):ev('bass',t+on,root,3.65,48)
  third=4 if (kind=='Field' and ci==7) or (kind=='MidBoss' and ci in (1,6,7)) or (kind=='MainBoss' and ci==7) else 3
  for key in (root+24,root+24+third,root+31):ev('arch',t,key,7.35,33 if reduced else 39)
  # Low pipe-organ foundation belongs to stone fortifications, not a sci-fi dance pulse.
  if kind!='Field' or section in (1,2,4,5):
   for key in (root+12,root+19):ev('organ',t,key,7.4,35 if kind!='MainBoss' else 40)
  for bar in (0,4):
   if kind=='Field': pattern=((0,36,63),(2,41,48),(3,36,39))
   elif kind=='MidBoss':pattern=((0,36,74),(1.5,41,50),(2,36,61),(3,43,46))
   else:pattern=((0,36,76),(2,41,57),(3.5,36,43))
   for on,key,v in pattern:ev('drums',t+bar+on,key,.22,v)
  if kind=='MidBoss' and ci==7:ev('drums',t+7,41,.30,48)
 specs=[('theme',41 if kind=='Field' else (48 if kind=='MidBoss' else 49),.18 if kind!='MainBoss' else .20,.5,170,5200),
 ('mechanism',45 if kind=='Field' else (42 if kind=='MidBoss' else 48),.10 if kind=='Field' else .075,.45,210,4100),
 ('bass',43,.12,.5,39,1000),('arch',49,.028,.56,320,4400),
 ('organ',19,.023 if kind!='MainBoss' else .034,.5,90,1800),('drums',0,.14,.5,45,3400)]
 stems={}
 for name,program,gain,pan,lo,hi in specs:
  a=render_track(tracks[name],program,bpm,n,name=='drums').astype(np.float64)
  a=sosfilt(butter(2,[lo,hi],btype='bandpass',fs=SR,output='sos'),np.concatenate([a,a]),axis=0)[n:]
  a[:,0]*=math.sqrt(2*(1-pan));a[:,1]*=math.sqrt(2*pan);stems[name]=a*gain
 music=sum(a for k,a in stems.items() if k!='drums');drums=stems['drums']
 mr=float(np.sqrt(np.mean(music**2)));dr=float(np.sqrt(np.mean(drums**2)))
 drums*=min(10**(-12/20)*mr/max(dr,1e-12),.55*abs(music).max()/max(abs(drums).max(),1e-12))
 percussion_db=float(20*np.log10(max(np.sqrt(np.mean(drums**2)),1e-12)/max(mr,1e-12)))
 room=music+drums
 for sec,gain in ((.083,.040),(.163,.026)):room+=np.roll(music[:,::-1],round(sec*SR),axis=0)*gain
 room-=room.mean(axis=0);room*=min(.047/max(np.sqrt(np.mean(room**2)),1e-12),.52/max(abs(room).max(),1e-12))
 edge=round(.006*SR);anchor=(room[0]+room[-1])*.5
 for i in range(edge):
  w=(1-i/edge)**2;room[i]=room[i]*(1-w)+anchor*w;room[-1-i]=room[-1-i]*(1-w)+anchor*w
 path=OUT/f'KO_Stage2_{kind}.wav';sf.write(path,room,SR,subtype='PCM_24')
 preview=room[:40*SR].copy();preview[:2400]*=np.linspace(0,1,2400)[:,None];preview[-SR:]*=np.linspace(1,0,SR)[:,None]
 sf.write(OUT/f'KO_Stage2_{kind}_Preview.wav',preview,SR,subtype='PCM_24')
 a,sr=sf.read(path,always_2d=True)
 report=dict(bpm=bpm,seconds=len(a)/sr,rate=sr,channels=2,peak=float(abs(a).max()),rms=float(np.sqrt(np.mean(a*a))),percussion_relative_rms_db=percussion_db,loop_jump=float(abs(a[0]-a[-1]).max()),finite=bool(np.isfinite(a).all()),clipped=int((abs(a)>=1).sum()))
 assert report['finite'] and report['clipped']==0 and report['loop_jump']<1e-6
 (OUT/f'{kind}_validation.json').write_text(json.dumps(report,indent=2));print(kind,json.dumps(report),flush=True)
for kind,bpm in [('Field',100),('MidBoss',102),('MainBoss',94)]:compose(kind,bpm)
