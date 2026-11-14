from pathlib import Path
p=Path(__file__).with_name('build_stage3_field_refined.py');s=p.read_text(encoding='utf-8-sig');s=s[:s.rindex('\ncompose(')];g={'__file__':str(p)};exec(compile(s,str(p),'exec'),g)
e=Path(__file__).with_name('build_scene_bgms_final.py').read_text(encoding='utf-8-sig');fn=e[e.index('def render_track('):e.index('def make(')].replace('range(3)','range(2)').replace('3*n','2*n');exec(fn,g)
g['compose']('Field',94)
