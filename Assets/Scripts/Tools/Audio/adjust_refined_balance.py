"""Current balance changes apply to Stage 3 only; safe on repeated renders."""
from pathlib import Path
HERE=Path(__file__).resolve().parent

def apply():
 for name in ('build_stage3_mid_refined.py','build_stage3_main_refined.py'):
  p=HERE/name;s=p.read_text(encoding='utf-8-sig')
  if '# MIX_BALANCE_MINUS_1_5_DB' not in s:
   s=s.replace(' a=music+drums;',' # MIX_BALANCE_MINUS_1_5_DB\n drums*=10**(-1.5/20)\n a=music+drums;',1)
  if '# SOFTEN_BOSS_DRUMS' not in s:
   s=s.replace(' a=music+drums;',' # SOFTEN_BOSS_DRUMS\n from soften_boss_drums import soften_boss_drums\n drums=soften_boss_drums(drums,SR)\n a=music+drums;',1)
  p.write_text(s,encoding='utf-8')
 p=HERE/'build_stage3_field_refined.py';s=p.read_text(encoding='utf-8-sig')
 if '# POINTS_PLUS_1_5_DB' not in s:
  marker=" stems['pianoPoint']*=point_scale;stems['stringPoint']*=point_scale"
  s=s.replace(marker," # POINTS_PLUS_1_5_DB\n point_scale*=10**(1.5/20)\n"+marker)
  p.write_text(s,encoding='utf-8')
 for name in ('build_stage3_field_refined.py','build_stage3_mid_refined.py','build_stage3_main_refined.py'):
  p=HERE/name;s=p.read_text(encoding='utf-8-sig')
  if '# STAGE3_DRUMS_EXTRA_MINUS_3_DB' not in s:
   s=s.replace(' a=music+drums;',' # STAGE3_DRUMS_EXTRA_MINUS_3_DB\n drums*=10**(-3/20)\n a=music+drums;',1)
   p.write_text(s,encoding='utf-8')
 p=HERE/'build_stage3_field_refined.py';s=p.read_text(encoding='utf-8-sig')
 if '# FIELD_DRUMS_ADDITIONAL_MINUS_3_DB' not in s:
  s=s.replace(' a=music+drums;',' # FIELD_DRUMS_ADDITIONAL_MINUS_3_DB\n drums*=10**(-3/20)\n a=music+drums;',1)
  p.write_text(s,encoding='utf-8')
if __name__=='__main__':apply()
