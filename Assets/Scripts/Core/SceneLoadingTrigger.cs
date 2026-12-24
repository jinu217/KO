using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class SceneLoadingTrigger : MonoBehaviour
{
    [SerializeField] private bool oneShot = true;
    [SerializeField] private bool showGizmo = true;
    [SerializeField] private Color gizmoColor = new Color(0.2f, 0.8f, 1f, 0.5f);

    private bool used;

    // 클리어 전에 들어와 안에 머무는 플레이어 (클리어되면 다시 들어오지 않아도 이동)
    private PlayerController waitingPlayer;
    private float nextRecheckTime;
    private const float RecheckInterval = 0.25f;

    private void OnTriggerExit2D(Collider2D other)
    {
        PlayerController player = other.GetComponentInParent<PlayerController>();
        if (player != null && player == waitingPlayer)
            waitingPlayer = null;

        if (player != null &&
            (SceneTransitionManager.Instance == null || !SceneTransitionManager.Instance.IsTransitioning))
            used = false;
    }

    private void Update()
    {
        if (used || waitingPlayer == null || Time.time < nextRecheckTime)
            return;

        nextRecheckTime = Time.time + RecheckInterval;
        TryLoad(waitingPlayer);
    }

    private void Reset()
    {
        Collider2D trigger = GetComponent<Collider2D>();
        trigger.isTrigger = true;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (used)
            return;

        // 플레이어만 동작 (적·투사체가 닿을 때마다 클리어 검사를 하지 않도록 먼저 확인)
        PlayerController player = other.GetComponentInParent<PlayerController>();
        if (player == null || !player.CompareTag("Player"))
            return;

        TryLoad(player);
    }

    private void TryLoad(PlayerController player)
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

        SceneTransitionManager manager = SceneTransitionManager.GetOrCreate();
        if (!manager.TryLoadPendingTransition(player))
        {
            // 아직 웨이포인트를 지나지 않아 전환 예약이 없으면 계속 기다린다
            waitingPlayer = player;
            return;
        }

        waitingPlayer = null;

        if (oneShot)
            used = true;
    }

    private void OnDrawGizmos()
    {
        if (!showGizmo)
            return;

        Collider2D trigger = GetComponent<Collider2D>();
        if (trigger == null)
            return;

        Gizmos.color = gizmoColor;
        Gizmos.DrawWireCube(trigger.bounds.center, trigger.bounds.size);
    }
}
