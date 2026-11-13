using UnityEngine;

public class CoinReward : MonoBehaviour
{
    [Header("코인 보상")]
    [SerializeField] private int coinAmount = 5;

    [Header("드롭 설정")]
    [Tooltip("바닥에 떨어질 코인 프리팹 (CoinPickup 포함)")]
    [SerializeField] private CoinPickup coinPickupPrefab;

    [Tooltip("코인 1개당 가치 (보상 5, 이 값이 1이면 코인 5개 드롭)")]
    [SerializeField] private int valuePerPickup = 1;

    [Tooltip("한 번에 떨어지는 최대 코인 개수 (너무 많아지는 것 방지)")]
    [SerializeField] private int maxPickupCount = 10;

    [Tooltip("코인이 튀어나오는 위치 보정")]
    [SerializeField] private Vector2 spawnOffset = new Vector2(0f, 0.3f);

    [Header("튀어오르는 힘")]
    [SerializeField] private float popForceX = 2.5f;
    [SerializeField] private float popForceYMin = 3f;
    [SerializeField] private float popForceYMax = 5f;

    private bool rewarded = false;

    //============== 코인 드롭 ==============

    public void GiveCoin()
    {
        if (rewarded)
            return;

        if (coinAmount <= 0)
            return;

        // 프리팹이 없으면 예전처럼 바로 지급 (설정 누락 대비)
        if (coinPickupPrefab == null)
        {
            Debug.LogWarning(
                $"[{name}] coinPickupPrefab이 없어 코인을 바로 지급합니다."
            );

            GiveCoinDirectly();
            return;
        }

        rewarded = true;

        int safeValue = Mathf.Max(1, valuePerPickup);

        // 필요한 코인 개수 (올림), 최대 개수 제한
        int count = Mathf.CeilToInt((float)coinAmount / safeValue);
        count = Mathf.Min(count, Mathf.Max(1, maxPickupCount));

        // 총합이 모자라지 않도록 균등 분배 + 나머지는 앞 코인에 1씩 추가
        int baseValue = coinAmount / count;
        int remainder = coinAmount % count;

        Vector2 origin = (Vector2)transform.position + spawnOffset;

        for (int i = 0; i < count; i++)
        {
            int value = baseValue + (i < remainder ? 1 : 0);

            CoinPickup coin = Instantiate(coinPickupPrefab, origin, Quaternion.identity);

            Vector2 force = new Vector2(
                Random.Range(-popForceX, popForceX),
                Random.Range(popForceYMin, popForceYMax)
            );

            coin.Init(value, force);
        }

        Debug.Log($"[{name}] 코인 드롭: 총 {coinAmount} ({count}개)");
    }

    //============== 예외 처리: 바로 지급 ==============

    private void GiveCoinDirectly()
    {
        if (CurrencyManager.Instance == null)
        {
            Debug.LogWarning(
                $"[{name}] CurrencyManager를 찾을 수 없어 코인을 지급할 수 없습니다."
            );

            return;
        }

        rewarded = true;

        CurrencyManager.Instance.AddCoin(coinAmount);

        Debug.Log($"[{name}] 코인 획득: +{coinAmount}");
    }
}