"""Stage 3 original industrial combat suite: plate walls, pipes, increasing mechanization.
A dry synth-bass mechanism, cut guitar slabs and grounded drums. No Stage 1/2 motif reuse.
Bosses: guitar mechanism / drum entry / bass engine and full-band entry.
"""
from pathlib import Path
base=Path(__file__).with_name('build_scene_bgms_final.py').read_text(encoding='utf-8-sig')
exec(compile(base[:base.index('def make(')],str(__file__)+':engine','exec'))
OUT=WORK/'stage3_industrial';OUT.mkdir(exist_ok=True)

def compose(kind,bpm):
 beat=60/bpm;n=round(192*beat*SR)
 tracks={k:[] for k in ('machine','guitar','slab','bass','drums')}
 def ev(k,t,key,l,v):tracks[k].append((t,key,l,v))
 if kind=='Field':
  # Fixed E pedal, rhythmic motor and isolated upper replies, no descending chord loop.
  riffs=[[(0,40,.3),(.75,40,.22),(1.5,47,.28),(2,40,.4),(3.25,43,.33)],
   [(0,40,.36),(1,40,.24),(1.75,46,.28),(2.5,47,.35),(3.5,40,.25)],
   [(0,40,.6),(1.5,43,.38),(2.5,47,.3),(3.25,50,.4)],
   [(0,40,1.1),(2,47,.8)]]
  order=([0,1,0,2,1,0,2,1]*3+[3,3,0,1,3,3,2,1]+[0,1,2,1,0,2,0,1]*2)
 elif kind=='MidBoss':
  # B-pedal gate-and-release: heavy opening slabs, short response bursts.
  riffs=[[(0,35,.80),(1.5,42,.40),(2.5,35,.25),(3,35,.55)],
   [(0,35,.28),(.5,35,.25),(1.5,38,.45),(2.5,42,.35),(3.25,35,.48)],
   [(0,35,.6),(1.25,41,.28),(2,42,.5),(3.25,47,.45)],
   [(0,35,1.5),(2.5,42,1.0)]]
  order=([0,1,0,2,0,1,2,1]*3+[3,3,0,2,3,3,1,2]+[0,1,2,1,0,2,0,1]*2)
 else:
  # A-pedal overload: open fifths widen upward; no gradual plunge into lower roots.
  riffs=[[(0,33,.85),(1.5,40,.72),(3,45,.78)],
   [(0,33,.55),(.75,33,.35),(1.75,43,.65),(3,40,.72)],
   [(0,33,.90),(1.5,40,.60),(2.5,45,.55),(3.25,48,.55)],
   [(0,33,1.8),(2.5,45,1.15)]]
  order=([0,1,0,2,0,1,2,1]*3+[3,3,0,1,3,3,2,1]+[0,1,2,1,0,2,0,1]*2)
 for bar,pi in enumerate(order):
  t=bar*4;pattern=riffs[pi];section=bar//8;bridge=section==3
  root=40 if kind=='Field' else (35 if kind=='MidBoss' else 33)
  boss=kind!='Field';full=not boss or bar>=8;drum_active=not boss or bar>=4
  for j,(on,key,l) in enumerate(pattern):
   ev('guitar',t+on,key,l,77 if j==0 else 62)
   # Slabs follow accented attacks rather than a separate lead melody.
   if j==0 or (kind=='MainBoss' and not bridge):
    ev('slab',t+on+.012,key+7,l*.96,52 if j==0 else 42)
  if full:
   # The motor sits in the low register; never a bright dance-music arpeggio.
   grid=(0,.5,1,1.5,2,2.5,3,3.5) if kind=='Field' else (0,.5,1.5,2,2.5,3.25)
   for j,on in enumerate(grid):
    if bridge and j%2:continue
    ev('machine',t+on,root,.23 if kind!='MainBoss' else .32,61 if j%3==0 else 49)
   for on in (0,2):ev('bass',t+on,root-12 if root>=36 else root,1.45,53)
   if kind=='MainBoss' and section in (1,2,4,5):
    ev('slab',t,root+19,1.55,44)
  if drum_active:
   for on,key,v in [(0,36,78),(.75,36,50),(1,38,66),(2,36,70),(2.5,36,54),(3,38,65)]:
    if bridge and on in (.75,2.5):continue
    ev('drums',t+on,key,.17,v)
   for j in range(8):ev('drums',t+j*.5,42,.06,30 if j%2==0 else 23)
   if bar%8==7:ev('drums',t+3.5,41,.23,52)
 specs=[('guitar',29,.15 if kind=='Field' else .19,.37,85,3800),
 ('slab',30,.065 if kind=='Field' else (.085 if kind=='MidBoss' else .11),.65,180,3600),
 ('machine',38,.13 if kind=='Field' else .16,.5,38,1250),
 ('bass',33,.10,.5,38,700),('drums',0,.17,.5,45,5100)]
 stems={}
 for name,program,gain,pan,lo,hi in specs:
  a=render_track(tracks[name],program,bpm,n,name=='drums').astype(np.float64)
  a=sosfilt(butter(2,[lo,hi],btype='bandpass',fs=SR,output='sos'),np.concatenate([a,a]),axis=0)[n:]
  if kind!='Field' and name=='drums':a[:round(16*beat*SR)]=0
  if kind!='Field' and name in ('machine','bass'):a[:round(32*beat*SR)]=0
  if kind!='Field' and name=='slab':a[:round(32*beat*SR)]*=.45
  a[:,0]*=math.sqrt(2*(1-pan));a[:,1]*=math.sqrt(2*pan);stems[name]=a*gain
 music=sum(a for k,a in stems.items() if k!='drums');drums=stems['drums']
 mr=float(np.sqrt(np.mean(music**2)));dr=float(np.sqrt(np.mean(drums**2)))
 drums*=min(10**(-7/20)*mr/max(dr,1e-12),.85*abs(music).max()/max(abs(drums).max(),1e-12))
 if kind!='Field':
  start=round(16*beat*SR);end=round(32*beat*SR)
  drums[start:end]*=10**(-4.5/20)*np.sqrt(np.mean(music[start:end]**2))/max(np.sqrt(np.mean(drums[start:end]**2)),1e-12)
  assert abs(drums[:start]).max()==0 and abs(stems['machine'][:end]).max()==0
 # Predominantly dry close-miked sound, tiny mechanical room on guitar slabs.
 a=music+drums+np.roll(stems['slab'][:,::-1],round(.029*SR),axis=0)*.035
 a-=a.mean(axis=0);a*=min(.055/max(np.sqrt(np.mean(a*a)),1e-12),.58/max(abs(a).max(),1e-12))
 edge=round(.006*SR);anchor=(a[0]+a[-1])*.5
 for i in range(edge):
  w=(1-i/edge)**2;a[i]=a[i]*(1-w)+anchor*w;a[-1-i]=a[-1-i]*(1-w)+anchor*w
 path=OUT/f'KO_Stage3_{kind}.wav';sf.write(path,a,SR,subtype='PCM_24')
 preview=a[:40*SR].copy();preview[:2400]*=np.linspace(0,1,2400)[:,None];preview[-SR:]*=np.linspace(1,0,SR)[:,None]
 sf.write(OUT/f'KO_Stage3_{kind}_Preview.wav',preview,SR,subtype='PCM_24')
 a,sr=sf.read(path,always_2d=True)
 report=dict(bpm=bpm,seconds=len(a)/sr,rate=sr,channels=2,drum_entry_seconds=16*beat if kind!='Field' else 0,bass_entry_seconds=32*beat if kind!='Field' else 0,peak=float(abs(a).max()),rms=float(np.sqrt(np.mean(a*a))),loop_jump=float(abs(a[0]-a[-1]).max()),finite=bool(np.isfinite(a).all()),clipped=int((abs(a)>=1).sum()))
 assert report['finite'] and report['clipped']==0 and report['loop_jump']<1e-6
 (OUT/f'{kind}_validation.json').write_text(json.dumps(report,indent=2));print(kind,json.dumps(report),flush=True)
for kind,bpm in [('Field',106),('MidBoss',104),('MainBoss',98)]:compose(kind,bpm)
