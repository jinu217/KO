Boss audio and FX validation — 2026-11-18

Branches
- dev/BossTest: already included (beea9673).
- 시스템제어및UI6: merged 8b6f25fa; AudioManager/UIAudioLibrary conflict resolved preserving existing audio calibration, mixer routing and selected clips.
- Preserved Unity 6000.3.28f1 and current dependency versions instead of the branch downgrade.

Audio
- 18 prepared boss audio files imported. Clip-driven tracks added to all 10 gameplay boss prefabs.
- 61 motion tracks, 172 cues. Existing motion-impact times take priority over effect fragments.
- Repeated spin fragments do not stack full rotation audio at every fragment.
- Dash audio stops on motion change, step end, death or disable. A looping movement clip does not restart audio every loop.
- Stage 3/5 groggy uses one clip stretched to the actual groggy duration, no repeated Stage 3 clip.
- Orbit sword: attack only. Safe field: creation only. No landing, floating/return, field sustain or generic warning audio added.
- Runtime-specific hooks: Stage2 safe field, Stage3/5 groggy, Stage5 reverse buff, orbit sword attacks. SwordPower precedes main boss 5 skill5.

Merge/asset repairs
- Removed duplicate UI sound IDs 3/7/37, retaining the effective pre-merge entries.
- Removed one obsolete volume calibration reference to a deleted clip.
- Reassigned 33 out-of-range scene file IDs and their matching references without deleting component data.
- Removed one dangling component-list reference in the old SampleScene.

Verification
- Unity CLI compile passed.
- 45 non-example scenes opened; no missing-component loading warnings after the ID repair.
- All 10 visual rigs / 133 animation clips / 4042 sampled frames passed the gallery FX evaluator and cue bounds/asset checks.
- Actual Play Mode: 61 tracks / 172 expected events / 172 events emitted through active AudioSources routed to SFX. Source stop on disable passed.
- Runtime playback test uses temporary in-memory controllers to isolate audio/FX from conditional AI transitions. It is not a full boss-battle playthrough.
- One Unity Editor SearchDatabase startup exception was separately recorded in the disposable project; gameplay exceptions were absent. Rebuilding the disposable search cache did not eliminate this editor-only startup issue.
- Retried the user's open Unity editor. Raise request timed out; subsequent AX state unavailable. Direct interactive play/listening in that open editor remains unverified.

Trailer
- Knight_Only_Trailer.mp4: 43.2 seconds, 1280x720, 30fps, H.264 + AAC.
- Actual project maps, sprite rigs, motion clips, reviewed FX, selected sound effects and existing stage 5 boss music.
- Staged boss combat/animation showcase. Not a recording of an unassisted gameplay run. Ending spoilers excluded.
- No AI-generated/interpolated animation frames.
