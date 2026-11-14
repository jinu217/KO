"""Render the already generated refinement scores concurrently, preserving their audio output."""
from pathlib import Path
import concurrent.futures,contextlib
HERE=Path(__file__).resolve().parent
ROOT=Path('C:/Users/User/.codex/visualizations/2026/10/19/01a151a7-b3fb-7f30-b065-52195249c086/KO_Audio_Rebuild')
def render_stage(stage):
 log=ROOT/f'refined_stage{stage}_render.log'
 with log.open('w',encoding='utf-8',buffering=1) as out,contextlib.redirect_stdout(out):
  sources={1:[('build_stage1_refined.py',[('MidBoss',100),('MainBoss',102)])],2:[('build_stage2_refined.py',[('MidBoss',100),('MainBoss',92)])],3:[('build_stage3_field_refined.py',[('Field',94)]),('build_stage3_mid_refined.py',[('MidBoss',92)]),('build_stage3_main_refined.py',[('MainBoss',88)])]}
  for name,cues in sources[stage]:
   p=HERE/name;s=p.read_text(encoding='utf-8-sig')
   if '\nfor kind,bpm in [' in s:s=s[:s.index('\nfor kind,bpm in [')]
   else:s=s[:s.rindex('\ncompose(')]
   g={'__file__':str(p)};exec(compile(s,str(p),'exec'),g)
   engine=(HERE/'build_scene_bgms_final.py').read_text(encoding='utf-8-sig')
   fn=engine[engine.index('def render_track('):engine.index('def make(')]
   # The renderer returns cycle two; rendering a third unused cycle cannot affect it.
   fn=fn.replace('range(3)','range(2)').replace('3*n','2*n')
   exec(compile(fn,str(p)+':two_cycles','exec'),g)
   for kind,bpm in cues:g['compose'](kind,bpm)
 return stage
if __name__=='__main__':
 with concurrent.futures.ProcessPoolExecutor(max_workers=3) as pool:
  for stage in pool.map(render_stage,[1,2,3]):print('Stage',stage,'complete',flush=True)
