"""KO Stage 1: pursuit, bandit captain, fallen Knight1.
Based on the design document, shipped dialogue, scene art and boss skill data.
GeneralUser GS 2.0.3 sampled instruments, original compositions, no copied melodies.
"""
from pathlib import Path
base=Path(__file__).with_name('build_scene_bgms_final.py').read_text(encoding='utf-8-sig')
exec(compile(base[:base.index('def make(')],str(__file__)+':engine','exec'))
OUT=WORK/'stage1_rebuilt';OUT.mkdir(exist_ok=True)



def make_stage(kind,bpm):
 beat=60/bpm;n=round(192*beat*SR)
 tracks={k:[] for k in ('lead','motion','bass','strings','horn','drums')}
 def ev(k,t,p,l,v):tracks[k].append((t,p,l,v))
 if kind=='Field':
  roots=[38,38,34,36,38,31,34,33]
  themes=[(53,52,50,57,55),(50,53,52,50,45),(53,50,46,50,53),(52,55,52,48,50),
          (57,55,53,52,50),(50,46,43,46,50),(53,50,46,53,50),(52,49,45,49,50)]
  onsets=(0,1.5,3,4,6);lengths=(1.2,1.2,.8,1.7,1.65)
 elif kind=='MidBoss':
  roots=[40,41,40,36,40,35,41,35]
  themes=[(52,53,47),(53,52,48),(52,47,50),(48,52,47),(55,53,52),(51,47,54),(53,48,52),(51,54,52)]
  onsets=(0,3,5.5);lengths=(2.6,2.1,2.1)
 else:
  roots=[36,32,29,31,36,29,32,31]
  themes=[(55,51,58,55),(56,51,48,51),(53,48,56,53),(50,47,55,50),
          (58,55,51,55),(56,53,48,53),(56,51,48,46),(55,50,47,48)]
  onsets=(0,2.5,4.5,6);lengths=(2.15,1.65,1.15,1.65)
 for phrase in range(24):
  ci=phrase%8;t=phrase*8;root=roots[ci];section=phrase//4;thin=section==3
  for j,(on,l,key) in enumerate(zip(onsets,lengths,themes[ci])):
   ev('lead',t+on,key,l,55 if j==0 else 49)
   if kind=='MainBoss' and section in (1,2,4,5):
    ev('horn',t+on,key-12,l,39)
  # Each cue has its own measured motion; low sustained foundation supplies weight.
  if kind=='Field':
   for j,on in enumerate((0,1,2,3,4,5,6,7)):
    if thin and j%2:continue
    ev('motion',t+on,root+12+(7 if j in (3,7) else 0),.66,43 if j%2==0 else 36)
  elif kind=='MidBoss':
   for on in (0,2.5,4,6.5):ev('motion',t+on,root+19,.95,40)
  else:
   for on in (0,2,4,6):ev('motion',t+on,root+19,1.45,42)
  for on in (0,4):ev('bass',t+on,root,3.6,44 if kind=='Field' else 48)
  third=4 if (kind=='MainBoss' and ci in (3,7)) or (kind=='MidBoss' and ci in (5,7)) else 3
  if kind!='Field' or section in (1,2,4,5):
   for key in (root+24,root+24+third,root+31):ev('strings',t,key,7.3,33 if thin else 38)
  # No layered kick+tom hits, snare, cymbals, rolls or timpani.
  ev('drums',t,36,.22,43 if kind=='Field' else 49)
  ev('drums',t+4,41,.27,40 if kind=='Field' else 47)
  if kind=='MainBoss' and ci==7:ev('drums',t+7,43,.22,33)
 specs=[('lead',42 if kind!='MainBoss' else 48,.21,.5,100,4400),
 ('motion',41 if kind=='Field' else 42,.075 if kind=='Field' else .065,.47,145,3200),
 ('bass',43,.15,.5,38,1000),('strings',49,.025 if kind!='MainBoss' else .032,.54,270,4300),
 ('horn',60,.044,.5,85,2300),('drums',0,.05,.5,45,1800)]
 stems={}
 for name,prog,gain,pan,lo,hi in specs:
  if not tracks[name]:continue
  a=render_track(tracks[name],prog,bpm,n,name=='drums').astype(np.float64)
  a=sosfilt(butter(2,[lo,hi],btype='bandpass',fs=SR,output='sos'),np.concatenate([a,a]),axis=0)[n:]
  a[:,0]*=math.sqrt(2*(1-pan));a[:,1]*=math.sqrt(2*pan)
  stems[name]=a*gain
 # Keep percussion underneath the music in both average level and isolated peaks.
 musical=sum(a for name,a in stems.items() if name!='drums')
 percussion=stems['drums']
 music_rms=float(np.sqrt(np.mean(musical**2)))
 drum_rms=float(np.sqrt(np.mean(percussion**2)))
 drum_scale=min(1,10**(-18/20)*music_rms/max(drum_rms,1e-12),.22*abs(musical).max()/max(abs(percussion).max(),1e-12))
 stems['drums']*=drum_scale
 percussion_db=float(20*np.log10(max(np.sqrt(np.mean(stems['drums']**2)),1e-12)/max(music_rms,1e-12)))
 mix=musical+stems['drums'];room=mix.copy()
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
 report=dict(bpm=bpm,percussion_relative_rms_db=percussion_db,seconds=len(a)/sr,channels=2,rate=sr,peak=float(abs(a).max()),rms=float(np.sqrt(np.mean(a*a))),loop_jump=float(abs(a[0]-a[-1]).max()),finite=bool(np.isfinite(a).all()),clipped=int((abs(a)>=1).sum()))
 assert report['finite'] and report['clipped']==0 and report['loop_jump']<1e-6
 (OUT/f'{kind}_validation.json').write_text(json.dumps(report,indent=2));print(kind,json.dumps(report),flush=True)


for kind,bpm in [('Field',104),('MidBoss',88),('MainBoss',92)]:make_stage(kind,bpm)
