# Main boss 4 effects / main boss 5 preview / trailer — 2026-11-18

- Main boss 4 fist/contact effects are 15% larger, including gallery replay of contact bursts. Other combat-sheet cues receive the same factor. Hit positions, hitboxes, effect duration, groggy/buff effects, movement trails and other bosses are unchanged.
- Stage5MainBossPathPreview previously chose a world-right fallback target even under a mirrored left-facing parent. It now selects a target ahead of the visual facing and converts desired world-facing directions through the parent reflection. Straight modes also face explicit targets correctly; cross-slash passes keep their intended world directions under either parent sign.
- The orbit-sword gallery target is placed ahead of the actual world-facing direction. Trailer framing includes editor path movement and restores the preview pose after its bounds pass.
- Trailer caption: 다양한 보스와 패턴들. Replaced only main boss 4 skill4, main boss 5 skill1 and main boss 5 attack shots. Other footage, including main boss 3, was reused.

Checks
- Fist scale at normal/3x sizes: exactly 1.15x, zero contact drift and no hitbox change. Gallery capture retains that multiplier.
- Four preview path modes under both parent signs, plus explicit targets behind the original facing: 14 cases, no reverse-facing motion in active travel windows. Cross-slash teleports/repositioning are intentional and excluded from attack travel checks.
- Actual main boss 5 basic attack and orbit skill executed through gameplay controllers on an isolated physical floor: 2/2 complete, 132 moving frames with zero backward-facing frames. Runtime movement code did not require a change.
- Captured main boss 5 skill1 moves from world X=72.374 to 70.574; attack moves to 66.774. Both remain left-facing.
- Final movie: full decode PASS, 1530 frames / 51 seconds. Caption and representative effect/movement frames visually reviewed.

All validation/capture commands were explicitly invoked in a disposable project. No automatic startup tool or gameplay scene save was added.
