using UnityEngine;

public enum BpmRank
{
    A,
    B,
    C,
    D
}

public class PlayerStatus : MonoBehaviour
{
    [SerializeField] private PlayerController playerController;

    private const float MinBpm = 91f;
    public const float MinimumBpm = MinBpm;
    private const float BpmRankAUpper = 128f;
    private const float BpmRankBUpper = 168f;
    private const float BpmRankCUpper = 202f;

    [Header("HP")]
    [Tooltip("현재 체력")]
    public float currentHp = 60f;
    [Tooltip("최대 체력 (사용하는지 모름)")]
    public float maxHp => playerController != null ? playerController.Stats.maxHp : 60f;

    [Header("SP")]
    [Tooltip("현재 SP")]
    public float currentSp = 100f;
    [Tooltip("최대 SP")]
    public float maxSp = 100.0f;
    [Tooltip("대쉬 필요 SP")]
    public int dashCost = 22;
    [Tooltip("C 구간 :: 대쉬 필요 SP")]
    public int feverDashCost = 18;

    [Header("SP Recovery")]
    [Tooltip("SP 자연 회복량")]
    public float spRecoverySpeed = 8.0f;
    [Tooltip("C 구간 :: SP 자연 회복량 추가 배율")]
    public float feverSpRecoveryMultiplier = 1.25f;
    [Tooltip("명상 중 SP 회복량 배율 (1 = BPM 감소 속도와 동일)")]
    public float meditationSpRecoveryScale = 1.8f;

    // ★ 추가: 명상 SP 회복 가속 설정 (BPM 가속과 별도로 조절 가능)
    [Tooltip("명상 시작 후 SP 회복이 빨라지기 전 대기 시간")]
    public float meditationSpDelay = 0.55f;
    [Tooltip("SP 회복 속도가 일반 회복에서 명상 최대 속도까지 올라가는 시간")]
    public float meditationSpRampTime = 0.8f;
    private float meditationSpTimer = 0f;

    [Tooltip("일반 몬스터 1마리 적중 시 회복 SP")]
    public float attackSpGainSingle = 2.0f;
    [Tooltip("일반 몬스터 2마리 이상 적중 시 회복 SP")]
    public float attackSpGainMultiple = 3.0f;
    [Tooltip("MidBoss 또는 MainBoss 몬스터 적중 시 회복 SP")]
    public float attackSpGainBoss = 4.0f;

    [Header("BPM")]
    [Tooltip("BPM")]
    public float currentBpm = MinBpm;

    [Header("BPM Gain")]
    [Tooltip("공격 1회 사용 시 증가하는 BPM")]
    public float attackBpmGain = 5.5f;
    [Tooltip("대시 1회 사용 시 증가하는 BPM")]
    public float dashBpmGain = 8.0f;
    [Tooltip("C 구간 :: 공격/대시 BPM 증가량 추가 배율")]
    public float feverBpmGainMultiplier = 1.12f;

    [Header("BPM Decay")]
    [Tooltip("BPM 자연 감소량")]
    public float bpmDecreaseSpeed = 3.0f;
    [Tooltip("C 구간 :: BPM 자연 감소량 추가 배율")]
    public float feverBpmDecayMultiplier = 1.1f;

    [Header("Meditation")]
    [Tooltip("현재 명상 중 여부")]
    public bool isMeditating = false;
    [Tooltip("명상 중 추가 BPM 감소량")]
    public float meditateDecreaseSpeed = 8.0f;
    [Tooltip("명상 시작 후 BPM 감소를 시작하기 전 대기 시간")]
    public float meditationBpmDelay = 0.55f;
    [Tooltip("BPM 감소 속도가 0에서 최대값까지 올라가는 시간")]
    public float meditationBpmRampTime = 0.8f;
    private float meditationBpmTimer = 0f;

    [Header("BPM Lock Potion")]
    [Tooltip("true이면 BPM을 lockedBpm 값으로 고정")]
    public bool bpmLocked = false;
    [Tooltip("BPM 고정 남은 시간")]
    public float bpmLockTimer = 0f;
    [Tooltip("BPM 고정 중 유지할 BPM 값")]
    public float lockedBpm = MinBpm;

