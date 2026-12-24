# Main boss 1 sword-wave trailer shot

The scene with the caption 다양한 보스와 패턴들 now shows MainBoss1_Prepared_skill2 instead of skill1. The manually invoked capture tool uses the production sword-wave prefab, scale, facing, child-animation clip, spawn offset and 9-unit/second travel. It appears at the authored/data 1.0-second release and uses the selected SwordWaveLaunch sound.

A transient projectile is sampled only for this trailer shot. Runtime behaviour and colliders are disabled in the edit-mode preview; gameplay assets and logic are unchanged. Spawn height is derived from the placed boss collider dimensions and the visible scene floor. This uses collider geometry directly because inactive Collider2D.bounds is empty. Camera framing includes room for the wave's flight.

Validation confirms no pre-release projectile, a leftward trajectory at the configured speed, and the release sound at 1.0 seconds. Both the wind-up and flying-wave encoded frames were visually checked. Other shots and the latest knight-text noise mask are reused. Full output decode passed; see final-validation.json for duration and frame count.
