Knight Only — trailer revision, 2026-11-18

Video: Knight_Only_Trailer.mp4 (49.5 seconds, 1280 x 720, 30 fps, H.264/AAC)
Caption: 인간성과 욕망 사이, 기사의 싸움

- Equipment flow: sword, dagger, blunt, scythe. The scythe build wears all five mechanical equipment parts, including a mechanical scythe. No separate mechanization build or progression segment remains.
- BPM explanation lasts 3.5 seconds. The captured gameplay heart UI visibly beats while BPM increases from 105 to 190; the short caption explains that the heart beats faster as BPM rises. Heartbeat sound events use the captured game AudioSource timings.
- Equipment capture restores prior offsets before animation sampling and reapplies the real weapon rest angles and configured equipment offsets afterward. Assertions run on every captured frame; equipment-pose-audit.tsv stores representative samples.
- Nine boss showcases hide the player. Bosses face left, keep authored forward movement, and clamp clips at their end without looping back to preparation.
- Actual project maps, sprites, clips, selected SFX and stage-5 boss music. These are staged showcases, not an unassisted gameplay recording.

Validation
- Player capture PASS; weapon angles and equipment offsets verified, scythe build has five mechanical parts.
- Full video decode PASS: 1485 frames / 49.5 seconds. Representative final frames and equipment contact sheets visually reviewed.
- Existing runtime integration results remain in Validation: 50/50 ordinary boss attacks/skills; the original editor retry and earlier scene/FX audits are documented there. Those checks are separate from this video edit.
- Captures use a disposable Unity project. Gameplay scenes, inventory and save files are not saved or modified by capture.
- All editor tools are explicitly invoked, with no automatic startup execution.

Main boss 3 skill2 now uses the revised drawn-back thrust, forward-leaning rush and whole-body landing. Its runtime and trailer movement share the same eased travel profile. Targeted actual-controller checks passed 2/2; see Documentation/Validation/MainBoss3Skill2_20261118. The complete updated movie decoded successfully (1485 frames).