    [Header("BPM Rank Buffs")]
    [Tooltip("B/C 구간 :: 공격력 추가 배율")]
    public float tensionAttackDamageMultiplier = 1.12f;
    [Tooltip("B/C 구간 :: 대시 속도 추가 배율")]
    public float tensionDashSpeedMultiplier = 1.1f;
    [Tooltip("B/C 구간 :: 대시 거리 추가 배율")]
    public float tensionDashDistanceMultiplier = 1.08f;
    [Tooltip("C 구간 :: 공격속도 추가 배율")]
    public float feverAttackSpeedMultiplier = 1.1f;
    [Tooltip("C 구간 :: 이동속도 추가 배율")]
    public float feverMoveSpeedMultiplier = 1.1f;

    [Header("Exhaustion")]
    [Tooltip("탈진 :: 행동 불능 시간")]
    public float exhaustedFullStopDuration = 0.65f;
    [Tooltip("탈진 :: 공격/대시가 막히고 이동속도가 감소하는 시간")]
    public float exhaustedImpairDuration = 2.0f;
    [Tooltip("탈진 :: BPM을 91로 되돌리고 탈진을 해제하는 시간")]
    public float exhaustedResetDelay = 3.0f;
    [Tooltip("탈진 :: 이동속도에 곱해지는 배율")]
    public float exhaustedMoveSpeedMultiplier = 0.55f;

    private bool isExhausted;
    private float exhaustedTimer;

    private void Awake()
    {
        if (playerController == null)
            playerController = GetComponent<PlayerController>();
    }

    //============== 기계 심장 상태 확인 ==============
    private bool IsMachineHeart()
    {
        return EndingManager.Instance != null &&
            EndingManager.Instance.MachineEquipmentCount >= 5;
    }
    //================================================

    public BpmRank CurrentBpmRank
    {
        get
        {
            if (isExhausted || (!IsMachineHeart() && currentBpm > BpmRankCUpper))
                return BpmRank.D;

            if (currentBpm <= BpmRankAUpper)
                return BpmRank.A;

            if (currentBpm <= BpmRankBUpper)
                return BpmRank.B;

            return BpmRank.C;
        }
    }

    public bool IsExhausted => isExhausted;
    public float ExhaustionElapsed => exhaustedTimer;

    public void RestoreExhaustion(bool wasExhausted, float elapsed)
    {
        isExhausted = false;
        exhaustedTimer = 0f;
        if (IsMachineHeart() || (!wasExhausted && currentBpm <= BpmRankCUpper)) return;

        // Old saves contain only BPM; normalize those into the correct state as well.
        isExhausted = true;
        exhaustedTimer = float.IsNaN(elapsed) ? 0f : Mathf.Clamp(elapsed, 0f, exhaustedResetDelay);
        bpmLocked = false;
        if (exhaustedTimer >= exhaustedResetDelay)
        {
            currentBpm = MinBpm;
            isExhausted = false;
            exhaustedTimer = 0f;
        }
    }
    public bool IsExhaustedFullStop => isExhausted && exhaustedTimer < exhaustedFullStopDuration;
    public bool IsExhaustedImpaired => isExhausted && exhaustedTimer < exhaustedImpairDuration;
    public bool CanMove => !IsExhaustedFullStop;
    public bool CanAttackOrDash => !IsExhaustedImpaired;

    public float AttackDamageMultiplier
        => CurrentBpmRank == BpmRank.B || CurrentBpmRank == BpmRank.C ? tensionAttackDamageMultiplier : 1f;

    public float AttackSpeedMultiplier
        => CurrentBpmRank == BpmRank.C ? feverAttackSpeedMultiplier : 1f;

    public float MoveSpeedMultiplier
    {
        get
        {
            if (IsExhaustedFullStop)
                return 0f;

            if (IsExhaustedImpaired)
                return exhaustedMoveSpeedMultiplier;

            return CurrentBpmRank == BpmRank.C ? feverMoveSpeedMultiplier : 1f;
        }
    }

    public float DashSpeedMultiplier
        => CurrentBpmRank == BpmRank.B || CurrentBpmRank == BpmRank.C ? tensionDashSpeedMultiplier : 1f;

    public float DashDistanceMultiplier
        => CurrentBpmRank == BpmRank.B || CurrentBpmRank == BpmRank.C ? tensionDashDistanceMultiplier : 1f;

    private float BpmGainMultiplier
        => CurrentBpmRank == BpmRank.C ? feverBpmGainMultiplier : 1f;

