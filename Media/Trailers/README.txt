Knight Only — equipment / heartbeat trailer, 2026-11-18

Video: Knight_Only_Trailer.mp4 (62.7 s, 1280 x 720, 30 fps, H.264/AAC)

Presentation
- Four player weapon categories: sword, dagger, blunt, scythe; four actual armor sets, followed by a full five-part mechanization build.
- Mechanization builds from zero through all five actual equipment parts.
- Captured gameplay HUD shows the organic/mechanical heart transformation.
- BPM rises from 91 to 205 and recovers to 145; the real screen effects and heartbeat UI are shown, with a magnified crop of that same UI.
- Heartbeat sound starts, cropped source segments, gains and pitches are recorded from the actual game AudioSources and matched in the edit.
- All showcased bosses face left. Forward movement follows their authored movement windows or stage-5 path sampler.
- Attack clips clamp at their end rather than looping back to preparation. This prevents the misleading backward reset in the first cut.
- Actual project maps, sprites, motion clips, effects, selected SFX and stage-5 boss BGM. Staged combat showcase, not an unassisted gameplay recording.

Additional verification
- Real, unchanged gameplay controllers executed all 50 basic attacks / ordinary skills across the ten bosses. Main-boss tests use phase 3. Completed 50/50 with no gameplay exception in the final run.
- Source assets and saved game data are not edited by the check. Temporary instances and cloned data are discarded.
- Actual original-editor retry succeeded: Stage3-6, main boss 3 phase-3 skill2 (four thrusts and rush), 27 captured frames and 4 hit queries; returned to idle without error.
- Live Review and Play Mode were stopped afterward; original Mob 5 scene restored without saving scene changes.
- Player capture checks verify the machine-heart layer count at every captured frame and the heart's on-screen bounds. Counts 0..5 passed.
- Final Unity compilation passed. Complete MP4 decode passed.
- Previous full audit remains valid: 45 scene loads, 133 clips / 4042 FX samples; 61 isolated audio tracks / 172 active SFX-routed events.

Tools (explicit invocation only)
- BossTrailerCapture.Run: captures source boss rigs, FX, left-facing motion and reviewed sound cues; does not re-save audio prefabs.
- PlayerTrailerCapture.Run: disposable-project Play Mode capture of appearance and actual HUD; uses the existing appearance system without changing inventory.
- BossActualPatternCheck.Run: disposable-project runtime integration check using normal ExecuteSkill paths.
- CLI output: -bossMediaOutput <folder>; default Library/BossMedia.

The video was visually checked through representative frames and contact sheets. Output/channel checks do not replace subjective listening on the user's speakers.

Trailer revision — 2026-11-18
- Title caption: 인간성과 욕망 사이, 기사의 싸움
- Player capture restores previous equipment corrections before sampling animation, then reapplies the equipment rest angle and position offsets. All captured frames assert the expected angle and configured offsets; sampled audit values are retained.
- A fifth equipment preview shows all five mechanical equipment parts, including a mechanical sword, with the real 5/5 HUD and screen FX.
- All nine boss showcases hide the player and assert that no player sprite renderer remains visible. Gameplay scenes are not saved by capture.
- Re-rendered 62.7-second movie: full decode PASS, 1881 frames. Equipment and final-video contact sheets were visually reviewed.
