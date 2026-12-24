using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class CoinPickup : MonoBehaviour
{
    [Header("코인 가치")]
    [SerializeField] private int value = 1;

    [Header("획득 설정")]
    [Tooltip("플레이어 태그")]
    [SerializeField] private string playerTag = "Player";

    [Tooltip("드롭 직후 이 시간 동안은 먹을 수 없음 (튀어오르는 연출 보호)")]
    [SerializeField] private float pickupDelay = 0.4f;

    [Tooltip("이 시간이 지나면 코인이 사라짐 (0이면 사라지지 않음)")]
    [SerializeField] private float lifeTime = 20f;

    [Header("충돌 설정")]
    [Tooltip("코인이 물리적으로 부딪히지 않을 태그 (플레이어/몹 밀림 방지)")]
    [SerializeField] private string[] ignoreCollisionTags = { "Player", "Enemy" };

    [Header("회전 연출")]
    [Tooltip("생성될 때 랜덤한 각도로 시작")]
    [SerializeField] private bool randomStartRotation = true;

    [Tooltip("튀어오를 때 걸리는 회전력 (최소 ~ 최대, 방향은 랜덤)")]
    [SerializeField] private float spinTorqueMin = 20f;
    [SerializeField] private float spinTorqueMax = 60f;

    [Tooltip("회전이 점점 줄어드는 정도 (클수록 빨리 멈춤)")]
    [SerializeField] private float angularDamping = 1.5f;

    [Header("바닥 반동")]
    [Tooltip("바닥에 닿았을 때 튕기는 정도 (0 = 안 튕김, 1 = 계속 튕김)")]
    [SerializeField, Range(0f, 0.8f)] private float bounciness = 0.35f;

    [Tooltip("바닥 마찰 (클수록 덜 미끄러짐)")]
    [SerializeField, Range(0f, 1f)] private float friction = 0.6f;

    [Header("자석 효과 (선택)")]
    [SerializeField] private bool useMagnet = true;
    [SerializeField] private float magnetRange = 2.5f;
    [SerializeField] private float magnetSpeed = 8f;

    private Rigidbody2D rb;
    private Collider2D[] solidColliders;
    private Transform player;
    private float spawnTime;
    private bool collected = false;
    private bool magnetActive = false;

    //============== 초기화 ==============

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        // 회전이 고정되어 있으면 풀어줌
        rb.freezeRotation = false;
        rb.angularDamping = angularDamping;

        CacheSolidColliders();
        ApplyPhysicsMaterial();

        if (randomStartRotation)
            transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
    }

    private void Start()
    {
        spawnTime = Time.time;

        GameObject playerObj = GameObject.FindGameObjectWithTag(playerTag);

        if (playerObj != null)
            player = playerObj.transform;

        IgnoreCollisionWithTargets();

        if (lifeTime > 0f)
            Destroy(gameObject, lifeTime);
    }

    // CoinReward에서 생성 직후 호출
    // [변경] sizeMultiplier 추가 (기본값 1 → 기존 호출 코드 그대로 사용 가능)
    public void Init(int coinValue, Vector2 popForce, float sizeMultiplier = 1f)
    {
        value = coinValue;

        if (rb == null)
            rb = GetComponent<Rigidbody2D>();

        // [추가] 크기 배율 적용 (콜라이더도 같이 커짐)
        if (!Mathf.Approximately(sizeMultiplier, 1f))
            transform.localScale *= sizeMultiplier;

        rb.linearVelocity = Vector2.zero;
        rb.AddForce(popForce, ForceMode2D.Impulse);

        // 튀어오르는 방향에 맞춰 회전 (오른쪽으로 튀면 시계방향, 왼쪽이면 반시계방향)
        float direction = popForce.x >= 0f ? -1f : 1f;
        float torque = Random.Range(spinTorqueMin, spinTorqueMax) * direction;

        rb.angularVelocity = torque * 10f;
    }

    //============== 콜라이더 캐싱 (트리거가 아닌 것만) ==============

    private void CacheSolidColliders()
    {
        Collider2D[] all = GetComponents<Collider2D>();
        System.Collections.Generic.List<Collider2D> list = new System.Collections.Generic.List<Collider2D>();

        for (int i = 0; i < all.Length; i++)
        {
            if (!all[i].isTrigger)
                list.Add(all[i]);
        }

        solidColliders = list.ToArray();
    }

    //============== 바닥 반동 (물리 머티리얼을 코드로 적용) ==============

    // 코드로 만든 머티리얼은 직접 해제해야 누적되지 않는다.
    private PhysicsMaterial2D runtimeMaterial;

    private void ApplyPhysicsMaterial()
    {
        if (runtimeMaterial == null)
        {
            runtimeMaterial = new PhysicsMaterial2D("CoinMaterial")
            {
                bounciness = bounciness,
                friction = friction
            };
        }

        for (int i = 0; i < solidColliders.Length; i++)
            solidColliders[i].sharedMaterial = runtimeMaterial;
    }

    private void OnDestroy()
    {
        if (runtimeMaterial != null)
            Destroy(runtimeMaterial);
    }

    //============== 플레이어/몹과의 물리 충돌 무시 ==============
    // Layer Collision Matrix 설정과 관계없이 밀림을 막아줌

    private void IgnoreCollisionWithTargets()
    {
        for (int t = 0; t < ignoreCollisionTags.Length; t++)
        {
            if (string.IsNullOrEmpty(ignoreCollisionTags[t]))
                continue;

            GameObject[] targets;

            try
            {
                targets = GameObject.FindGameObjectsWithTag(ignoreCollisionTags[t]);
            }
            catch (UnityException)
            {
                // 프로젝트에 없는 태그면 건너뜀
                continue;
            }

            for (int i = 0; i < targets.Length; i++)
            {
                Collider2D[] targetColliders = targets[i].GetComponentsInChildren<Collider2D>();

                for (int c = 0; c < targetColliders.Length; c++)
                {
                    for (int s = 0; s < solidColliders.Length; s++)
                    {
                        Physics2D.IgnoreCollision(solidColliders[s], targetColliders[c], true);
                    }
                }
            }
        }
    }

    //============== 자석 효과 ==============

    private void Update()
    {
        if (!useMagnet || collected || player == null)
            return;

        if (!CanPickup())
            return;

        float distance = Vector2.Distance(transform.position, player.position);

        if (!magnetActive && distance <= magnetRange)
            StartMagnet();

        if (!magnetActive)
            return;

        transform.position = Vector2.MoveTowards(
            transform.position,
            player.position,
            magnetSpeed * Time.deltaTime
        );
    }

    // 자석 시작: 물리 영향을 끊어서 플레이어를 밀지 않게 함
    private void StartMagnet()
    {
        magnetActive = true;

        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
        rb.bodyType = RigidbodyType2D.Kinematic;

        // 바닥용 콜라이더는 끔 (먹는 트리거 콜라이더는 그대로 유지)
        for (int i = 0; i < solidColliders.Length; i++)
            solidColliders[i].enabled = false;
    }

    //============== 획득 처리 ==============

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryCollect(other);
    }

    // 딜레이 중에 겹쳐 있던 경우도 딜레이가 끝나면 먹을 수 있게
    private void OnTriggerStay2D(Collider2D other)
    {
        TryCollect(other);
    }

    private void TryCollect(Collider2D other)
    {
        if (collected)
            return;

        if (!CanPickup())
            return;

        if (!other.CompareTag(playerTag))
            return;

        if (CurrencyManager.Instance == null)
        {
            Debug.LogWarning($"[{name}] CurrencyManager를 찾을 수 없어 코인을 지급할 수 없습니다.");
            return;
        }

        collected = true;

        CurrencyManager.Instance.AddCoin(value);

        Debug.Log($"[{name}] 코인 획득: +{value}");

        Destroy(gameObject);
    }

    private bool CanPickup()
    {
        return Time.time >= spawnTime + pickupDelay;
    }
}