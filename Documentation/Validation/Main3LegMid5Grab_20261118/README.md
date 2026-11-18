# Main boss 3 trailing leg and mid boss 5 grab

Main boss 3 skill2 and the shared skill3 rush now extend the front leg along/slightly behind the torso axis. The thigh world rotation is -64 degrees, with no added calf bend. Rear knee, push-off, full sword-arm reach, timings and landing recovery remain authored. Geometry checks passed for 112 samples across both facings, with at most 5.1813 degrees between the torso axis and leg links. Existing push-off, sword reach, hit geometry and Idle-return checks passed. Actual skill2 and skill3 execution passed 2/2.

Removed the body-sized Sting cue from mid boss 5 skill2 in both gameplay and visual prefabs. The hand Spark and later dash cue remain. Damage, pull timing and audio are unchanged.

Trailer changes are limited to the requested intro text (2D PIXEL ACTION, also used on the matching outro card) and recapturing the mid boss 5 grab shot. The earlier instruction to leave subsequent main boss 3 game-pose changes out of the trailer remains respected. Previous jump visibility, stationary walking/floating orbit showcase and ground-contact revisions are retained. Full movie decode passed: 1511 frames / 50.3667 seconds.

All checks and capture were explicitly invoked in the disposable Unity project; no startup authoring was added.
