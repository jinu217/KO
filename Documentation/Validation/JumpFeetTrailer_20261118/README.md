# Boss leap, orbit showcase and ground contact review

Mid boss 4 skill1 retains its opening rotation and reviewed poses. The jump starts at 1.32 seconds, peaks near 1.658, and slams at 1.94. Airborne time decreases from 1.10 to 0.62 seconds; recovery ends at 2.65 instead of 3.30. The clip curves, object keys, events, gameplay data, baked weapon paths, FX windows and audio cues are retimed together. The runtime leap now reads the evaluated Animator pose clock, preventing a separately accumulated clock from firing ahead of the blade.

The trailer includes a 2.1-unit in-place jump for this skill in both framing and rendered samples. Main boss 5 skill1 stays in place with its authored walking pose and a floating sword, with automatic sword attacks and thrust sounds suppressed for this showcase only. The game retains automatic orbit attacks. All boss shots were recaptured at a floor overlap of 0.06 world units. Main boss 3 uses the previously approved trailer clip; its later gameplay-only changes were not introduced into this video.

All ten gameplay boss prefabs have their contact collider bottom raised by 0.035 world units, preserving the collider top. This lets the body settle that much lower on the floor. Ground/knockback probes and the Stage1-6 collider override are updated together. Regular enemy contacts are unchanged. Native Play Mode physics verification passed for 35 prefab actors plus one placed scene actor; boss feet settle around 0.065 units below the floor with zero vertical velocity.

Twenty-one footwear items were measured using the actual PlayerAppearance equipment offsets and nine Idle samples. Sprite import pivots were adjusted to the starting-knight footwear's mean visible sole height, rather than using texture rectangle size. Floating short footwear pivots move upward; items previously too low are brought back to the same baseline. No sprite art is scaled or redrawn. Mean sole-height error is below 0.001 pixel. Footwear comparisons use the matching armour set where available.

Validation:
- Native mid boss 4 skill1 execution passed, with two audio cues and two damage queries. Queried pose clocks: 0.86667 and 2.00000 seconds in the accelerated integration harness; the latter is within one harness frame of the 1.94-second landing and at the grounded body height.
- Physics contact check: PASS, 36 actors.
- Footwear height check: PASS, 21 items.
- Player equipment/BPM capture: PASS.
- Trailer decode: PASS, 1511 frames, 50.3667 seconds, 1280x720 at 30 fps.
- Frame audit confirms the mid boss visibly rises by 2.09765 units. Main boss 5 remains at the same world X throughout the orbit shot, has no strike frames and no thrust sound cues.

All authoring and verification tools were explicitly invoked in a disposable Unity project. No automatic startup or capture tool was added.
