"""Current Stage 3 render: regular 4/4 field; all cues without sword samples."""
from pathlib import Path
import runpy
for filename in ('build_stage3_dark.py','build_stage3_alternative.py'):
 runpy.run_path(str(Path(__file__).with_name(filename)),run_name='__main__')
