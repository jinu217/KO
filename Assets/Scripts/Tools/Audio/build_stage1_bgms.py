"""KO Stage 1: pursuit, bandit captain, fallen Knight1.
Based on the design document, shipped dialogue, scene art and boss skill data.
GeneralUser GS 2.0.3 sampled instruments, original compositions, no copied melodies.
"""
from pathlib import Path
base=Path(__file__).with_name('build_scene_bgms_final.py').read_text(encoding='utf-8-sig')
exec(compile(base[:base.index('def make(')],str(__file__)+':engine','exec'))
OUT=WORK/'stage1_heavy';OUT.mkdir(exist_ok=True)

def make_stage(kind,bpm):
 beat=60/bpm;n=round(256*beat*SR)
 tracks={k:[] for k in ('lead','pluck','bass','strings','horn','drums')}
 def ev(k,t,p,l,v):tracks[k].append((t,p,l,v))
 # Low-register combat riffs: no high decorative tune or bright roaming arpeggio.
 if kind=='Field':
  roots=[36,36,35,36,32,32,31,36]
  motifs=[(0,0,7,0,3,0,10,7),(0,0,7,10,7,3,0,0),
          (0,0,7,0,3,0,7,10),(0,7,0,3,0,10,7,0)]
  grid=(0,.5,1.5,2,3,4,5.5,7)
 elif kind=='MidBoss':
  roots=[38,38,39,38,34,36,37,38]
  motifs=[(0,0,0,1,0,7,0),(0,0,7,0,1,0,0),
          (0,7,0,1,0,0,7),(0,0,1,0,7,1,0)]
  grid=(0,.5,1,2.5,4,4.5,6)
 else:
  roots=[40,40,39,35,36,33,35,40]
  motifs=[(0,7,3,2,0),(7,3,0,7,3),(0,7,3,5,7),(0,4,7,5,4)]
  grid=(0,1.5,3,4,6)
 for phrase in range(32):
  ci=phrase%8;root=roots[ci];t=phrase*8;section=phrase//4
  # Brief reduced texture keeps the combat pulse running throughout the loop.
  reduced=section==4
  motif=motifs[ci%4]
  for j,(on,interval) in enumerate(zip(grid,motif)):
   length=(.25 if j%3!=2 else .50) if kind!='MainBoss' else (1.15 if j<4 else 1.7)
   key=root+12+interval
   ev('lead',t+on,key,length,73 if j in (0,4) else 63)
   if kind=='MainBoss' and not reduced:
    ev('horn',t+on,key,length*.83,43)
   elif kind=='Field' and j in (0,4):
    ev('horn',t+on,key,.6,43)
  if kind=='Field':
   for j in range(8):
    if reduced and j%2:continue
    # Repeated fifths articulate forward momentum without competing melodic runs.
    ev('pluck',t+j,root+12+(7 if j%4==3 else 0),.46,54 if j%2==0 else 40)
   bass_grid=(0,2,4,6)
  elif kind=='MidBoss':
   for j,on in enumerate(grid):
    ev('pluck',t+on,root+19,.23 if j!=6 else .65,53)
   bass_grid=grid
  else:
   # Short-long gallop; the low horn declares authority over relentless strings.
   for bar in (0,4):
    for on in (0,.75,1.5,2,2.75,3.5):
     if reduced and on in (.75,2.75):continue
     ev('pluck',t+bar+on,root+12+(7 if on in (1.5,3.5) else 0),.32,59 if on in (0,2) else 45)
   bass_grid=(0,1.5,2,3.5,4,5.5,6,7.5)
  for on in bass_grid:
   ev('bass',t+on,root,.40 if kind!='MainBoss' else .62,60 if on in (0,4) else 50)
  # Sparse, close minor voicings stay above the bass; avoid a constant muddy pad.
  if kind!='Field' or section in (2,3,6,7):
   third=4 if kind=='MainBoss' and ci in (3,7) else 3
   for on in (0,4):
    for k in (root+24,root+24+third,root+31):ev('strings',t+on,k,2.5 if kind!='MainBoss' else 3.3,38 if reduced else 45)
  for bar in (0,4):
   kicks=((0,73),(1.5,48),(2,66),(3.5,43)) if kind=='Field' else (((0,78),(.75,53),(2,72),(2.75,46),(3.5,57)) if kind=='MidBoss' else ((0,80),(1.5,59),(2,75),(3.5,58)))
   for on,v in kicks:ev('drums',t+bar+on,36,.13,v)
   for on in (0,2):ev('drums',t+bar+on,41,.30,72 if kind=='Field' else 82)
   if kind=='MainBoss':
    for on in (0,2):ev('drums',t+bar+on,41,.22,62)
  if phrase%4==3 and not reduced:
   for j,on in enumerate((6.5,7,7.25,7.5)):
    ev('drums',t+on,(45,43,43,41)[j],.15,46+j*3)
 specs=[('lead',42 if kind=='Field' else (61 if kind=='MidBoss' else 60),.21 if kind!='MainBoss' else .23,.50,90,3000),
 ('pluck',43 if kind!='MainBoss' else 42,.09 if kind!='MainBoss' else .11,.47,85,2800),
 ('bass',43,.22,.50,32,850),('strings',49,.035 if kind!='MainBoss' else .045,.53,300,4600),
 ('horn',47 if kind=='Field' else 48,.055 if kind!='MainBoss' else .065,.51,90,3000),
 ('drums',0,.19 if kind=='Field' else (.22 if kind=='MidBoss' else .24),.50,30,2600)]
 stems={}
 for name,prog,gain,pan,lo,hi in specs:
  if not tracks[name]:continue
  a=render_track(tracks[name],prog,bpm,n,name=='drums').astype(np.float64)
  a=sosfilt(butter(2,[lo,hi],btype='bandpass',fs=SR,output='sos'),np.concatenate([a,a]),axis=0)[n:]
  a[:,0]*=math.sqrt(2*(1-pan));a[:,1]*=math.sqrt(2*pan)
  stems[name]=a*gain
 mix=sum(stems.values());room=mix.copy()
 for sec,gain in ((.051,.034),(.103,.022)):
  room+=np.roll(mix[:,::-1],round(sec*SR),axis=0)*gain
 room-=room.mean(axis=0)
 # Match perceived level across variants instead of making bosses merely louder.
 room*=min(.050/max(np.sqrt(np.mean(room**2)),1e-9),.55/max(abs(room).max(),1e-9))
 edge=round(.006*SR);anchor=(room[0]+room[-1])*.5
 for i in range(edge):
  w=(1-i/edge)**2;room[i]=room[i]*(1-w)+anchor*w;room[-1-i]=room[-1-i]*(1-w)+anchor*w
 path=OUT/f'KO_Stage1_{kind}.wav';sf.write(path,room,SR,subtype='PCM_24')
 preview=room[:32*SR].copy();preview[:4800]*=np.linspace(0,1,4800)[:,None];preview[-SR:]*=np.linspace(1,0,SR)[:,None]
 sf.write(OUT/f'KO_Stage1_{kind}_Preview.wav',preview,SR,subtype='PCM_24')
 a,sr=sf.read(path,always_2d=True)
 report=dict(bpm=bpm,seconds=len(a)/sr,channels=2,rate=sr,peak=float(abs(a).max()),rms=float(np.sqrt(np.mean(a*a))),loop_jump=float(abs(a[0]-a[-1]).max()),finite=bool(np.isfinite(a).all()),clipped=int((abs(a)>=1).sum()))
 assert report['finite'] and report['clipped']==0 and report['loop_jump']<1e-6
 (OUT/f'{kind}_validation.json').write_text(json.dumps(report,indent=2));print(kind,json.dumps(report),flush=True)
for kind,bpm in [('Field',112),('MidBoss',128),('MainBoss',144)]:make_stage(kind,bpm)
