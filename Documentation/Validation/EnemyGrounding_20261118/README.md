# Enemy ground contact validation — 2026-11-18

Applied after the UI6 merge commit 25f4e744.

35 gameplay prefabs: 25 regular/elite enemies and 10 bosses. The unused orbit backup is excluded.
The baseline uses the median opaque foot-sprite minimum across nine idle samples. Body collider bottoms and ground/knockback sensors are aligned; collider tops, widths, visual rigs, animations and actor scales are preserved.
The authoring overlap is 0.025 world units plus the physics contact margin. After settling, visible feet overlap the floor by approximately 0.03 world units (see grounding-physics.tsv).
Stage1-6 main boss has its own shifted rig/collider overrides, calibrated and checked separately.

Checks in a disposable Unity 6000.3.28f1 project:
- PASS 36 physical ground-contact cases: 35 prefabs and the actual Stage1-6 boss instance.
- PASS 50/50 real boss attack/skill casts after calibration. This is an automated regression check, not a complete difficulty playthrough.
- PASS 45 scene loads, 34 complete five-image machine-heart UIs, no missing scripts.

contacts.jpg shows the prefab foot contact previews. Jump and attack foot poses remain authored; no per-frame foot snapping is introduced.
Both new editor tools run only when explicitly invoked. No automatic startup execution was added.
