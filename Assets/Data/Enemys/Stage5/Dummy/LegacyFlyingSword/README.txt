메보5 이기어검 기존 방식 — 더미 보관

기존 8걸음·32회 검격 방식의 스킬 데이터, 애니메이션 3종, 연결된 컨트롤러 및 프리팹을 보관합니다.
현재 전투 프리팹은 부유 후 자동공격을 사용하며, 이 폴더의 더미 프리팹은 실사용에 연결하지 않습니다.
기존 방식 검토: Stage5_MainBoss_LegacyDummy.prefab (useOrbitSword = false).
새 방식: Stage5_MainBoss.prefab / Stage5_MainBoss_OrbitSpare.prefab.
새 스킬은 이동 유지 6초 + 준비 1초 + 복귀 0.5초이며, 실제 찌르기의 검 범위로 판정합니다.
원본 Sting의 본체 셀을 찌르기 0.10초에 재생하고, 부유·위치 변경·회수 중에는 공격 이펙트를 표시하지 않습니다.
Tools > 5 > MainBoss5 > Apply Floating Autoattack은 수동 실행 전용이며, 더미 스냅샷을 덮어쓰지 않습니다.