    private void Update()
    {
        HandleExhaustion();
        HandleBPMDecrease();
        UpdateMeditationSpTimer();   // ★ 추가
        RecoverSP();
    }

    public void Damage(int value)
    {
        currentHp -= value;

        if (currentHp < 0)
            currentHp = 0;
    }

    public void Heal(int value)
    {
        currentHp += value;

        if (currentHp > maxHp)
            currentHp = maxHp;
    }

    //============== 명상 BPM 램프 값 (0 → 1) ==============
    // 명상 시작 후 대기 시간 동안은 0, 이후 램프 시간에 걸쳐 부드럽게 1까지 증가
    private float GetMeditationRamp()
    {
        if (!isMeditating || meditationBpmTimer < meditationBpmDelay)
            return 0f;

        float rampElapsed = meditationBpmTimer - meditationBpmDelay;
        float rampT = Mathf.Clamp01(rampElapsed / Mathf.Max(0.0001f, meditationBpmRampTime));

        return Mathf.SmoothStep(0f, 1f, rampT);
    }

    //============== 명상 SP 타이머 ==============
    // ★ 추가: 명상 중에만 시간이 흐르고, 명상이 끝나면 초기화
    // BPM 타이머와 분리되어 있어 BPM 고정 포션/탈진 중에도 정상 동작
    private void UpdateMeditationSpTimer()
    {
        if (isMeditating)
            meditationSpTimer += Time.deltaTime;
        else
            meditationSpTimer = 0f;
    }

    //============== 명상 SP 램프 값 (0 → 1) ==============
    // ★ 추가: 대기 시간 동안 0, 이후 램프 시간에 걸쳐 부드럽게 1까지 증가
    private float GetMeditationSpRamp()
    {
        if (!isMeditating || meditationSpTimer < meditationSpDelay)
            return 0f;

        float rampElapsed = meditationSpTimer - meditationSpDelay;
        float rampT = Mathf.Clamp01(rampElapsed / Mathf.Max(0.0001f, meditationSpRampTime));

        return Mathf.SmoothStep(0f, 1f, rampT);
    }

    //============== 명상 중 SP 회복 최대 속도 ==============
    // 램프가 끝났을 때의 속도 = (기본 BPM 감소 + 명상 BPM 감소) × scale
    private float GetMeditationSpTargetRate()
    {
        float decayMultiplier = CurrentBpmRank == BpmRank.C ? feverBpmDecayMultiplier : 1f;

        return (bpmDecreaseSpeed * decayMultiplier + meditateDecreaseSpeed)
             * meditationSpRecoveryScale;
    }

    //============== SP 자연 회복 ==============
    private void RecoverSP()
    {
        if (currentSp < maxSp)
        {
            // 일반 회복 속도 (C 구간 배율 포함)
            float recoveryMultiplier = CurrentBpmRank == BpmRank.C ? feverSpRecoveryMultiplier : 1f;
            float recoverPerSecond = spRecoverySpeed * recoveryMultiplier;

            // 명상 중: 일반 회복 속도에서 최대 속도까지 점진적으로 증가
            if (isMeditating)
            {
                recoverPerSecond = Mathf.Lerp(
                    recoverPerSecond,
                    GetMeditationSpTargetRate(),
                    GetMeditationSpRamp()
                );
            }

            currentSp += recoverPerSecond * Time.deltaTime;

            if (currentSp > maxSp)
                currentSp = maxSp;
        }
    }

    public void RecoverSPInstant(float amount)
    {
        if (amount <= 0f)
            return;

        currentSp += amount;

        if (currentSp > maxSp)
            currentSp = maxSp;
    }

    public void OnAttackHit(int hitCount, bool hitBoss)
    {
        if (hitCount <= 0)
            return;

        if (hitBoss)
        {
            RecoverSPInstant(attackSpGainBoss);
            return;
        }

        RecoverSPInstant(hitCount >= 2 ? attackSpGainMultiple : attackSpGainSingle);
    }

    //============== BPM 증가 ==============
    public void AddBPM(float amount)
    {
        if (isExhausted)
            return;

        // 기계장비 개수에 따라 BPM 증가량 감소
        float multiplier = GetBpmIncreaseMultiplier();

        currentBpm += amount * multiplier;

        if (currentBpm > 220f)
            currentBpm = 220f;

        // 기계 심장이 아닐 때만 탈진 발생
        if (!IsMachineHeart() && currentBpm > BpmRankCUpper)
            StartExhaustion();
    }

