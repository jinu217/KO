"""Render two original KO scene cues using the existing licensed GeneralUser samples."""
from pathlib import Path
base=Path(__file__).with_name('build_tutorial_bgm.py').read_text(encoding='utf-8-sig')
header=base[:base.index('# Three voices')]
tail=base[base.index('# A short diffuse room'):]
arrangements={
'Tutorial':r'''
# D minor: a four-note bowed motif, a shared 3+1 pulse, restrained low register.
roots=[38,34,31,33]
chords=[(50,53,57),(46,50,53),(43,46,50),(45,49,52)]
melodies=[(57,62,65,64,62,57),(58,62,65,62,58,53),
          (58,62,65,62,58,55),(57,61,64,62,61,57)]
for phrase in range(12):
 ci=phrase%4;start=phrase*8;section=phrase//4
 strength=.85 if section==2 else 1
 # Same onset grid in the melody and plucked support. All accompaniment stays below lead.
 for i,beat in enumerate((0,1.5,3,4,5.5,7)):
  key=melodies[ci][i]
  length=1.2 if i%3!=2 else .75
  add(42,key,start+beat,length,.11*strength,55 if i%3==0 else 49,.5)
  add(24,chords[ci][0 if i%3==0 else 2],start+beat,.4,.055*strength,46,.46)
 for beat in (0,4):
  add(43,roots[ci],start+beat,3.5,.095*strength,49,.5)
  add(45,roots[ci]+12,start+beat,.5,.035*strength,47,.54)
 for j,key in enumerate(chords[ci]):
  add(49,key,start,7.5,.024,40,.35+j*.15)
 # The middle third changes voicing, keeping the recognizable motif.
 if section==1:
  add(43,roots[ci]+12,start+4,3,.025,42,.5)
''',
'Town':r'''
# C minor, Ab, Eb, G minor: a sheltered cadence within the same dark palette.
roots=[36,32,39,31]
chords=[(48,51,55),(44,48,51),(46,51,55),(43,46,50)]
melodies=[(63,62,60,55),(60,58,56,55),(58,55,63,62),(58,57,55,58)]
for phrase in range(12):
 ci=phrase%4;start=phrase*8;section=phrase//4
 # A spacious falling answer rather than the tutorial's insistent short figure.
 for i,(beat,length) in enumerate(((0,1.7),(2,1.7),(4,2.7),(7,.75))):
  key=melodies[ci][i]
  add(24,key,start+beat,length,.19,58 if i in (0,2) else 52,.5)
  # Quiet lower notes on the same attacks give the guitar one coherent harmonic body.
  add(24,chords[ci][0],start+beat,length,.055,41,.47)
  if i in (0,2):add(24,chords[ci][2],start+beat,length,.038,38,.53)
 for beat in (0,4):
  add(43,roots[ci],start+beat,3.7,.075,44,.5)
 for j,key in enumerate(chords[ci]):
  add(49,key,start,7.5,.027,40,.36+j*.14)
 # Middle passage doubles only the held melody, never an independent counterline.
 if section==1:add(42,melodies[ci][2],start+4,2.5,.025,41,.5)
'''}
for scene,arrangement in arrangements.items():
 bpm=76 if scene=='Tutorial' else 64
 head=header.replace("tutorial_cohesive",'scene_'+scene.lower()).replace('BPM=72',f'BPM={bpm}')
 end=tail.replace('KO_Tutorial_QuietResolve',f'KO_{scene}_BGM').replace('KO_Tutorial_Preview',f'KO_{scene}_Preview')
 exec(compile(head+arrangement+end,str(__file__)+':'+scene,'exec'),{})
