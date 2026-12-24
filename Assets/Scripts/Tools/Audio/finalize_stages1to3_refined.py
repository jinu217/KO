"""Validate, archive manifests, copy nine refined cues, and build three audition reels."""
from pathlib import Path
import sys,json,hashlib,shutil
ROOT=Path('C:/Users/User/.codex/visualizations/2026/10/19/01a151a7-b3fb-7f30-b065-52195249c086')
sys.path.insert(0,str(ROOT/'audio_dependencies'))
import numpy as np
import soundfile as sf
WORK=ROOT/'KO_Audio_Rebuild';OUT=WORK/'refined_review';OUT.mkdir(exist_ok=True)
expected={1:{'Field':102,'MidBoss':100,'MainBoss':102},2:{'Field':96,'MidBoss':100,'MainBoss':92},3:{'Field':94,'MidBoss':92,'MainBoss':88}}
before=json.loads((WORK/'refined_previous/manifest.json').read_text())
records=[];md=['# 1~3스테이지 수정본 미리듣기','', '템포와 기존 스타일은 유지하고, 응답·전환·고조를 곡별로 다르게 정리했습니다. 직접 청취 검수가 아니라 악보·파일·수치 검사입니다.','']
for stage in (1,2,3):
 folder=WORK/f'refined_stage{stage}';parts=[]
 md+= [f'## {stage}스테이지','', '| 구분 | BPM | 전체 음원 | 40초 미리듣기 |','|---|---:|---|---|']
 for kind,label in [('Field','일반'),('MidBoss','중간보스'),('MainBoss','메인보스')]:
  name=f'KO_Stage{stage}_{kind}.wav';src=folder/name;dest=Path('C:/Unity/KO/Assets/Audio/BGM')/name
  report=json.loads((folder/f'{kind}_validation.json').read_text())
  a,rate=sf.read(src,always_2d=True)
  assert report['bpm']==expected[stage][kind] and report['finite'] and rate==48000 and a.shape[1]==2
  assert report.get('clipped',report.get('clipped_samples',0))==0 and report['loop_jump']<1e-6
  assert np.isfinite(a).all() and abs(a).max()<1
  if stage==3:assert report['sword_sample_used']==False
  if stage==3 and kind=='Field':assert report['time_signature']=='6/8' and report['subdivision'].startswith('sixteenth')
  if stage==2 and kind!='Field':assert report['drum_entry_seconds']<report['rhythm_entry_seconds'] and report['intro_extra_layer_peak']==0
  old=before[name];assert hashlib.sha256(src.read_bytes()).hexdigest()!=old['before_sha256']
  meta=dest.with_name(dest.name+'.meta')
  if old['meta_exists']:assert meta.read_text(encoding='utf-8-sig')==old['meta']
  shutil.copy2(src,dest)
  assert hashlib.sha256(src.read_bytes()).digest()==hashlib.sha256(dest.read_bytes()).digest()
  records.append({'stage':stage,'kind':kind,**report})
  preview=folder/f'KO_Stage{stage}_{kind}_Preview.wav'
  md.append(f'| {label} | {report["bpm"]} | [전체 음원]({src.as_posix()}) | [미리듣기]({preview.as_posix()}) |')
  start=0 if kind=='Field' else 8;end=18 if kind=='Field' else 28
  piece=a[start*rate:end*rate].copy();fade=round(.03*rate);tail=round(.22*rate)
  piece[:fade]*=np.linspace(0,1,fade)[:,None];piece[-tail:]*=np.linspace(1,0,tail)[:,None]
  if parts:parts.append(np.zeros((rate,2)))
  parts.append(piece)
 reel=np.concatenate(parts);sf.write(OUT/f'Stage{stage}_Comparison.wav',reel,48000,subtype='PCM_24')
 md+=['',f'[구간 비교 듣기]({(OUT/f"Stage{stage}_Comparison.wav").as_posix()}) — 0~18초 일반 / 19~39초 중간보스 / 40~60초 메인보스','']
(OUT/'검토용_미리듣기.md').write_text('\n'.join(md),encoding='utf-8')
(OUT/'validation.json').write_text(json.dumps(records,ensure_ascii=False,indent=2),encoding='utf-8')
print('Nine cues validated, project copies verified, metadata preserved, three comparison reels exported')