    //============== BPM 감소 ==============
    public void ReduceBPM(float amount)
    {
        if (amount <= 0f)
            return;

        // 탈진 중에는 BPM을 변경하지 않음
        if (isExhausted)
            return;

        currentBpm -= amount;

        if (currentBpm < MinBpm)
            currentBpm = MinBpm;
    }

    //============== BPM 지속 감소(명상) ==============
    public void ReduceBPMOverTime(float amountPerSecond)
    {
        if (amountPerSecond <= 0f)
            return;

        if (isExhausted)
            return;

        ReduceBPM(amountPerSecond * Time.deltaTime);
    }

    private void HandleBPMDecrease()
    {
        if (isExhausted)
            return;

        if (bpmLocked)
        {
            currentBpm = lockedBpm;
            bpmLockTimer -= Time.deltaTime;

            if (bpmLockTimer <= 0)
                bpmLocked = false;

            return;
        }

        //============== 기본 BPM 감소 ==============
        if (currentBpm > MinBpm)
        {
            float decayMultiplier = CurrentBpmRank == BpmRank.C ? feverBpmDecayMultiplier : 1f;
            ReduceBPMOverTime(bpmDecreaseSpeed * decayMultiplier);
        }

        //============== 명상 BPM 감소 ==============
        if (isMeditating)
        {
            meditationBpmTimer += Time.deltaTime;

            ReduceBPMOverTime(
                meditateDecreaseSpeed * GetMeditationRamp()
            );
        }
        else
        {
            // 명상이 끝나면 다음 명상을 위해 초기화
            meditationBpmTimer = 0f;
        }
    }

    public string GetBPMRank()
    {
        return CurrentBpmRank.ToString();
    }

    public void OnAttack()
    {
        if (!bpmLocked)
            AddBPM(attackBpmGain * BpmGainMultiplier);
    }

    public bool OnDash()
    {
        int currentDashCost = CurrentBpmRank == BpmRank.C ? feverDashCost : dashCost;

        if (currentSp < currentDashCost)
            return false;

        currentSp -= currentDashCost;

        if (!bpmLocked)
            AddBPM(dashBpmGain * BpmGainMultiplier);

        return true;
    }

    public void TakeDamage(float damage, Vector2 hitPoint)
    {
        float previousHp = currentHp;
        currentHp -= damage;
        if (currentHp < previousHp)
        {
            if (CombatSound.IsApplyingTrapDamage)
                AudioManager.Instance?.PlayWorldSound(WorldSoundId.TrapHurt);
            else if (currentHp > 0f)
                CombatSound.Play(CombatSoundId.PlayerHurt);
        }

        if (currentHp < 0f)
            currentHp = 0f;

        Debug.Log("HP: " + currentHp);
    }

    //============== 탈진 시작 ==============
    private void StartExhaustion()
    {
        // 기계 심장 상태에서는 탈진하지 않음
        if (IsMachineHeart())
            return;

        isExhausted = true;
        exhaustedTimer = 0f;
        bpmLocked = false;
    }

    //============== 탈진 처리 ==============
    private void HandleExhaustion()
    {
        // 기계장비 5개가 되면 기존 탈진도 즉시 해제
        if (IsMachineHeart())
        {
            if (isExhausted)
            {
                isExhausted = false;
                exhaustedTimer = 0f;
            }

            return;
        }

        if (!isExhausted)
            return;

        exhaustedTimer += Time.deltaTime;

        if (exhaustedTimer >= exhaustedResetDelay)
        {
            currentBpm = MinBpm;
            isExhausted = false;
            exhaustedTimer = 0f;
        }
    }

    //============== 기계장비 BPM 증가량 감소 ==============
    private float GetBpmIncreaseMultiplier()
    {
        if (IsMachineHeart())
            return 1f;

        int machineCount = EndingManager.Instance != null
            ? EndingManager.Instance.MachineEquipmentCount
            : 0;

        switch (machineCount)
        {
            case 1: return 0.95f;
            case 2: return 0.85f;
            case 3: return 0.70f;
            case 4: return 0.50f;
            default: return 1f;
        }
    }
}
