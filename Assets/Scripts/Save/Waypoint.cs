using UnityEngine;

// [웨이포인트]
// - 플레이어가 지나가면 자동 전진을 시작
// - 앞쪽의 SceneLoadingTrigger에 도달하면 저장 후 다음 씬으로 이동
// - 죽으면 이 위치에서 부활하지 않으며, 이어하기에서만 사용된다.

[RequireComponent(typeof(Collider2D))]
public class Waypoint : MonoBehaviour
{
    [Header("다음 스테이지")]
    [SerializeField] private string targetSceneName;
    [SerializeField] private string targetSpawnId;

    [Header("연출")]
    [SerializeField] private float autoMoveSpeed = 5f;

    // 씬 이동 중복 실행 방지
    private bool isMovingScene;

    // 클리어 전에 들어와 안에 머무는 플레이어 (클리어되면 다시 들어오지 않아도 출발)
    private PlayerController waitingPlayer;
    private float nextRecheckTime;
    private const float RecheckInterval = 0.25f;

    // Collider를 Trigger로 자동 설정
    private void Reset()
    {
        Collider2D col = GetComponent<Collider2D>();
        col.isTrigger = true;
    }

    // 플레이어가 웨이포인트에 진입했을 때
    private void OnTriggerEnter2D(Collider2D other)
    {
        // 이미 이동 중이면 무시
        if (isMovingScene)
            return;

        // 플레이어만 동작 (적·투사체가 닿을 때마다 클리어 검사를 하지 않도록 먼저 확인)
        if (!other.CompareTag("Player"))
            return;

        PlayerController player = other.GetComponentInParent<PlayerController>();

        if (player == null)
            return;

        TryStartExit(player);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (waitingPlayer != null && other.GetComponentInParent<PlayerController>() == waitingPlayer)
            waitingPlayer = null;
    }

    // 출구 안에 선 채로 방을 클리어한 경우에도 출발하도록 주기적으로 다시 확인
    private void Update()
    {
        if (isMovingScene || waitingPlayer == null || Time.time < nextRecheckTime)
            return;

        nextRecheckTime = Time.time + RecheckInterval;
        TryStartExit(waitingPlayer);
    }

    private void TryStartExit(PlayerController player)
    {
        if (player == null || player.IsGameOver)
        {
            waitingPlayer = null;
            return;
        }

        if (!StageClearManager.CanLeave(gameObject.scene))
        {
            waitingPlayer = player;
            return;
        }

        waitingPlayer = null;
        isMovingScene = true;
        SceneTransitionManager.GetOrCreate().PrepareAutoExit(
            player,
            targetSceneName,
            targetSpawnId,
            true,
            autoMoveSpeed);
    }
}
