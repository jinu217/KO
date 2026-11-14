"""KO Stage 1: pursuit, bandit captain, fallen Knight1.
Based on the design document, shipped dialogue, scene art and boss skill data.
GeneralUser GS 2.0.3 sampled instruments, original compositions, no copied melodies.
"""
from pathlib import Path
base=Path(__file__).with_name('build_scene_bgms_final.py').read_text(encoding='utf-8-sig')
exec(compile(base[:base.index('def make(')],str(__file__)+':engine','exec'))
OUT=WORK/'stage1_boss_grave';OUT.mkdir(exist_ok=True)


def make_stage(kind,bpm):
 beat=60/bpm;n=round(192*beat*SR)
 tracks={k:[] for k in ('lead','bass','strings','horn','drums','timpani')}
 def ev(k,t,p,l,v):tracks[k].append((t,p,l,v))
 main=kind=='MainBoss'
 roots=[36,36,32,32,29,29,31,31] if main else [38,38,39,38,34,33,38,38]
 # Broad phrases and long suspensions, no bouncing brass or repeated comic stabs.
 themes=[(55,51,50),(55,56,55),(51,48,46),(51,53,51),(48,44,43),(48,50,48),(50,47,43),(47,50,55)] if main else [(50,53,50),(50,48,45),(51,50,46),(50,45,48),(46,50,46),(45,49,45),(50,48,45),(48,45,50)]
 for phrase in range(24):
  ci=phrase%8;t=phrase*8;root=roots[ci];section=phrase//4
  sparse=section==3
  onsets=(0,3,5.5) if main else (0,2.5,5)
  lengths=(2.8,2.25,2.15) if main else (2.2,2.2,2.6)
  for j,(on,l,key) in enumerate(zip(onsets,lengths,themes[ci])):
   ev('lead',t+on,key,l,55 if j==0 else 49)
   if main and not sparse:
    # A quiet octave below supports the strings, rather than a high fanfare.
    ev('horn',t+on,key-12,l,42)
  third=4 if main and ci in (6,7) else 3
  # Upper harmonic bed remains soft; changes happen once per two bars.
  for key in (root+24,root+24+third,root+31):
   ev('strings',t,key,7.5,36 if sparse else 42)
  for on in (0,4):
   ev('bass',t+on,root,3.65,53 if main else 49)
   ev('timpani',t+on,root+12,1.7,47 if main else 40)
  # Wide gaps between low drum blows create weight instead of a skipping groove.
  for on,v in ((0,76),(2.5,43),(4,67),(6.5,38)):
   ev('drums',t+on,36,.22,v if main else v-7)
  for on in (0,4):ev('drums',t+on,41,.40,74 if main else 63)
  if main and not sparse:ev('drums',t+6,43,.32,44)
  if phrase%8==7:
   for on,key,v in ((6,43,39),(7,41,48)):ev('drums',t+on,key,.4,v)
 specs=[('lead',48 if main else 42,.19 if main else .21,.5,100,4200),
 ('bass',43,.17,.5,34,900),('strings',49,.034,.54,260,4200),
 ('horn',60,.060,.49,75,2300),('timpani',47,.060,.5,45,1800),
 ('drums',0,.20 if main else .17,.5,32,2200)]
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

for kind,bpm in [('MidBoss',92),('MainBoss',96)]:make_stage(kind,bpm)
