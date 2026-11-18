# UI6 map merge review

Merged origin/시스템제어및UI6 (35219222) into effect-1101 without text conflicts. The incoming changes cover 13 scenes and 31 tile sprite metadata files: object/enemy placement, Canvas activation and tile borders/mesh settings. Sprite asset GUIDs and internal sprite IDs are retained.

Verified all 20 regular stages still use the requested enemy totals: -1 = 30, -2 = 35, -4 = 40, -5 = 45 (750 overall). All regular stages plus Stage3-6 load in Unity with intact player, boss, machine-heart UI and tile-collider references and no missing scripts. Changed scene local object graphs have no duplicate IDs or dangling references. Objects previously introduced by the BossTest NPC merge remain intact in Stage3-6, including its active shop Canvas.

Native Play Mode validation used an isolated company/product profile, fixed simulation time, disabled combat AI and locked horizontal motion to check settling independently of patrol movement. All 750 enemies settled with ground support. Support is checked with a floor ray or a real lower-body contact, so valid capsule support at a platform edge is accepted. This does not test full combat or traversal balance.

Inventory opening/closing was also exercised in all 21 scenes. The imported zero-sized slot overrides are controlled by layout: actual inventory slots resolve to 40 x 40 and equipment icons remain nonzero. No additional gameplay repair was required.

Media/Trailers has no diff and its MP4 SHA-256 is unchanged. No trailer or automatic editor capture work was performed. Backup ref: backup/effect-before-ui6-map-20261118.
