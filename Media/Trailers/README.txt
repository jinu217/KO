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

Jump/contact revision: mid boss 4 skill1 jump/slam is faster (0.62-second flight; 2.65-second total clip) with synchronized gameplay, FX and audio. Its trailer shot visibly jumps in place. Main boss 5 orbit showcase intentionally walks in place and only floats the sword, without sword strikes or thrust audio; runtime orbit attacks are retained. Boss contact overlap is now 0.06 world units; player footwear import pivots align 21 items to one visible sole baseline. All boss and player shots were recaptured; the previous main boss 3 trailer motion is retained. Full decode PASS: 1511 frames / 50.3667 seconds. See Documentation/Validation/JumpFeetTrailer_20261118.

Main boss 3 front-leg follow-up: game skill2 and shared skill3 dash trail the front leg along/slightly behind the torso axis; existing push-off, sword reach and landing checks plus two actual patterns passed. This game-pose revision is not added to the trailer. Mid boss 5 grab no longer emits the large body Sting; hand Spark is retained and its trailer shot recaptured. Intro and matching outro text: 2D PIXEL ACTION. Full decode PASS: 1511 frames / 50.3667 seconds. See Documentation/Validation/Main3LegMid5Grab_20261118.

Current main boss 3 trailer revision: at the renewed user request, shot03 now uses the latest in-game Skill2 pose, trailing front leg, full sword-arm reach, push-off and longer Sting. Exact source clip bytes verified against the production project. Left-facing forward travel and full-film decode passed (1511 frames / 50.3667 seconds). Other shots remain unchanged. This supersedes the preceding notes about preserving the old main boss 3 trailer shot. See Documentation/Validation/Main3TrailerCurrent_20261118.

Grounded rush / scythe revision: main boss 3 now lowers the unchanged body/leg silhouette onto the ground while preserving blade height via the sword arm. Both rushes and existing hit checks pass; sole error below 0.0021 units, blade height error below 0.00025. Player scythe arm wind-up is higher; the .25-second hit event, impact and recovery remain. The corresponding boss and scythe trailer shots are updated. Full decode PASS: 1511 frames / 50.3667 seconds. See Documentation/Validation/GroundRushScythe_20261118.

Scythe caption revision: shortened to 기사 장비, with only 기사 obscured by animated text-local noise. 장비 remains readable. The knight, scene screen effects and audio are unchanged. Full decode PASS: 1511 frames / 50.3667 seconds; PCM mix identical to the preceding version. See Documentation/Validation/TrailerKnightCaption_20261118.

Main boss 1 sword-wave revision: the 다양한 보스와 패턴들 shot now uses Prepared_skill2, including the native sword-wave prefab/child animation, the 1.0-second release, configured 9-unit/second leftward travel and SwordWaveLaunch audio. Other footage and the knight caption mask are retained. Full decode PASS: 1487 frames / 49.5667 seconds. See Documentation/Validation/TrailerMain1SwordWave_20261118.
