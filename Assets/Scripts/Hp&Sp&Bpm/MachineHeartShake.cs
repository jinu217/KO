using UnityEngine;

// MachineHeartShake
// - 5단계 기계 BPM 심장 이미지를 기계 심장 박동 소리에 맞춰 흔듦
// - 커졌다 작아지는(scale) 박동은 쓰지 않고, 위치와 회전만 흔듦
// - 박동 순간에 크게 흔들렸다가 빠르게 잦아듦 (단계가 높을수록 더 세고 빠르게 떨림)
// - 기계장비가 startMachineCount개 이상일 때만 동작
[RequireComponent(typeof(RectTransform))]
public class MachineHeartShake : MonoBehaviour
{
    //============== 단계별 흔들림 설정 ==============
    [System.Serializable]
    public class ShakeSetting
    {
        [Tooltip("박동 순간의 위치 흔들림 크기 (UI 단위, 픽셀 정도)")]
        public float positionAmount = 3f;

        [Tooltip("박동 순간의 회전 흔들림 크기 (도)")]
        public float rotationAmount = 2f;

        [Tooltip("흔들리는 속도 (클수록 빠르게 떨림)")]
        public float speed = 35f;
    }
    //===============================================

    //============== 연결 ==============
    [Header("연결")]
    [Tooltip("비워두면 씬에서 자동으로 찾습니다.")]
    public PlayerStatus playerStatus;
    //=================================

    //============== 동작 조건 ==============
    [Header("동작 조건")]
    [Tooltip("기계장비가 이 개수 이상일 때 흔들립니다.")]
    public int startMachineCount = 5;
    //======================================

    //============== 박동 연동 ==============
    [Header("박동 연동")]
    [Tooltip("두 번째 박동의 흔들림 세기 비율 (1 = 첫 번째 박동과 같은 세기)")]
    [Range(0f, 1f)] public float secondBeatStrength = 0.7f;

    [Tooltip("박동 후 흔들림이 잦아드는 속도 (클수록 짧고 날카롭게 끝남)")]
    public float beatDecay = 14f;

    [Tooltip("박동이 없을 때도 유지할 흔들림 비율 (0 = 박동할 때만 흔들림, 0.2 = 평소에도 살짝 떨림)")]
    [Range(0f, 1f)] public float idleRatio = 0f;
    //=======================================

    //============== 단계별 값 (A, B, C, D 순서) ==============
    [Header("단계별 흔들림 (0=A, 1=B, 2=C, 3=D)")]
    public ShakeSetting[] shakeSettings = new ShakeSetting[]
    {
        new ShakeSetting { positionAmount = 2.5f, rotationAmount = 1.5f, speed = 30f }, // A 안정
        new ShakeSetting { positionAmount = 3.5f, rotationAmount = 2.5f, speed = 36f }, // B 긴장
        new ShakeSetting { positionAmount = 5.0f, rotationAmount = 3.5f, speed = 42f }, // C 위험
        new ShakeSetting { positionAmount = 6.5f, rotationAmount = 5.0f, speed = 50f }, // D 폭주
    };

    [Tooltip("단계가 바뀔 때 흔들림 세기가 부드럽게 변하는 속도 (클수록 빠름)")]
    public float changeSpeed = 6f;
    //=========================================================

    private RectTransform rect;
    private Vector2 basePosition;
    private Quaternion baseRotation;

    private float currentPosition;
    private float currentRotation;
    private float currentSpeed;
    private float phase;
    private float kick;          // 박동 순간 1 → 0으로 잦아드는 값
    private bool isReset = true;

    void Awake()
    {
        rect = GetComponent<RectTransform>();
    }

    void OnEnable()
    {
        // 켜질 때의 위치/회전을 기준으로 삼음
        basePosition = rect.anchoredPosition;
        baseRotation = rect.localRotation;

        currentPosition = 0f;
        currentRotation = 0f;
        currentSpeed = 0f;
        kick = 0f;
        isReset = true;

        // 기계 심장 박동 알림 받기
        HeartbeatAudio.OnMachineBeat += HandleMachineBeat;
    }

