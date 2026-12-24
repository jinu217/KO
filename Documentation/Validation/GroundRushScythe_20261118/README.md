# Grounded main boss 3 rush and higher scythe wind-up

Player Attack_Sythe lifts both arm preparation rotations, raising the rear grip by 0.15233 world units at the loaded sample. Only the four arm-joint rotation curves are replaced; the existing body, equipment-rest curves, Attack event at 0.25 seconds, impact and recovery poses are retained. The exact Attack_Sythe clip name and native player/equipment capture were verified.

Main boss 3 skill2 and the shared skill3 rush retain the current body/leg angles. A generator-only sole calculation reads the actual opaque foot silhouettes and translates the whole pose down to the Idle sole baseline. The sword arm solves upward while preserving the prior wrist/blade world angles and grip height. Segment lengths remain unchanged and the arm stays extended. This also keeps the weapon-following hitbox/effect at the established height. Existing push-off, hit windows, movement duration, landing/Idle return and the skill3 backstep remain intact.

The final rush-ground check covers 60 skill2/skill3 samples, including the early skill2 moving frames. Maximum visible sole error from Idle: 0.002064 units; maximum blade-centre height error from the previous pose: 0.000242 units. Native two-pattern execution, full arm reach, planted push-off, hit geometry and Idle return checks passed.

Trailer shot03 and the scythe equipment showcase are updated. Other previously approved footage and captions are reused. Encoded frames were visually checked and the entire video decoded successfully: 1511 frames, 50.3667 seconds, 1280x720 at 30 fps.

Tools were explicitly invoked in the disposable project; no runtime ground IK or automatic editor startup work was added. The GitHub delivery remains Media/Trailers/Knight_Only_Trailer.mp4 on effect-1101.
