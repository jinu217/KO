"""Three separately scored Stage 1 cues; no shared motif or four-chord template.
Field: A-minor riff score. Captain: D-minor battle statement. Knight: B-minor compound march.
Original composition using the existing licensed GeneralUser GS production samples.
"""
from pathlib import Path
base=Path(__file__).with_name('build_scene_bgms_final.py').read_text(encoding='utf-8-sig')
exec(compile(base[:base.index('def make(')],str(__file__)+':engine','exec'))
OUT=WORK/'refined_stage1';OUT.mkdir(exist_ok=True)

def compose(kind,bpm):
 beat=60/bpm;n=round(192*beat*SR)
 tracks={k:[] for k in ('theme','riff','bass','chord','counter','drums')}
 def ev(k,t,p,l,v):tracks[k].append((t,p,l,v))
 if kind=='Field':
  # Six 8-bar blocks: riff A / answer / ascent / stripped pursuit / A / final answer.
  roots=[33,33,36,31,29,33,32,28]
  riffs=[(45,52,45,48,45,43,45,52),(45,45,52,48,47,45,43,45),
         (48,55,48,52,48,47,48,55),(43,50,43,47,43,41,43,50),
         (41,48,41,45,41,40,41,48),(45,52,57,52,48,45,43,45),
         (44,51,44,48,44,43,44,51),(44,47,52,47,44,40,44,47)]
  for bar in range(48):
   ci=bar%8;t=bar*4;block=bar//8;root=roots[ci]
   for j,key in enumerate(riffs[ci]):
    if block==3 and j%2:continue
    ev('riff',t+j*.5,key,.34,60 if j in (0,3,6) else 46)
   for on in (0,2):ev('bass',t+on,root,1.65,54)
   if bar%8==6:
    ev('counter',t+2,root+19,.75,39)
    ev('counter',t+3,root+24,.6,35)
   if block in (1,4) and bar%2:
    # Slightly longer answers on alternate bars, keeping the approved eighth-note tread.
    tracks['riff'][-1]=(tracks['riff'][-1][0],tracks['riff'][-1][1],.52,tracks['riff'][-1][3])
   if block in (1,2,4,5) and bar%2==0:
    for key in (root+19,root+27):ev('chord',t,key,3.4,38)
   # Sparse answering call, not the previous flowing minor-scale melody.
   if block in (2,5) and ci in (1,5):
    for on,key,l in ((0,64,1.3),(1.5,60,.8),(3,59,.75)):ev('theme',t+on,key,l,50)
   for on,key,v in ((0,36,68),(1.5,36,43),(2,41,53),(3.5,36,40)):ev('drums',t+on,key,.20,v)
  specs=[('theme',42,.12,.5,160,5000),('riff',42,.17,.46,130,4100),('bass',43,.12,.5,42,950),('chord',49,.026,.55,300,4300),('counter',41,.04,.5,180,4800),('drums',0,.14,.5,45,3800)]
 elif kind=='MidBoss':
  # A boss-room identity starts on the first downbeat: a held fifth and answered blows.
  roots=[38,38,34,31,38,39,33,33]
  statements=[(57,50,53,52),(57,53,50,45),(58,53,50,46),(55,50,46,43),
              (62,57,53,50),(58,51,55,53),(57,52,49,45),(52,49,45,50)]
  for pair in range(24):
   ci=pair%8;t=pair*8;block=pair//4;root=roots[ci]
   for on,key,l in zip((0,1.5,4,6),(statements[ci]),(1.2,2.1,1.6,1.6)):
    ev('theme',t+on,key,l,64 if on==0 else 56)
    if block!=3 and on in (0,4):ev('counter',t+on,key-12,l,43)
   if block in (1,2,4,5) and ci%2:
    ev('riff',t+6.75,root+19,.32,41)
    ev('riff',t+7.5,root+12,.32,38)
   for on in (0,1.5,3,4,5.5,7):ev('riff',t+on,root+19,.48,53 if on in (0,4) else 43)
   for on in (0,4):
    ev('bass',t+on,root,3.4,55)
    third=4 if ci in (6,7) else 3
    for key in (root+24,root+24+third,root+31):ev('chord',t+on,key,3.2,39)
   for bar in (0,4):
    for on,key,v in ((0,36,77),(1,41,51),(2,36,63),(3,43,48)):ev('drums',t+bar+on,key,.22,v)
   if ci==7:
    for on,key in ((6,45),(7,41)):ev('drums',t+on,key,.25,52)
  specs=[('theme',48,.18,.5,140,5400),('riff',42,.095,.46,170,3300),('bass',43,.13,.5,40,950),('chord',49,.030,.56,300,4200),('counter',60,.045,.50,110,2400),('drums',0,.16,.5,42,3400)]
 else:
  # Compound march: long proclamations and rolling low strings, no borrowed title hook.
  roots=[35,31,28,30,35,26,31,30]
  proclamations=[(66,62,59),(67,62,59),(64,59,55),(66,61,58),
                 (71,69,66),(66,62,57),(67,66,62),(66,61,59)]
  for pair in range(32):
   ci=pair%8;t=pair*6;block=pair//4;root=roots[ci]
   for on,key,l in zip((0,2.25,4.5),proclamations[ci],(1.95,1.9,1.25)):
    ev('theme',t+on,key,l,61 if on==0 else 54)
    if block not in (0,4) and on in (0,4.5):ev('counter',t+on,key-12,l,43)
   if block in (2,3,6,7) and ci in (1,5):
    # A held low declaration contrasts with the rolling strings.
    ev('counter',t+2.25,root+19,2.9,36)
   for j in range(12):
    if block==4 and j%2:continue
    ev('riff',t+j*.5,root+19+(12 if block in (3,7) and j in (5,11) else 0),.33,50 if j%3==0 else 39)
   third=4 if ci in (3,7) else 3
   for on in (0,3):ev('bass',t+on,root,2.65,53)
   for key in (root+24,root+24+third,root+31):ev('chord',t,key,5.6,40 if block!=4 else 32)
   for on,key,v in ((0,36,77),(1.5,41,51),(3,36,68),(4.5,43,48)):ev('drums',t+on,key,.25,v)
  specs=[('theme',48,.19,.5,180,5900),('riff',41,.075,.45,220,4400),('bass',43,.12,.5,40,1000),('chord',49,.034,.56,330,4700),('counter',60,.055,.5,140,2900),('drums',0,.17,.5,42,3600)]
 stems={}
 for name,program,gain,pan,lo,hi in specs:
  if not tracks[name]:continue
  a=render_track(tracks[name],program,bpm,n,name=='drums').astype(np.float64)
  a=sosfilt(butter(2,[lo,hi],btype='bandpass',fs=SR,output='sos'),np.concatenate([a,a]),axis=0)[n:]
  a[:,0]*=math.sqrt(2*(1-pan));a[:,1]*=math.sqrt(2*pan);stems[name]=a*gain
 music=sum(a for k,a in stems.items() if k!='drums');drums=stems['drums']
 mr=float(np.sqrt(np.mean(music**2)));dr=float(np.sqrt(np.mean(drums**2)))
 # Audible combat percussion, with an explicit ceiling against overpowering the theme.
 drums*=min(10**(-11/20)*mr/max(dr,1e-12),.60*abs(music).max()/max(abs(drums).max(),1e-12))
 percussion_db=float(20*np.log10(max(np.sqrt(np.mean(drums**2)),1e-12)/max(mr,1e-12)))
 room=music+drums
 for sec,gain in ((.059,.033),(.119,.023)):room+=np.roll(music[:,::-1],round(sec*SR),axis=0)*gain
 room-=room.mean(axis=0);room*=min(.050/max(np.sqrt(np.mean(room**2)),1e-12),.55/max(abs(room).max(),1e-12))
 edge=round(.006*SR);anchor=(room[0]+room[-1])*.5
 for i in range(edge):
  w=(1-i/edge)**2;room[i]=room[i]*(1-w)+anchor*w;room[-1-i]=room[-1-i]*(1-w)+anchor*w
 path=OUT/f'KO_Stage1_{kind}.wav';sf.write(path,room,SR,subtype='PCM_24')
 preview=room[:40*SR].copy();preview[:2400]*=np.linspace(0,1,2400)[:,None];preview[-SR:]*=np.linspace(1,0,SR)[:,None]
 sf.write(OUT/f'KO_Stage1_{kind}_Preview.wav',preview,SR,subtype='PCM_24')
 a,sr=sf.read(path,always_2d=True)
 report=dict(bpm=bpm,seconds=len(a)/sr,rate=sr,channels=2,peak=float(abs(a).max()),rms=float(np.sqrt(np.mean(a*a))),percussion_relative_rms_db=percussion_db,loop_jump=float(abs(a[0]-a[-1]).max()),finite=bool(np.isfinite(a).all()),clipped=int((abs(a)>=1).sum()))
 assert report['finite'] and report['clipped']==0 and report['loop_jump']<1e-6 and percussion_db<=-10.99
 (OUT/f'{kind}_validation.json').write_text(json.dumps(report,indent=2));print(kind,json.dumps(report),flush=True)
for kind,bpm in [('Field',102),('MidBoss',100),('MainBoss',102)]:compose(kind,bpm)