    void Start()
    {
        if (playerStatus == null)
            playerStatus = FindFirstObjectByType<PlayerStatus>();
    }

    //============== 박동 알림 받음 ==============
    void HandleMachineBeat(bool second)
    {
        if (!IsActive()) return;

        float strength = second ? secondBeatStrength : 1f;

        // 이미 더 큰 흔들림이 남아 있으면 덮어쓰지 않음
        kick = Mathf.Max(kick, strength);

        // 박동마다 흔들리는 방향이 달라지도록 위상을 건너뜀
        phase += Random.Range(5f, 50f);
    }
    //==========================================

    bool IsActive()
    {
        if (playerStatus == null) return false;

        int count = EndingManager.Instance != null
            ? EndingManager.Instance.MachineEquipmentCount
            : 0;

        return count >= startMachineCount;
    }

    void Update()
    {
        bool active = IsActive();

        float targetPosition = 0f;
        float targetRotation = 0f;
        float targetSpeed = currentSpeed;

        //============== 단계별 목표 세기 ==============
        if (active && shakeSettings != null && shakeSettings.Length > 0)
        {
            int idx = Mathf.Clamp(RankToIndex(playerStatus.GetBPMRank()), 0, shakeSettings.Length - 1);
            ShakeSetting s = shakeSettings[idx];

            targetPosition = s.positionAmount;
            targetRotation = s.rotationAmount;
            targetSpeed = s.speed;
        }
        //============================================

        // Time.deltaTime을 쓰므로 일시정지(timeScale 0) 중에는 멈춥니다.
        float k = 1f - Mathf.Exp(-changeSpeed * Time.deltaTime);

        currentPosition = Mathf.Lerp(currentPosition, targetPosition, k);
        currentRotation = Mathf.Lerp(currentRotation, targetRotation, k);
        currentSpeed = Mathf.Lerp(currentSpeed, targetSpeed, k);

        //============== 박동 흔들림 잦아들기 ==============
        kick *= Mathf.Exp(-beatDecay * Time.deltaTime);

        if (kick < 0.001f)
            kick = 0f;

        float envelope = active
            ? idleRatio + (1f - idleRatio) * kick
            : 0f;
        //================================================

        // 흔들림이 거의 없으면 원래 자리로 돌리고 끝
        if (envelope < 0.001f)
        {
            if (!isReset)
                ResetTransform();

            return;
        }

        isReset = false;

        //============== 흔들림 적용 ==============
        // 속도가 바뀌어도 값이 튀지 않도록 phase를 누적해서 사용
        phase += Time.deltaTime * currentSpeed;

        float x = (Mathf.PerlinNoise(phase, 0.1f) - 0.5f) * 2f;
        float y = (Mathf.PerlinNoise(phase, 7.3f) - 0.5f) * 2f;
        float r = (Mathf.PerlinNoise(phase, 13.7f) - 0.5f) * 2f;

        rect.anchoredPosition = basePosition + new Vector2(x, y) * (currentPosition * envelope);
        rect.localRotation = baseRotation * Quaternion.Euler(0f, 0f, r * currentRotation * envelope);
        //========================================
    }

    //============== 꺼질 때 알림 해제 + 원래 자리로 복구 ==============
    void OnDisable()
    {
        HeartbeatAudio.OnMachineBeat -= HandleMachineBeat;

        if (rect != null)
            ResetTransform();
    }

    void ResetTransform()
    {
        rect.anchoredPosition = basePosition;
        rect.localRotation = baseRotation;
        isReset = true;
    }
    //==============================================================

    static int RankToIndex(string rank)
    {
        switch (rank)
        {
            case "A": return 0;
            case "B": return 1;
            case "C": return 2;
            case "D": return 3;
            default: return 0;
        }
    }
}