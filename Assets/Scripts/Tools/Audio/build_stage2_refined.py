"""Stage 2 approved guitar direction, three separate full-loop scores.
Field keeps the approved D riff. Bosses have independent C# and C riffs,
strong openings and progressively broader stereo guitar arrangements. No orchestral pad.
"""
from pathlib import Path
base=Path(__file__).with_name('build_scene_bgms_final.py').read_text(encoding='utf-8-sig')
exec(compile(base[:base.index('def make(')],str(__file__)+':engine','exec'))
OUT=WORK/'refined_stage2';OUT.mkdir(exist_ok=True)

def compose(kind,bpm):
 beat=60/bpm;n=round(192*beat*SR)
 tracks={k:[] for k in ('riff','body','octave','bass','drums','grooveBass','extraDrums')}
 def ev(k,t,key,l,v):tracks[k].append((t,key,l,v))
 if kind=='Field':
  patterns=[[(0,38,.32),(.5,38,.26),(1.75,38,.42),(2.5,45,.35),(3.25,41,.48)],
   [(0,38,.60),(1,38,.25),(1.5,39,.30),(2.5,38,.52),(3.5,38,.26)],
   [(0,39,.48),(.75,39,.26),(1.75,38,.34),(2.5,44,.28),(3.25,38,.52)],
   [(0,38,.48),(1.5,38,.28),(2,41,.50),(3,37,.65)],[(0,38,1.1),(2.5,38,.80)]]
  order=[0,1,0,3,2,1,2,3,0,1,0,3,2,1,2,3,0,0,2,3,2,1,2,3,4,4,4,3,0,1,0,3,0,1,0,3,2,1,2,3,0,1,2,3,0,1,2,3]
 elif kind=='MidBoss':
  # Fixed C# pedal, terse attacks and upward answers; never a downward root sequence.
  patterns=[[(0,37,.28),(.5,37,.23),(1.5,44,.52),(2.5,37,.28),(3,37,.58)],
   [(0,37,.55),(1,37,.24),(1.5,40,.40),(2.5,44,.28),(3.25,37,.46)],
   [(0,37,.30),(.75,37,.25),(1.5,43,.32),(2.25,44,.50),(3.25,37,.43)],
   [(0,37,.75),(1.5,44,.45),(2.5,45,.40),(3.25,44,.50)],
   [(0,37,1.7),(2.5,44,1.1)]]
  order=[0,1,0,2,0,1,3,2,0,1,0,3,2,1,0,3,0,0,2,3,0,1,2,3,4,4,1,2,4,4,0,3,0,1,2,3,0,1,0,2,3,1,2,3,0,1,0,3]
 else:
  # Broad D power-riff: fifth and octave climb upward, with long open answers.
  patterns=[[(0,38,.78),(1.5,45,.78),(3,50,.72)],
   [(0,38,1.05),(2,41,.65),(3,45,.72)],
   [(0,41,.92),(1.5,46,.70),(3,50,.72)],
   [(0,38,1.8),(2.5,50,1.15)],
   [(0,38,1.9),(2.5,45,1.2)],
   [(0,45,1.0),(1.5,50,.85),(3,53,.72)]]
  order=[0,1,0,3,0,1,2,3,0,1,2,3,0,1,5,3,0,2,0,3,1,2,5,3,4,4,1,3,4,4,2,3,0,1,2,3,0,1,5,3,2,5,0,3,0,1,5,3]
 if kind=='MidBoss':
  patterns.append([(0,37,.55),(1,37,.24),(1.75,44,.65),(3,40,.42),(3.5,37,.25)])
  for index in (10,18,34,42):order[index]=5
 elif kind=='MainBoss':
  patterns.append([(0,38,.55),(1,38,.28),(1.75,45,.72),(3,48,.68)])
  for index in (10,18,34,42):order[index]=6
 for bar,pi in enumerate(order):
  t=bar*4;pattern=patterns[pi];section=bar//8;reduced=section==3
  for j,(on,key,length) in enumerate(pattern):
   velocity=(81 if j==0 else (70 if kind=='Field' and key==38 else 65))
   ev('riff',t+on,key,length,velocity)
   if kind=='Field' or bar<8 or reduced:
    ev('bass',t+on,key-12,length*.94,65 if j==0 else 55)
   if kind=='Field':
    if j==0 or (bar%4==3 and j==len(pattern)-1):ev('body',t+on+.012,key+7,length*.95,52)
    if section in (1,2,4,5) and bar%8==6 and j==len(pattern)-1:
     # Small guitar harmonic answer stays inside the approved guitar palette.
     ev('octave',t+on+.018,key+7,length*.80,31)
   else:
    # Wide power fifths follow the riff exactly, not an unrelated background harmony.
    ev('body',t+on+.012,key+7,length*.97,55 if j==0 else 46)
    if kind=='MainBoss' and not reduced:
     ev('octave',t+on+.018,key+12,min(length*1.10,1.6),48 if j==0 else 41)
    elif kind=='MidBoss' and section in (1,2,4,5) and j==0:
     ev('octave',t+on+.018,key+12,length*.95,43)
  if kind=='Field':
   hits=[(0,36,79),(1.75,36,51),(2,38,58),(3.25,36,49)]
  elif kind=='MidBoss':
   hits=[(0,36,81),(1.5,36,55),(2,38,65),(3,41,47)]
  else:
   hits=[(0,36,84),(1.5,41,51),(2,38,66),(3.25,36,52)]
  for on,key,v in hits:
   if reduced and on not in (0,2):continue
   if kind=='Field' or bar<8 or reduced:ev('drums',t+on,key,.19,v)
  if bar%8==7:
   ev('drums',t+3.5,41,.23,48)
  if kind!='Field' and bar>=8 and not reduced:
   # Kick and bass lock together: du-dung-TAK / du-du-dung-TAK.
   kick_grid=(0,.5,2,2.5,2.75)
   for j,on in enumerate(kick_grid):
    key=next((key for at,key,length in reversed(pattern) if at<=on),pattern[0][1])
    ev('grooveBass',t+on,key-12,(.26 if j in (0,2) else .16) if kind=='MidBoss' else (.42 if j in (0,2) else .22),79 if j in (0,2) else 66)
    ev('extraDrums',t+on,36,.14,83 if j in (0,2) else 65)
   for on in (1,3):ev('extraDrums',t+on,38,.16,73 if kind=='MidBoss' else 76)
   for j in range(8):ev('extraDrums',t+j*.5,42,.065,33 if j%2==0 else 26)
   if kind=='MidBoss' and bar%4==3:
    ev('grooveBass',t+3.75,37-12,.13,46)
    ev('extraDrums',t+3.75,36,.12,37)
   if kind=='MainBoss' and bar%2:
    ev('grooveBass',t+3.5,pattern[-1][1]-12,.21,63)
    ev('extraDrums',t+3.5,36,.14,58)
  if kind!='Field' and bar==7:
   # One pickup makes the rhythm-section entrance feel intentional.
   ev('drums',t+3,43,.18,48)
   ev('drums',t+3.5,41,.23,60)
 specs=[('riff',29,.22,.5 if kind=='Field' else .32,75,4500),
 ('body',29,.075 if kind=='Field' else (.105 if kind=='MidBoss' else .13),.5 if kind=='Field' else .68,130,3500),
 ('octave',30,.040 if kind=='MidBoss' else .060,.52,240,3900),
 ('bass',33,.17,.5,38,1000),('drums',0,.15,.5,45,4200),
 ('grooveBass',33,.21,.50,38,1400),('extraDrums',0,.18,.50,45,5400)]
 stems={}
 for name,program,gain,pan,lo,hi in specs:
  if not tracks[name]:continue
  a=render_track(tracks[name],program,bpm,n,name in ('drums','extraDrums')).astype(np.float64)
  a=sosfilt(butter(2,[lo,hi],btype='bandpass',fs=SR,output='sos'),np.concatenate([a,a]),axis=0)[n:]
  if name in ('grooveBass','extraDrums'):
   a[:round(32*beat*SR)]=0
   # Prevent the added voice's release from leaking across the loop into the intro.
   fade=round(.035*SR);a[-fade:]*=np.linspace(1,0,fade)[:,None]
  a[:,0]*=math.sqrt(2*(1-pan));a[:,1]*=math.sqrt(2*pan);stems[name]=a*gain
 if kind!='Field':
  # Four bars guitar, four bars with an audible drum groove, then full bass downbeat.
  drum_start=round(16*beat*SR);bass_start=round(32*beat*SR)
  for name,stem in stems.items():
   if name in ('bass','grooveBass'):stem[:bass_start]=0
   elif name in ('drums','extraDrums'):stem[:bass_start]=0
   elif name=='body':
    stem[:bass_start]*=.42
    stem[bass_start:]*=1.08 if kind=='MidBoss' else 1.16
   elif name=='octave':
    stem[:bass_start]=0
    stem[bass_start:]*=1.08 if kind=='MidBoss' else 1.16
  # A full repeated kick/snare pattern, not a handful of quiet tom taps.
  build=[]
  for bar in range(4,8):
   t=bar*4;strength=(.88,.94,1,1.04)[bar-4]
   for on,v in ((0,82),(.5,66),(2,77),(2.5,62),(2.75,68)):
    build.append((t+on,36,.15,round(v*strength)))
   for on in (1,3):build.append((t+on,38,.17,round(78*strength)))
   for j in range(8):build.append((t+j*.5,42,.065,32 if j%2==0 else 25))
  build.extend([(31,43,.2,50),(31.5,41,.25,64)])
  a=render_track(build,0,bpm,n,True).astype(np.float64)
  a=sosfilt(butter(2,[45,6000],btype='bandpass',fs=SR,output='sos'),a,axis=0)
  a[:drum_start]=0;a[bass_start:]=0
  fade=round(.018*SR);a[bass_start-fade:bass_start]*=np.linspace(1,0,fade)[:,None]
  stems['drums']+=a*.18
 music=sum(a for k,a in stems.items() if k not in ('drums','extraDrums'));drums=stems['drums']+stems.get('extraDrums',0)
 mr=float(np.sqrt(np.mean(music**2)));dr=float(np.sqrt(np.mean(drums**2)))
 target=-9 if kind=='Field' else (-6 if kind=='MidBoss' else -7)
 drums*=min(10**(target/20)*mr/max(dr,1e-12),(.65 if kind=='Field' else .85)*abs(music).max()/max(abs(drums).max(),1e-12))
 if kind!='Field':
  # Check and set the actual drum-only-entry section against its competing guitars.
  start=round(16*beat*SR);end=round(32*beat*SR)
  local_music=float(np.sqrt(np.mean(music[start:end]**2)))
  local_drums=float(np.sqrt(np.mean(drums[start:end]**2)))
  boost=10**(-4.5/20)*local_music/max(local_drums,1e-12)
  drums[start:end]*=boost
  intro_drum_db=float(20*np.log10(max(np.sqrt(np.mean(drums[start:end]**2)),1e-12)/max(local_music,1e-12)))
  assert abs(drums[:start]).max()==0
  assert abs(stems['bass'][:end]).max()==0 and abs(stems['grooveBass'][:end]).max()==0
 drum_db=float(20*np.log10(max(np.sqrt(np.mean(drums**2)),1e-12)/max(mr,1e-12)))
 a=music+drums
 # Preserve the approved dry guitar tone; very little early reflection on bosses only.
 if kind!='Field':a+=np.roll(stems['body'][:,::-1],round(.037*SR),axis=0)*.035
 a-=a.mean(axis=0);a*=min(.050/max(np.sqrt(np.mean(a*a)),1e-12),.60/max(abs(a).max(),1e-12))
 edge=round(.006*SR);anchor=(a[0]+a[-1])*.5
 for i in range(edge):
  w=(1-i/edge)**2;a[i]=a[i]*(1-w)+anchor*w;a[-1-i]=a[-1-i]*(1-w)+anchor*w
 path=OUT/f'KO_Stage2_{kind}.wav';sf.write(path,a,SR,subtype='PCM_24')
 preview=a[:40*SR].copy();preview[:round(.008*SR)]*=np.linspace(0,1,round(.008*SR))[:,None];preview[-SR:]*=np.linspace(1,0,SR)[:,None]
 sf.write(OUT/f'KO_Stage2_{kind}_Preview.wav',preview,SR,subtype='PCM_24')
 decoded,sr=sf.read(path,always_2d=True)
 report=dict(bpm=bpm,rhythm_entry_seconds=32*beat if kind!='Field' else None,drum_entry_seconds=16*beat if kind!='Field' else None,drum_entry_section_relative_db=intro_drum_db if kind!='Field' else None,intro_extra_layer_peak=float(abs(stems['grooveBass'][:round(32*beat*SR)]).max()) if kind!='Field' else 0,seconds=len(decoded)/sr,rate=sr,channels=2,peak=float(abs(decoded).max()),rms=float(np.sqrt(np.mean(decoded**2))),drum_relative_rms_db=drum_db,loop_jump=float(abs(decoded[0]-decoded[-1]).max()),finite=bool(np.isfinite(decoded).all()),clipped=int((abs(decoded)>=1).sum()),form='four-bar guitar opening / four-bar audible drum groove / full bass entry / bridge / return / climax')
 assert report['finite'] and report['clipped']==0 and report['loop_jump']<1e-6 and report['intro_extra_layer_peak']==0
 (OUT/f'{kind}_validation.json').write_text(json.dumps(report,indent=2));print(kind,json.dumps(report),flush=True)
for kind,bpm in [('Field',96),('MidBoss',100),('MainBoss',92)]:compose(kind,bpm)
