"""Refine approved Stage 1-3 scores without changing their core identities or tempos.
Renders nine cues from reproducible derived scores. No sword sources are added.
"""
from pathlib import Path
import runpy
HERE=Path(__file__).resolve().parent

def write(name,source):
 p=HERE/name;p.write_text(source,encoding='utf-8');return p
jobs=[]
# Stage 1: human, bowed phrasing; distinct answers rather than another constant pad.
s=(HERE/'build_stage1_rescored.py').read_text(encoding='utf-8-sig')
s=s.replace("OUT=WORK/'stage1_rescored'","OUT=WORK/'refined_stage1'")
s=s.replace("   for on in (0,2):ev('bass',t+on,root,1.65,54)","""   for on in (0,2):ev('bass',t+on,root,1.65,54)
   if bar%8==6:
    ev('counter',t+2,root+19,.75,39)
    ev('counter',t+3,root+24,.6,35)
   if block in (1,4) and bar%2:
    # Slightly longer answers on alternate bars, keeping the approved eighth-note tread.
    tracks['riff'][-1]=(tracks['riff'][-1][0],tracks['riff'][-1][1],.52,tracks['riff'][-1][3])""")
s=s.replace("    if block!=3:ev('counter',t+on,key-12,l,46)","""    if block!=3 and on in (0,4):ev('counter',t+on,key-12,l,43)
   if block in (1,2,4,5) and ci%2:
    ev('riff',t+6.75,root+19,.32,41)
    ev('riff',t+7.5,root+12,.32,38)""")
s=s.replace("    if block not in (0,4):ev('counter',t+on,key-12,l,45)","""    if block not in (0,4) and on in (0,4.5):ev('counter',t+on,key-12,l,43)
   if block in (2,3,6,7) and ci in (1,5):
    # A held low declaration contrasts with the rolling strings.
    ev('counter',t+2.25,root+19,2.9,36)""")
s=s.replace('.047/max(np.sqrt(np.mean(room**2))', '.050/max(np.sqrt(np.mean(room**2))')
jobs.append(write('build_stage1_refined.py',s))
# Stage 2: preserve the approved riffs, but give each cue its own transition grammar.
s=(HERE/'build_stage2_guitar_suite.py').read_text(encoding='utf-8-sig')
s=s.replace("OUT=WORK/'stage2_boss_clear_entries'","OUT=WORK/'refined_stage2'")
s=s.replace(' for bar,pi in enumerate(order):',""" if kind=='MidBoss':
  patterns.append([(0,37,.55),(1,37,.24),(1.75,44,.65),(3,40,.42),(3.5,37,.25)])
  for index in (10,18,34,42):order[index]=5
 elif kind=='MainBoss':
  patterns.append([(0,38,.55),(1,38,.28),(1.75,45,.72),(3,48,.68)])
  for index in (10,18,34,42):order[index]=6
 for bar,pi in enumerate(order):""")
s=s.replace("    if j==0 or (bar%4==3 and j==len(pattern)-1):ev('body',t+on+.012,key+7,length*.95,52)","""    if j==0 or (bar%4==3 and j==len(pattern)-1):ev('body',t+on+.012,key+7,length*.95,52)
    if section in (1,2,4,5) and bar%8==6 and j==len(pattern)-1:
     # Small guitar harmonic answer stays inside the approved guitar palette.
     ev('octave',t+on+.018,key+7,length*.80,31)""")
s=s.replace("   if kind=='MainBoss' and bar%2:","""   if kind=='MidBoss' and bar%4==3:
    ev('grooveBass',t+3.75,37-12,.13,46)
    ev('extraDrums',t+3.75,36,.12,37)
   if kind=='MainBoss' and bar%2:""")
s=s.replace('.055/max(np.sqrt(np.mean(a*a))', '.050/max(np.sqrt(np.mean(a*a))')
jobs.append(write('build_stage2_refined.py',s))
# Stage 3 field: approved subdivided 6/8 and blended points, with a restrained phrase arc.
s=(HERE/'build_stage3_field_blended.py').read_text(encoding='utf-8-sig')
s=s.replace("OUT=WORK/'stage3_field_blended'","OUT=WORK/'refined_stage3'")
s=s.replace("55 if accent else (41 if cell in (3,9) else 32)","(53 if block%2==0 else 56) if accent else (39 if cell in (3,9) else 30)")
s=s.replace("ev('organ',t,root+19,meter*3.7,29)","ev('organ',t,root+19,meter*3.7,24 if block in (0,3) else 29)")
s=s.replace('.055/max(np.sqrt(np.mean(a*a))', '.050/max(np.sqrt(np.mean(a*a))')
jobs.append(write('build_stage3_field_refined.py',s))
# Stage 3 captain: short/long articulations and a held boundary response, no new melody layer.
s=(HERE/'build_stage3_dark.py').read_text(encoding='utf-8-sig')
s=s.replace("OUT=WORK/'stage3_no_blades'","OUT=WORK/'refined_stage3'")
s=s.replace("ev('signal',t+on,key,l,62 if on==0 else 50)","ev('signal',t+on,key,l*(1.15 if bar%2 else .85),59 if on==0 else 46)")
s=s.replace("ev('organ',t,root+19,meter*3.7,29)","ev('organ',t,root+19,meter*3.7,25)")
s=s.replace(" specs=[('signal',38", """  if kind=='MidBoss' and bar%8==6:
   ev('organ',t+2,root+12,2.5,30)
 specs=[('signal',38""")
s=s[:s.index('for kind,bpm in [')]+"compose('MidBoss',92)\n"
s=s.replace('.055/max(np.sqrt(np.mean(a*a))', '.050/max(np.sqrt(np.mean(a*a))')
jobs.append(write('build_stage3_mid_refined.py',s))
# Stage 3 knight: organ statement, answer, near-silence, then broad return.
s=(HERE/'build_stage3_alternative.py').read_text(encoding='utf-8-sig')
s=s.replace("OUT=WORK/'stage3_no_blades'","OUT=WORK/'refined_stage3'")
s=s.replace("seq=(root+24,root+31) if bar%2==0 else (root+27,root+24)","""if bar%8<4:
    seq=(root+24,root+31) if bar%2==0 else (root+27,root+24)
   else:
    seq=(root+31,root+36) if bar%2==0 else (root+27,root+31)""")
s=s.replace("if block in (1,2,4,5):ev('organ',t+on,key+7,1.75,34)","if block in (2,5) and on==0:ev('organ',t+on,key+7,2.65,30)")
s=s.replace("for on in (0,1.5,3):ev('signal',t+on,root+19,.6,46)","for on in (0,1.5,3):ev('signal',t+on,root+19,.6,39 if reduced else 46)")
s=s.replace('.055/max(np.sqrt(np.mean(a*a))', '.050/max(np.sqrt(np.mean(a*a))')
jobs.append(write('build_stage3_main_refined.py',s))
from adjust_refined_balance import apply
apply()
for p in jobs:
 print('RENDER',p.name,flush=True)
 runpy.run_path(str(p),run_name='__main__')
