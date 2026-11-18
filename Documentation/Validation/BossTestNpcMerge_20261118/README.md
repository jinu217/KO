# BossTest NPC merge review

Merged origin/dev/BossTest (2f436e8a) into effect-1101. The incoming commit adds/configures shops and their UI in the ten boss maps, and unifies interaction capsule dimensions in the two town scenes. Mid-boss maps keep Blacksmith + Buff Shaman; main-boss maps keep Equipment Merchant + Buff Shaman. Towns retain all three.

The initial line merge reported 87 conflict blocks in ten scenes. They arose from different Unity YAML objects inserted at overlapping text locations. A three-way merge keyed by Unity local object ID preserved both branches' independent changes; there were no unresolved same-object conflicts. Deleted obsolete components on effect-1101 remain deleted, while incoming NPC and UI objects/references are retained. The scene-specific main boss 1 contact collider override (offset Y 1.4245257, height 3.7244625) remains intact. Scripts, boss prefabs/clips, audio, player equipment and other gameplay assets are unchanged.

One integration issue was found during Play Mode: Stage3-6's existing common Canvas was inactive, so newly attached shop panels could not become visible. Activated that Canvas without altering panel contents or pricing. Shop panels continue to close on NPCShopBase.Awake.

Validation:
- All 12 scenes load in Unity; no missing scripts, missing local object references, duplicate object IDs, unexpected player/boss/EventSystem counts, shared shop panels or broken required merchant slot references.
- Real physics-trigger entry and prompt range, followed by the same open/close methods used by shop input, passed for 26 shops across all 12 scenes. These checks do not purchase items or test purchase balancing.
- The disposable project's validation used an isolated company/product profile. Fixed capture time and explicit body wake-up ensure teleport-based test actors receive a physics update before range assertions.
- Existing UI data and boss contact calibration are retained. No automatic editor authoring/capture tool was introduced.
- Media/Trailers has no diff from the pre-merge HEAD; the trailer MP4 SHA-256 is identical. No trailer work was performed.

Backup ref: backup/effect-before-bosstest-npc-20261118.
