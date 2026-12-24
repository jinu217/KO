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

    [Tooltip("합쳐진 뒤 한 번에 떨어지는 최대 드롭 개수 (너무 많아지는 것 방지)")]
    [SerializeField] private int maxPickupCount = 10;

    [Tooltip("코인이 튀어나오는 위치 보정")]
    [SerializeField] private Vector2 spawnOffset = new Vector2(0f, 0.3f);

    [Header("코인 합치기")]
    [Tooltip("코인이 이 개수 이상이면 이 개수만큼 묶어서 큰 코인 1개로 드롭")]
    [SerializeField] private int mergeCount = 10;

    [Tooltip("합쳐진 큰 코인의 크기 배율")]
    [SerializeField] private float bigCoinScale = 1.5f;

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
        int safeMerge = Mathf.Max(2, mergeCount);
        int safeMax = Mathf.Max(1, maxPickupCount);

        // 1) 필요한 코인 개수 (올림)
        int count = Mathf.CeilToInt((float)coinAmount / safeValue);

        // 2) [추가] safeMerge개 단위로 큰 코인 1개로 합침, 나머지는 일반 코인
        int bigCount = count / safeMerge;
        int smallCount = count % safeMerge;

        // 3) 합친 뒤 드롭 개수가 최대치를 넘으면 제한 (큰 코인 우선 유지)
        if (bigCount + smallCount > safeMax)
        {
            bigCount = Mathf.Min(bigCount, safeMax);
            smallCount = safeMax - bigCount;
        }

        // 4) 총합이 모자라지 않도록 분배
        //    일반 코인 = 1칸, 큰 코인 = safeMerge칸으로 계산해서 가치를 나눔
        int totalWeight = bigCount * safeMerge + smallCount;
        int baseValue = coinAmount / totalWeight;
        int remainder = coinAmount % totalWeight;

        Vector2 origin = (Vector2)transform.position + spawnOffset;

        // 5) 큰 코인 먼저 생성
        for (int i = 0; i < bigCount; i++)
        {
            int extra = Mathf.Min(remainder, safeMerge);
            remainder -= extra;

            int value = baseValue * safeMerge + extra;

            SpawnCoin(value, origin, bigCoinScale);
        }

        // 6) 일반 코인 생성
        for (int i = 0; i < smallCount; i++)
        {
            int extra = Mathf.Min(remainder, 1);
            remainder -= extra;

            int value = baseValue + extra;

            SpawnCoin(value, origin, 1f);
        }

        Debug.Log($"[{name}] 코인 드롭: 총 {coinAmount} (큰 코인 {bigCount}개 + 일반 코인 {smallCount}개)");
    }

    //============== 코인 1개 생성 ==============

    private void SpawnCoin(int value, Vector2 origin, float scale)
    {
        CoinPickup coin = Instantiate(coinPickupPrefab, origin, Quaternion.identity);

        Vector2 force = new Vector2(
            Random.Range(-popForceX, popForceX),
            Random.Range(popForceYMin, popForceYMax)
        );

        coin.Init(value, force, scale);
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