"""KO Stage 1 final arrangement: pursuit / bandit captain / fallen knight.
Original melodies, GeneralUser GS samples. Rendered continuously for natural releases.
Percussion is deliberately subordinate; scale comes from voicing, phrasing and orchestration.
"""
from pathlib import Path
base=Path(__file__).with_name('build_scene_bgms_final.py').read_text(encoding='utf-8-sig')
exec(compile(base[:base.index('def make(')],str(__file__)+':engine','exec'))
OUT=WORK/'stage1_final_arrangement';OUT.mkdir(exist_ok=True)

def compose(kind,bpm):
 beat=60/bpm;n=round(192*beat*SR)
 names=('theme','pulse','bass','harmony','brass','choir','drums')
 tracks={k:[] for k in names}
 def ev(k,t,key,length,velocity):tracks[k].append((t,key,length,velocity))
 if kind=='Field':
  roots=[38,38,34,36,38,31,34,33]
  tunes=[(57,57,62,60,57,53),(57,55,53,50,53,57),(58,58,62,60,58,53),(55,55,60,58,55,52),
         (62,60,57,55,53,50),(58,57,55,50,46,50),(58,62,60,58,53,50),(57,55,52,49,52,57)]
  grid=(0,1,2.5,4,5,6.5);lengths=(.8,1.1,1.1,.8,1.1,1.1)
 elif kind=='MidBoss':
  roots=[40,40,36,41,40,36,35,35]
  tunes=[(59,52,55,54),(59,55,52,50),(55,48,52,50),(60,53,57,55),
         (62,59,55,52),(60,55,52,48),(59,54,51,47),(54,51,47,52)]
  grid=(0,2,3.5,5.5);lengths=(1.7,1.2,1.7,2.1)
 else:
  roots=[36,32,29,31,36,29,32,31]
  tunes=[(67,63,62,60),(68,63,60,58),(65,60,56,55),(62,59,55,59),
         (72,70,67,63),(68,65,60,56),(68,63,60,58),(67,62,59,60)]
  grid=(0,2.5,4,6);lengths=(2.15,1.15,1.65,1.65)
 for phrase in range(24):
  ci=phrase%8;section=phrase//4;t=phrase*8;root=roots[ci]
  # Theme, answer, expansion, tension respite, return, final expansion.
  density=(.84,.94,1,.70,.94,1.04)[section]
  third=4 if ((kind=='MidBoss' and ci in (6,7)) or (kind=='MainBoss' and ci in (3,7)) or (kind=='Field' and ci==7)) else 3
  for j,(on,key,length) in enumerate(zip(grid,tunes[ci],lengths)):
   ev('theme',t+on,key,length,round((56 if j==0 else 50)*density))
   if kind=='MainBoss' and section in (1,2,4,5) and j in (0,2):
    # Sustained low brass supports the theme; no high brass fanfare.
    ev('brass',t+on,key-12,length,40)
  if kind=='Field':
   # Forward tread: repeated low notes rather than wandering decorative melody.
   for j in range(8):
    if section==3 and j%2:continue
    ev('pulse',t+j,root+12+(7 if j in (3,7) else 0),.65,46 if j%2==0 else 39)
  elif kind=='MidBoss':
   for on in (0,1.5,4,5.5):ev('pulse',t+on,root+19,.95,43)
  else:
   for on in (0,1.5,3,4,5.5,7):
    if section==3 and on in (1.5,5.5):continue
    ev('pulse',t+on,root+19,.90,45 if on in (0,4) else 38)
  for on in (0,4):ev('bass',t+on,root,3.65,46)
  # Open-spaced voicings preserve low-end clarity and orchestral size.
  if kind!='Field' or section in (1,2,4,5):
   for key in (root+19,root+24+third,root+36):ev('harmony',t,key,7.35,round(35*density))
  if kind=='MainBoss' and section in (2,5):
   for key in (root+31,root+36):ev('choir',t,key,7.1,31)
  # Quiet single strokes, no stacked kick+tom accents, rolls, snare or cymbals.
  ev('drums',t,36,.20,42)
  ev('drums',t+4,41,.28,39)
 specs=[('theme',41 if kind=='Field' else (42 if kind=='MidBoss' else 48),.19,.50,145,6200),
 ('pulse',42,.075 if kind=='Field' else .060,.45,150,3400),
 ('bass',43,.12,.5,40,950),('harmony',49,.028 if kind!='MainBoss' else .038,.56,300,5100),
 ('brass',60,.050,.49,130,2800),('choir',52,.014,.5,420,3600),
 ('drums',0,.045,.5,48,1700)]
 stems={}
 for name,program,gain,pan,lo,hi in specs:
  if not tracks[name]:continue
  a=render_track(tracks[name],program,bpm,n,name=='drums').astype(np.float64)
  a=sosfilt(butter(2,[lo,hi],btype='bandpass',fs=SR,output='sos'),np.concatenate([a,a]),axis=0)[n:]
  a[:,0]*=math.sqrt(2*(1-pan));a[:,1]*=math.sqrt(2*pan)
  stems[name]=a*gain
 music=sum(a for k,a in stems.items() if k!='drums');drums=stems['drums']
 mr=float(np.sqrt(np.mean(music**2)));dr=float(np.sqrt(np.mean(drums**2)))
 drums*=min(1,10**(-22/20)*mr/max(dr,1e-12),.16*abs(music).max()/max(abs(drums).max(),1e-12))
 percussion_db=float(20*np.log10(max(np.sqrt(np.mean(drums**2)),1e-12)/max(mr,1e-12)))
 mix=music+drums;room=mix.copy()
 # Shared restrained room: two short early reflections, no smeared long echo.
 for sec,gain in ((.063,.035),(.127,.023)):
  room+=np.roll(music[:,::-1],round(sec*SR),axis=0)*gain
 room-=room.mean(axis=0)
 room*=min(.046/max(np.sqrt(np.mean(room**2)),1e-12),.5/max(abs(room).max(),1e-12))
 edge=round(.006*SR);anchor=(room[0]+room[-1])*.5
 for i in range(edge):
  w=(1-i/edge)**2;room[i]=room[i]*(1-w)+anchor*w;room[-1-i]=room[-1-i]*(1-w)+anchor*w
 path=OUT/f'KO_Stage1_{kind}.wav';sf.write(path,room,SR,subtype='PCM_24')
 # Preview includes the opening identity and first orchestration expansion.
 preview=room[:40*SR].copy();preview[:4800]*=np.linspace(0,1,4800)[:,None];preview[-SR:]*=np.linspace(1,0,SR)[:,None]
 sf.write(OUT/f'KO_Stage1_{kind}_Preview.wav',preview,SR,subtype='PCM_24')
 decoded,sr=sf.read(path,always_2d=True)
 report=dict(bpm=bpm,seconds=len(decoded)/sr,rate=sr,channels=2,peak=float(abs(decoded).max()),rms=float(np.sqrt(np.mean(decoded**2))),percussion_relative_rms_db=percussion_db,loop_jump=float(abs(decoded[0]-decoded[-1]).max()),finite=bool(np.isfinite(decoded).all()),clipped_samples=int((abs(decoded)>=1).sum()),section_rms=[float(np.sqrt(np.mean(x*x))) for x in np.array_split(decoded,6)])
 assert report['finite'] and report['clipped_samples']==0 and report['loop_jump']<1e-6 and percussion_db<=-22
 (OUT/f'{kind}_validation.json').write_text(json.dumps(report,indent=2));print(kind,json.dumps(report),flush=True)
for kind,bpm in [('Field',108),('MidBoss',96),('MainBoss',104)]:compose(kind,bpm)
