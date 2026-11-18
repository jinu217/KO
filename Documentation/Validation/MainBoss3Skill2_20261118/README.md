# Main boss 3 skill2 motion revision — 2026-11-18

The four thrusts and final forward rush retain their impact times (0.34, 0.59, 0.84, 1.09 seconds), rush interval (1.38–1.88 seconds), clip duration (2.6 seconds), and existing attack data.

- Draw the weapon behind the torso, then extend quickly. Measured grip travel per thrust increased from about 0.87 to 1.55 rig units.
- Rush torso leans 64 degrees forward; the head follows at 50 degrees rather than counter-rotating upright.
- Keep the trailing front leg low with a soft knee. Fold the rear knee forward and tuck the heel behind it.
- Blend the entire body into launch and landing. Leg lengths and sprite pivots are preserved. No ankle drops through the rest floor in the 60-fps pose audit.
- Runtime rush velocity eases in/out over the same half-second window. Its normalized integral preserves the original unobstructed travel target of 7.35 world units. Wall-stop and damage checks remain active.
- The trailer sampler uses that same integrated motion, and the 49.5-second trailer has been re-rendered with the revised skill.

Validation
- Real gameplay controller execution on a temporary flat physical floor: skill2 and skill3 PASS (2/2), no gameplay exceptions. The normal target collider remains active for damage checks; only its sprite renderers are hidden in review captures.
- Skill2 produced 5 hit queries (4 thrusts and the rush) and 6 audio cues. Measured forward displacement during the rush: about 7.335 units; velocity settles to zero without reversing.
- Whole-scene integration in the stage-1 test map also completed, but the placed obstacle blocked travel there; the unobstructed motion check therefore uses the isolated floor. This is not a complete difficulty playthrough.
- Source poses were inspected before/after; motion-validation.json records the unchanged timing, stronger thrust contrast and lowered head/torso angles.
- The existing source clip GUID is retained. No boss prefab, actor scale, Animator controller, skill data, or other boss clip is changed.

The latest GIF preview format and checks are described in the final follow-up below. runtime-pose.tsv records real-controller/physics execution.
All review commands are explicitly invoked in a disposable project; no automatic startup tools were added.

## Forward arm extension follow-up

The old absolute wrist target (1.55, -0.68) kept the elbow folded as the torso leaned. The rush now derives its wrist target from the shoulder and the actual two arm-link lengths, reaches near-full extension at 1.38 seconds, and maintains it through 1.88 seconds. The wrist advances to about X=2.107 rig units while keeping Y=-0.68, so the horizontal blade remains at the established player-height contact line.

31 samples across the rush: minimum shoulder-to-wrist reach is 99.738% of the two link lengths; elbow bend is at most 8.315 degrees. Body/head/leg poses, movement profile, dash interval and ordinary thrust timing remain unchanged. Real-controller skill2/skill3 execution passed 2/2; skill2 emitted all five hit queries (four stabs and final rush) and six audio cues. The full 17-bone end pose still matches Idle exactly. The GIF and 51-second trailer have been regenerated.

## Push-off and pelvis follow-up

The final rush preparation compresses the stance more deeply. Between 1.28 and 1.38 seconds the rear ground-contact toe stays planted, the heel rises 24 degrees, and the supporting knee extends from about 83 to 34 degrees. The torso drives forward/up, then the foot releases as forward travel begins. From 1.38 to 1.48 the leg blends into the airborne rush, rather than sliding immediately into flight.

The pelvis now leans 18 degrees forward with the 64-degree torso (previously 8 degrees); leg angles compensate for that parent rotation. The fully extended sword arm and player-height blade line are retained. Exact animation keys preserve the original thrust impacts and the toe-release boundary.

Checks passed: planted-toe drift 0.003186 rig units; near-full arm reach throughout the rush; no ankle below the rest floor in the sampled pose audit; exact 17-bone return to Idle; real-controller skill2/skill3 2/2, with all five skill2 hit queries. The GIF and 51-second trailer were regenerated and the movie decoded fully.

## Longer thrust and relaxed front arm

Main boss 3 skill2 keeps the original Sting sheet and increases its peak visible length by 25%, extending only the forward end. The peak rear anchor and thickness are preserved. Native peak/tail cells 3–5 expose that reach without beginning with the shorter cell-2 stub; cue duration and damage timings are unchanged.

The weapon-contact hitbox encloses the same forward tip as the longer effect. Its rear extent is retained; about 0.90 world units of forward reach are added at the gameplay scale. Both visual and collision geometry use the same weapon-derived extension, only for this boss's skill2. The active-skill condition clears on EndSkill and other skill indices retain their old bounds.

The empty/front arm no longer fixes the hand to a world angle. It keeps the fist below the chin during the thrusts, draws the elbow alongside the ribs during the rush, and keeps the wrist at a relaxed -8-degree local angle. Original link lengths, sword-arm extension, planted push-off and landing are preserved.

Validation: eight geometry cases (left/right, gameplay/3x, planted stab/rush) passed. Peak effect length ratio is about 1.249; effect/collision front-tip difference is below 0.006 gameplay units and 0.017 at 3x. No extra reach remains after EndSkill. 1256 front-wrist samples passed. Actual-controller skill2/skill3 passed 2/2 with all five skill2 hit queries and six audio cues; push-off, sword-arm extension and exact Idle return passed. Updated GIF and trailer were visually reviewed; full movie decode passed.

## Further physical reach and rearward empty arm

The planted thrusts now drive the torso and weapon shoulder forward, moving the grip target from X=1.36 to X=1.90 rig units at impact. The rush similarly advances the torso/shoulder, moving the fully extended grip from X=2.107 to X=2.327. Arm-link lengths, blade height, Sting length factor and attack timings are preserved; visual/contact geometry follows the further-forward weapon automatically.

The empty/front arm draws slightly farther behind the torso during the rush, through a small shoulder retraction and shoulder-angle adjustment. Its relaxed local wrist is retained. Ground push-off, forward pelvis lean and full sword-arm extension remain intact.

Checks passed: increased grip reach at all four planted strikes and the rush (far-reach.json), planted toe, 31 full-arm samples, eight direction/scale effect/contact cases, relaxed wrist samples, exact 17-bone Idle return, and actual-controller skill2/skill3 execution (2/2, including five skill2 hit queries). The current GIF is a real-controller review on an isolated flat floor with a following camera, with the player target's renderers hidden. It is not a trailer shot.

Trailer media was deliberately left unchanged, following the user's updated preference. Only gameplay animation and review outputs were updated.
