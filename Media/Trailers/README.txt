Knight Only — trailer revision, 2026-11-18

Video: Knight_Only_Trailer.mp4 (51 seconds, 1280 x 720, 30 fps, H.264/AAC)
Main caption: 인간성과 욕망 사이, 기사의 싸움

- Equipment flow: sword, dagger, blunt, scythe. The scythe build wears the four 4기사의 욕망 armour parts with 제로 커터 기계낫. Its caption is 기사 장비 장착.
- No separate mechanization progression or build segment.
- The five-second BPM scene first shows a fast heartbeat, then the original meditation start, loop, and end animations. Caption: bpm을 조절하며 전투하기. No numeric BPM overlay.
- BPM recovery uses actual PlayerStatus decay, delay/ramp and meditation processing; the heartbeat UI and heartbeat audio react to those game values. During the scene BPM falls from about 190 to below 168. No new meditation sound is added.
- Equipment capture uses restore -> authored animation -> equipment rest angle/position offsets. Assertions check all captured frames. Equipment selection and representative pose values are retained in Validation.
- All nine boss showcases hide the player, face left, and preserve authored forward travel. Main boss 3 skill2 includes the reviewed deeper thrust, forward-leaning rush and smooth landing. The trailer uses the same eased travel profile as runtime.
- Actual project maps, art, motion clips, selected effects/sounds and stage-5 boss music. Staged showcases, not an unassisted gameplay recording.

Validation
- Player capture PASS, exact requested scythe and armour set confirmed.
- Main boss 3 skill2 end pose matches Idle start across all 17 animated bones: zero position, rotation and scale difference. See Documentation/Validation/MainBoss3Skill2_20261118/end-transition.txt. Its targeted actual-controller skill2/skill3 checks previously passed 2/2 and are retained there.
- Complete movie decode PASS: 1530 frames / 51 seconds. Final equipment, meditation, heartbeat and boss frames visually inspected.
- Tools run only on explicit invocation in a disposable Unity project. Capture does not save gameplay scenes, inventory or save data.

Main boss 3 rush follow-up: the sword arm now reaches near full extension from the first moving frame, maintaining the prior player-height blade line. Body/leg pose and timing remain unchanged. Full-arm sampling, actual hit checks and idle return passed; GIF and trailer updated.

Main boss 3 push-off follow-up: deeper stance compression, planted toe with heel lift and knee extension, then release at the dash boundary. The pelvis leans slightly forward with the torso. Arm reach, attack timing and actual hit checks remain valid; GIF and trailer updated.

Main boss 3 thrust follow-up: Sting extends 25% farther in length, with the real forward collision tip aligned to it. The empty/front arm uses a relaxed local wrist and a natural guard/rush pose. Existing push-off, full sword-arm reach, timings and Idle return are retained. Geometry, wrist samples, real hit queries and full-video decode passed.

Boss 4/5 and caption revision: caption is 다양한 보스와 패턴들. Main boss 4 impact effects are 15% larger. Main boss 5 preview fallback targets and parent reflection now agree with the actual facing; orbit attacks target ahead. Framing includes the movement path. Only the requested three boss shots and caption were updated; main boss 3 footage was reused. Fourteen preview cases and two actual-controller patterns passed, with 132 moving frames and no backward-facing frames. Final movie decoded completely (1530 frames / 51 seconds). See Documentation/Validation/Boss45Trailer_20261118.
