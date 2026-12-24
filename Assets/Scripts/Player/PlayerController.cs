using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// [플레이어]
// - 이동/점프/대쉬/하향점프/강화하강/공격/피격/인벤토리/포션을 담당하는 플레이어 컨트롤러
// - 일반 몹/중간보스/메인보스 모두에게 공격 적용 가능, 보스 검기 등 특수 패턴은 무적 무시 데미지 처리
// - 세이브시 플레이어 정보를 세이브데이터에 넘김

// 플레이어가 장착 가능한 무기 종류
public enum WeaponType
{
    Sword,
    Blunt,
    Dagger,
    Axe,
    Scythe
}

[DisallowMultipleComponent]
public class PlayerRuntimeState : MonoBehaviour
{
    [Header("Player Components")]
    [SerializeField] private PlayerStatus status;
    [SerializeField] private Inventory inventory;
    [SerializeField] private EquipmentManager equipment;
    [SerializeField] private PotionBag potionBag;
    [SerializeField] private CurrencyManager currency;

    private void Awake()
    {
        CacheComponents();
    }

    public void Capture()
    {
        if (SaveData.Instance == null)
            return;

        CacheComponents();
        RunData run = SaveData.Instance.run;

        if (status != null)
        {
            run.hp = status.currentHp;
            run.maxHp = status.maxHp;
            run.sp = status.currentSp;
            run.bpm = status.currentBpm;
            run.exhausted = status.IsExhausted;
            run.exhaustedElapsed = status.ExhaustionElapsed;
        }

        run.inventoryItemIds ??= new List<int>();
        run.inventoryItemIds.Clear();
        if (inventory != null)
        {
            foreach (InventorySlot slot in inventory.items)
            {
                if (slot?.item != null)
                    run.inventoryItemIds.Add(slot.item.id);
            }
        }

        if (equipment != null)
        {
            run.weaponItemId = GetItemId(equipment.weaponSlot);
            run.handItemId = GetItemId(equipment.handSlot);
            run.headItemId = GetItemId(equipment.headSlot);
            run.bodyItemId = GetItemId(equipment.bodySlot);
            run.footItemId = GetItemId(equipment.footSlot);
        }

        if (potionBag != null)
        {
            run.healPotionCount = potionBag.healPotionCount;
            run.bpmPotionCount = potionBag.bpmPotionCount;
        }

        if (currency != null)
            run.coin = currency.coin;

        run.currentScene = SceneManager.GetActiveScene().name;
        run.initialized = true;
        SaveData.Instance.isLoaded = true;
    }

    public void Restore()
    {
        if (SaveData.Instance == null || !SaveData.Instance.run.initialized)
            return;

        CacheComponents();
        RunData run = SaveData.Instance.run;

        if (status != null)
        {
            status.currentHp = Mathf.Clamp(run.hp, 0f, status.maxHp);
            status.currentSp = Mathf.Clamp(run.sp, 0f, status.maxSp);
            status.currentBpm = Mathf.Clamp(run.bpm, 91f, 220f);
        }

        if (inventory != null)
        {
            List<ItemData> restoredItems = new List<ItemData>();
            foreach (int itemId in run.inventoryItemIds ?? new List<int>())
            {
                ItemData item = SaveData.Instance.GetItemById(itemId);
                if (item != null)
                    restoredItems.Add(item);
            }
            inventory.ReplaceItems(restoredItems);
        }

        if (equipment != null)
        {
            ItemData weapon = SaveData.Instance.GetItemById(run.weaponItemId);
            ItemData hand = SaveData.Instance.GetItemById(run.handItemId);
            ItemData head = SaveData.Instance.GetItemById(run.headItemId);
            ItemData body = SaveData.Instance.GetItemById(run.bodyItemId);
            ItemData foot = SaveData.Instance.GetItemById(run.footItemId);

            equipment.RestoreEquipment(weapon, hand, head, body, foot);

            if (status != null)
            {
                status.currentHp = Mathf.Clamp(run.hp, 0f, status.maxHp);
            }
        }

        if (potionBag != null)
        {
            potionBag.healPotionCount = run.healPotionCount;
            potionBag.bpmPotionCount = run.bpmPotionCount;
        }

        if (currency != null)
            currency.coin = run.coin;

        // Equipment must be restored first: five machine parts disable exhaustion.
        status?.RestoreExhaustion(run.exhausted, run.exhaustedElapsed);
    }

    private void CacheComponents()
    {
        if (status == null) status = GetComponent<PlayerStatus>();
        if (inventory == null) inventory = GetComponent<Inventory>();
        if (equipment == null) equipment = GetComponent<EquipmentManager>();
        if (potionBag == null) potionBag = GetComponent<PotionBag>();
        if (currency == null) currency = GetComponent<CurrencyManager>();
    }

    private static int GetItemId(EquipmentSlot slot)
    {
        ItemData item = slot != null ? slot.GetItem() : null;
        return item != null ? item.id : -1;
    }
}

public class PlayerController : MonoBehaviour, IDamageable
{
    [Header("Player Stats")]
    [SerializeField] private PlayerStats baseStats = new PlayerStats();
    [SerializeField] private PlayerStats stats = new PlayerStats();

    public PlayerStats Stats => stats;

    private bool persistentUpgradesApplied;

    // 샤먼 '속도' 강화 1회량에 곱해 이동속도 증가량을 만든다. (0.05 → 공속 +0.05, 이속 +0.25)
    private const float SpeedUpgradeMoveSpeedScale = 5f;

    private void ApplyPersistentUpgrades()
    {
        if (SaveData.Instance == null || persistentUpgradesApplied)
            return;

        persistentUpgradesApplied = true;
        PersistentData persistent = SaveData.Instance.persistent;
        baseStats.attackDamage += persistent.bonusAttackDamage;
        baseStats.maxHp += persistent.bonusMaxHp;
        baseStats.attackSpeed += persistent.bonusAttackSpeed;
        baseStats.moveSpeed += persistent.bonusMoveSpeed;
        if (persistent.doubleJumpUpgradeCount > 0)
            baseStats.maxJumpCount = Mathf.Max(baseStats.maxJumpCount, 2);
        availableDashCount = MaxDashCount;
        RecalculateCurrentEquipmentStats();
    }

    public void PurchasePersistentUpgrade(ShamanUpgradeType upgradeType, float amountPerPurchase, int purchaseCount)
    {
        if (amountPerPurchase <= 0f || purchaseCount <= 0)
            return;

        float amount = amountPerPurchase * purchaseCount;
        float previousMaxHp = stats.maxHp;
        PersistentData persistent = SaveData.Instance != null ? SaveData.Instance.persistent : null;

        switch (upgradeType)
        {
            case ShamanUpgradeType.AttackDamage:
                baseStats.attackDamage += amount;
                if (persistent != null) persistent.bonusAttackDamage += amount;
                break;
            case ShamanUpgradeType.MaxHp:
                baseStats.maxHp += amount;
                if (persistent != null) persistent.bonusMaxHp += amount;
                break;
            case ShamanUpgradeType.Speed:
                // 공격속도(기준 1)와 이동속도(기준 약 5)를 같은 비율로 올린다.
                float moveSpeedAmount = amount * SpeedUpgradeMoveSpeedScale;
                baseStats.attackSpeed += amount;
                baseStats.moveSpeed += moveSpeedAmount;
                if (persistent != null)
                {
                    persistent.bonusAttackSpeed += amount;
                    persistent.bonusMoveSpeed += moveSpeedAmount;
                }
                break;
            case ShamanUpgradeType.DashCount:
                int dashIncrease = Mathf.Max(1, Mathf.RoundToInt(amount));
                if (persistent != null) persistent.bonusDashCount += dashIncrease;
                availableDashCount += dashIncrease;
                break;
            case ShamanUpgradeType.DashCooldownReduction:
                if (persistent != null)
                    persistent.dashCooldownReduction = Mathf.Clamp(persistent.dashCooldownReduction + amount, 0f, 0.8f);
                break;
            case ShamanUpgradeType.StartingCoin:
                if (persistent != null)
                    persistent.startingCoinBonus += Mathf.Max(1, Mathf.RoundToInt(amount));
                break;
            case ShamanUpgradeType.DoubleJump:
                int extraJumps = Mathf.Max(0, 2 - baseStats.maxJumpCount);
                baseStats.maxJumpCount += extraJumps;
                currentJumpCount += extraJumps;
                break;
            case ShamanUpgradeType.EquipmentRerollCount:
                if (persistent != null)
                    persistent.equipmentRerollBonus += Mathf.Max(1, Mathf.RoundToInt(amount));
                break;
        }

        RecordPersistentUpgradePurchaseCount(upgradeType, purchaseCount);

        RecalculateCurrentEquipmentStats();

        if (playerStatus != null && stats.maxHp > previousMaxHp)
            playerStatus.currentHp = Mathf.Min(playerStatus.currentHp + (stats.maxHp - previousMaxHp), stats.maxHp);
    }

    public int GetPersistentUpgradePurchaseCount(ShamanUpgradeType upgradeType)
    {
        if (SaveData.Instance == null)
            return 0;

        PersistentData persistent = SaveData.Instance.persistent;
        return upgradeType switch
        {
            ShamanUpgradeType.AttackDamage => persistent.attackDamageUpgradeCount,
            ShamanUpgradeType.MaxHp => persistent.maxHpUpgradeCount,
            ShamanUpgradeType.Speed => persistent.attackSpeedUpgradeCount,
            ShamanUpgradeType.DashCount => persistent.dashCountUpgradeCount,
            ShamanUpgradeType.DashCooldownReduction => persistent.dashCooldownUpgradeCount,
            ShamanUpgradeType.DoubleJump => persistent.doubleJumpUpgradeCount,
            ShamanUpgradeType.StartingCoin => persistent.startingCoinUpgradeCount,
            ShamanUpgradeType.EquipmentRerollCount => persistent.equipmentRerollUpgradeCount,
            _ => 0
        };
    }

    private void RecordPersistentUpgradePurchaseCount(ShamanUpgradeType upgradeType, int purchaseCount)
    {
        if (SaveData.Instance == null)
            return;

        PersistentData persistent = SaveData.Instance.persistent;
        switch (upgradeType)
        {
            case ShamanUpgradeType.AttackDamage: persistent.attackDamageUpgradeCount += purchaseCount; break;
            case ShamanUpgradeType.MaxHp: persistent.maxHpUpgradeCount += purchaseCount; break;
            case ShamanUpgradeType.Speed: persistent.attackSpeedUpgradeCount += purchaseCount; break;
            case ShamanUpgradeType.DashCount: persistent.dashCountUpgradeCount += purchaseCount; break;
            case ShamanUpgradeType.DashCooldownReduction: persistent.dashCooldownUpgradeCount += purchaseCount; break;
            case ShamanUpgradeType.DoubleJump: persistent.doubleJumpUpgradeCount = 1; break;
            case ShamanUpgradeType.StartingCoin: persistent.startingCoinUpgradeCount += purchaseCount; break;
            case ShamanUpgradeType.EquipmentRerollCount: persistent.equipmentRerollUpgradeCount += purchaseCount; break;
        }
    }

    private void RecalculateCurrentEquipmentStats()
    {
        EquipmentManager equipment = GetComponent<EquipmentManager>();
        if (equipment != null)
            equipment.RefreshStats();
        else
            stats.CopyFrom(baseStats);
    }

    public void RecalculateEquipmentStats(params ItemData[] equippedItems)
    {
        stats.CopyFrom(baseStats);

        if (equippedItems != null)
        {
            foreach (ItemData item in equippedItems)
                stats.Add(item);
        }

        // 기본 능력치 복사로 목표 높이 기반 점프력이 초기화되지 않게 다시 계산한다.
        if (useCalculatedJumpForce && originalGravity > 0f)
            stats.jumpForce = CalculateJumpForceFromTiles();

        if (playerStatus != null)
        {
            playerStatus.currentHp = Mathf.Min(playerStatus.currentHp, playerStatus.maxHp);
        }
    }

    // -------------------- 컴포넌트/입력 --------------------
    private Rigidbody2D rb;        // 플레이어 물리 제어
    [SerializeField] private Animator animator;   // 애니메이션 파라미터 갱신용
    private Vector2 moveInput;     // Input System에서 받은 이동 입력
    private bool isKeyboardControlPaused;
    private bool pauseMenuInputBlocked;
    private bool tutorialBookInputBlocked;
    private bool IsControlBlocked => isKeyboardControlPaused || pauseMenuInputBlocked || tutorialBookInputBlocked ||
        (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsTransitioning);

    public bool CanOpenTutorialBook => !IsControlBlocked && !isGameOver && !isInventoryOpen &&
        !ChestRewardPanel.IsAnyOpen && !ShopInteractionState.IsOpen;

    public void SetTutorialBookInputBlocked(bool blocked)
    {
        tutorialBookInputBlocked = blocked;
        if (!blocked) RefreshMoveInputAfterModal();
    }

    public void SetPauseMenuInputBlocked(bool blocked)
    {
        pauseMenuInputBlocked = blocked;
        if (!blocked) RefreshMoveInputAfterModal();
    }

    private void RefreshMoveInputAfterModal()
    {
        if (IsControlBlocked || isAutoMovingForward) return;
        var input = GetComponent<PlayerInput>();
        var action = input != null ? input.actions?.FindAction("Move", false) : null;
        if (action != null && action.enabled)
        {
            moveInput = action.ReadValue<Vector2>();
            if (action.activeControl?.device is Keyboard)
                moveInput.x = Mathf.Abs(moveInput.x) > .01f ? Mathf.Sign(moveInput.x) : 0f;
        }
    }
    private bool isAutoMovingForward;
    private float autoMoveDirection = 1f;
    private float autoMoveSpeed = 5f;

    // 애니메이터 파라미터 해시(문자열 비교보다 빠름)
    private static readonly int AnimMoveSpeed = Animator.StringToHash("MoveSpeed");
    private static readonly int AnimVerticalVelocity = Animator.StringToHash("VerticalVelocity");
    private static readonly int AnimJumpState = Animator.StringToHash("Base Layer.Jump");
    private static readonly int AnimIsGrounded = Animator.StringToHash("IsGrounded");
    private static readonly int AnimIsDownJumping = Animator.StringToHash("IsDownJumping");
    private static readonly int AnimAttack = Animator.StringToHash("Attack");
    private float empoweredLandingAnimationUntil;
    private bool HasPlungeParameter(string name, AnimatorControllerParameterType type)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return false;
        foreach (var p in animator.parameters) if (p.name == name && p.type == type) return true;
        return false;
    }
    private static readonly int AnimDash = Animator.StringToHash("Dash");

    // -------------------- 이동/점프 --------------------
    [Header("이동 및 점프 설정")]
    [Tooltip("타일 1칸의 월드 높이(기본 1유닛)")]
    public float tileHeight = 1f;
    [Tooltip("목표 점프 높이(타일 개수)")]
    public float jumpHeightInTiles = 3.55f;
    [Tooltip("true면 목표 타일 높이에 맞춰 점프 힘을 자동 계산")]
    public bool useCalculatedJumpForce = true;

    [Tooltip("점프 버튼을 빨리 떼면 상승 속도를 얼마나 줄일지(0~1)")]
    [Range(0.1f, 1f)] public float jumpCutMultiplier = 0.48f;
    [Tooltip("점프 버튼 유지 시 추가 상승이 적용되는 최대 시간")]
    public float maxJumpHoldTime = 0.14f;
    [Tooltip("점프 유지 중 중력을 얼마나 약하게 할지(낮을수록 더 높이 점프)")]
    [Range(0.1f, 1f)] public float jumpHoldGravityMultiplier = 0.65f;

    private int currentJumpCount;  // 남은 점프 횟수
    private bool isJumpHeld;       // 점프 버튼 유지 상태
    private float jumpHoldTimer;   // 점프 유지 타이머

    [Header("가속/감속 및 에어 컨트롤")]
    [Tooltip("저속에서의 지상 가속도")]
    public float groundAccelAtLowSpeed = 54.0f;
    [Tooltip("고속에서의 지상 가속도")]
    public float groundAccelAtHighSpeed = 28.0f;
    [Tooltip("저속에서의 지상 감속도")]
    public float groundDecelAtLowSpeed = 62.0f;
    [Tooltip("고속에서의 지상 감속도")]
    public float groundDecelAtHighSpeed = 18.0f;
    [Tooltip("저속에서의 공중 가속도")]
    public float airAccelAtLowSpeed = 28.0f;
    [Tooltip("고속에서의 공중 가속도")]
    public float airAccelAtHighSpeed = 14.0f;
    [Tooltip("저속에서의 공중 감속도")]
    public float airDecelAtLowSpeed = 18.0f;
    [Tooltip("고속에서의 공중 감속도")]
    public float airDecelAtHighSpeed = 10.0f;

    [Header("점프 판정 보정")]
    [Tooltip("발판에서 떨어진 직후에도 점프를 허용하는 시간")]
    public float coyoteTime = 0.12f;
    [Tooltip("공중 입력 점프를 착지 직후 실행하기 위해 보관하는 시간")]
    public float jumpBufferTime = 0.14f;

    private float coyoteTimer;
    private float jumpBufferTimer;
    private bool hasBurnedGroundJumpAfterCoyote;
    private bool wasGrounded;

    [Header("모서리 밀림 보정")]
    [Tooltip("머리 모서리 걸림 보정에 사용할 콜라이더(비우면 자동 탐색)")]
    public Collider2D bodyCollider;
    [Tooltip("머리 위 모서리 감지 거리")]
    public float cornerCorrectionCheckDistance = 0.08f;
    [Tooltip("모서리 보정 시 옆으로 밀어주는 거리")]
    public float cornerCorrectionPushX = 0.12f;
    [Tooltip("모서리 보정 연속 발동 간격")]
    public float cornerCorrectionCooldown = 0.05f;

    private float cornerCorrectionTimer;

    // -------------------- 대쉬 --------------------
    [Header("대쉬(Dash) 설정")]
    [Tooltip("대쉬 이동 거리")]
    public float dashDistance = 3.2f;
    [Tooltip("대쉬 이동 속도")]
    public float dashSpeed = 21.0f;
    [Tooltip("대쉬 쿨다운")]
    public float dashCooldown = 0.85f;

    private bool isDashing;          // 대쉬 중 여부
    private bool canDash = true;     // 대쉬 가능 여부
    private Coroutine dashRoutine;
    private int availableDashCount = 1;

    public int MaxDashCount => 1 + (SaveData.Instance != null
        ? Mathf.Max(0, SaveData.Instance.persistent.bonusDashCount)
        : 0);
    public int AvailableDashCount => availableDashCount;
    public bool IsDodging => isDashing;

    // PlayerMovementEffects가 읽는 이동 이펙트 인터페이스
    public event Action<float> MovementFXJump;
    public event Action<float> MovementFXDash;

    // 루트 스케일은 좌우 표시가 반전되어 있으므로 실제 진행 방향은 부호를 뒤집습니다.
    public float MovementFXDirection
    {
        get
        {
            float direction = Mathf.Sign(lastHorizontalDirection);
            if (Mathf.Approximately(direction, 0f))
                direction = transform.localScale.x < 0f ? 1f : -1f;
            return direction;
        }
    }

    public bool MovementFXWalking => enabled
        && isGrounded
        && Mathf.Abs(moveInput.x) > 0.01f
        && !attackMovementLocked && !isDashing && !isKnockback && !isMoveDelayed && !isMeditating
        && !isDownJumping && !isInventoryOpen && !IsControlBlocked
        && (playerStatus == null || playerStatus.CanMove)
        && !ChestRewardPanel.IsAnyOpen;

    public float EffectiveDashCooldown => dashCooldown * (1f - (SaveData.Instance != null
        ? Mathf.Clamp(SaveData.Instance.persistent.dashCooldownReduction, 0f, 0.8f)
        : 0f));

    // -------------------- 하향 점프 / 강화 하강 --------------------
    [Header("하향 점프(Down Jump) 설정")]
    [Tooltip("점프스루 발판 레이어(Ground2)")]
    public LayerMask thinFloorLayer;
    [Tooltip("강화 하강 판정용 연속 입력 허용 시간")]
    public float empoweredDownJumpWindow = 0.45f;
    [Tooltip("강화 하강 착지 충격 범위(사각형)")]
    public Vector2 empoweredDownJumpImpactSize = new Vector2(2.5f, 1.5f);
    [Tooltip("강화 하강 착지 충격 중심 오프셋")]
    public Vector2 empoweredDownJumpImpactOffset = Vector2.zero;
    [Tooltip("강화 하강 착지 충격 기본 데미지")]
    public float empoweredDownJumpDamage = 7.0f;
    [Tooltip("강화 하강 착지 거리 비례 데미지 계수(유닛당 추가 데미지)")]
    public float empoweredDownJumpDamagePerUnit = 1.2f;
    [Tooltip("강화 하강 착지 넉백 파워")]
    public float empoweredDownJumpKnockbackPower = 5.0f;
    [Tooltip("강화 하강 중 하강 속도 배율(일반 하강 대비)")]
    public float empoweredDownJumpFallSpeedMultiplier = 1.15f;
    [Tooltip("강화 하강 착지 후 이동 불가 시간")]
    public float empoweredDownJumpMoveDelay = 0.28f;
    [Tooltip("강화 하강/낙하 디버그 로그 출력")]
    public bool debugEmpoweredDownJump = false;

    [Header("공중 강화 하강 설정")]
    [Tooltip("점프·낙하 중 아래 키를 새로 누르면 강화 하강. 발밑 땅까지 이 높이 이상일 때만 발동")]
    public float airPlungeMinHeight = 1.5f;
    [Tooltip("공중 강화 하강 착지 후 다시 쓸 수 있기까지의 시간")]
    public float airPlungeCooldown = 1f;

    [Header("낙하 데미지/스턴 설정")]
    [Tooltip("이 높이 이상 떨어지면 낙하 데미지 적용")]
    public float fallDamageMinHeight = 10.0f;
    [Tooltip("낙하 데미지 기본값")]
    public float fallDamageAmount = 6.0f;
    [Tooltip("낙하 거리 비례 데미지 계수(유닛당 추가 데미지)")]
    public float fallDamagePerUnit = 1.2f;
    [Tooltip("낙하 데미지 시 스턴(이동 지연) 시간")]
    public float fallDamageStunDelay = 0.3f;

    private bool isDownJumping;       // 하향 점프 진행 중 여부
    private bool isEmpoweredDownJump; // 강화 하향 점프 여부
    private bool isAirPlunging;        // 공중 강화 하강 중 여부 (얇은 발판 하향 점프와 별도)
    private float airPlungeStartY;     // 공중 강화 하강을 시작한 높이 (충격 피해 거리 계산용)
    private float airPlungeReadyTime;  // 공중 강화 하강을 다시 쓸 수 있는 시각
    private float downJumpStartTime = -999f;
    private bool empowerWindowActive; // 강화 하강 입력 허용 창 활성 여부
    private bool wasDownInputHeld;    // 직전 프레임에 아래 입력이 유지되었는지
    private Collider2D ignoredThinFloorCollider; // 하향 점프 중 일시적으로 무시 중인 발판
    private bool isMoveDelayed;       // 강화 하강/낙하 데미지 후 이동 지연 상태
    private float moveDelayEndTime;
    private bool isTrackingFall;      // 낙하 거리 추적 중 여부
    private float fallStartY;         // 낙하 시작 시 Y 좌표
    private bool ignoreFallDamageOnNextLanding; // 다음 착지에서 낙하 데미지 1회 무시

    // -------------------- 지면 체크 --------------------
    [Header("지면 체크(Ground Check)")]
    [Tooltip("발밑 체크 기준점 Transform")]
    public Transform groundCheck;
    [Tooltip("발밑 지면 체크 박스 크기 (OverlapBox 너비/높이)")]
    public Vector2 groundCheckSize = new Vector2(0.4f, 0.1f);
    [Tooltip("일반 지면 레이어")]
    public LayerMask groundLayer;

    private bool isGrounded;          // 지면 접지 여부
    private int currentGroundOrder;   // 현재 밟고 있는 지면의 sortingOrder

    // -------------------- 전투 --------------------
    [Header("전투 설정")]
    [Tooltip("공격 판정 대상 레이어")]
    public LayerMask enemyLayer;
    [Tooltip("현재 장착 무기 타입")]
    public WeaponType currentWeapon = WeaponType.Sword;

    // 지상 넉백으로 떠오른 동안만 점프/하강 애니메이션을 억제합니다.
    private bool suppressKnockbackAirAnimation;
    private float knockbackAirAnimationUnlockTime;
    private bool isKnockback;         // 넉백 상태 여부

    // -------------------- 넉백 --------------------

    [Header("피격 넉백 설정")]
    [Tooltip("피격 시 좌우 넉백 힘")]
    [SerializeField] private float knockbackForceX = 2.6f;
    [Tooltip("피격 시 위쪽 넉백 힘")]
    [SerializeField] private float knockbackForceY = 4.2f;
    [Tooltip("넉백으로 조작이 막히는 시간")]
    [SerializeField] private float knockbackDuration = 0.18f;

    [Header("타격 연출")]
    [Tooltip("공격 적중 시 적용할 히트 스탑 시간")]
    public float hitStopDuration = 0.03f;
    [Tooltip("히트 스탑 시 느려지는 배율(0에 가까울수록 강함)")]
    [Range(0f, 1f)] public float hitStopTimeScale = 0.05f;

    private bool isHitStopRunning;
    private int hitStopVersion;
    private float hitStopPreviousScale;
    private float hitStopPreviousFixed;

    [Header("피격 보정")]
    [Tooltip("피격 직후 추가 피해를 무시하는 무적 시간")]
    public float damageInvincibleTime = 0.42f;

    private bool isDamageInvincible;
    private Coroutine invincibleRoutine;
    private HitFlashEffect hitFlash;   // 피격 깜빡임 효과 컴포넌트
    private PlayerCombatEffects combatEffects;

    //============== 명상 ==============
    [Header("명상")]
    private bool isMeditating;
    private Coroutine meditatingRoutine;
    private static readonly int AnimMeditationStart = Animator.StringToHash("Base Layer.Player_MeditationStart");
    private static readonly int AnimPlayerIdle = Animator.StringToHash("Base Layer.Player_Idle");

    private void SetMeditationAnimation(bool active, bool immediate = false)
    {
        if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;
        if (HasPlungeParameter("IsMeditating", AnimatorControllerParameterType.Bool))
            animator.SetBool("IsMeditating", active);
        if (active)
        {
            if (animator.HasState(0, AnimMeditationStart))
                animator.CrossFadeInFixedTime(AnimMeditationStart, .08f, 0);
            return;
        }
        var state = animator.GetCurrentAnimatorStateInfo(0);
        bool preparing = (state.fullPathHash == AnimMeditationStart && state.normalizedTime < .8f) ||
            (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).fullPathHash == AnimMeditationStart);
        bool inMeditation = state.IsTag("Meditation") ||
            (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsTag("Meditation"));
        // Releasing a short tap must not jump to the fully lowered exit pose.
        // Movement and damage take control immediately instead of waiting to stand up.
        if ((immediate || preparing) && inMeditation && animator.HasState(0, AnimPlayerIdle))
            animator.CrossFadeInFixedTime(AnimPlayerIdle, .08f, 0);
    }

    private void OnDisable()
    {
        StopMeditating(true);
        RestoreEnemyCollision();
        RestoreHitStop();
    }

    // -------------------- 범위 시각화 --------------------
    [Header("범위 시각화")]
    [Tooltip("현재 무기의 공격 박스 표시")]
    public bool showWeaponAttackGizmo = true;
    [Tooltip("강화 하강 착지 충격 박스 표시")]
    public bool showEmpoweredImpactGizmo = true;
    [Tooltip("발밑 지면 체크 박스 표시 (파란색=일반지면 / 초록색=Ground2)")]
    public bool showGroundCheckGizmo = true;

    // -------------------- 인벤토리 --------------------
    [Header("인벤토리 설정")]
    private bool isInventoryOpen;     // 인벤토리 UI 열림 상태
    public bool IsInventoryOpen => isInventoryOpen;
    private InventoryUI inventoryUI;  // 인벤토리 UI 참조

    // -------------------- 내부 보조 값 --------------------
    private float lastHorizontalDirection = 1f; // 마지막으로 바라본 좌우 방향
    private float lastAttackTime;               // 마지막 공격 시각
    private float originalGravity;              // 초기 중력 값(대쉬 시 복원용)
    private float airGravityScale;              // Update에서 정한 공중 중력(점프 유지 보정). FixedUpdate가 이 값을 적용

    // -------------------- 데스시 화면 전환 --------------------
    [SerializeField] private CanvasGroup fadeGroup;
    [SerializeField] private float fadeDuration = 0.8f;
    private bool isGameOver = false;
    public bool IsGameOver => isGameOver;
    private PlayerRuntimeState runtimeState;

    // 컴포넌트 초기화
    void Awake()
    {
        // Keep the whole player above enemy/boss parts without changing internal limb/weapon sorting.
        var playerSortingGroup = GetComponent<UnityEngine.Rendering.SortingGroup>();
        if (playerSortingGroup == null)
            playerSortingGroup = gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
        playerSortingGroup.sortingLayerName = "Front";
        playerSortingGroup.sortingOrder = 1000;

        stats.CopyFrom(baseStats);
        ApplyPersistentUpgrades();
        rb = GetComponent<Rigidbody2D>();
        if (bodyCollider == null) bodyCollider = GetComponent<Collider2D>();
        if (animator == null) animator = GetComponentInChildren<Animator>();

        hitFlash = GetComponent<HitFlashEffect>();
        combatEffects = GetComponent<PlayerCombatEffects>();
        runtimeState = GetComponent<PlayerRuntimeState>();
        if (runtimeState == null)
            runtimeState = gameObject.AddComponent<PlayerRuntimeState>();

        originalGravity = rb.gravityScale;
        airGravityScale = originalGravity;
        lastAttackTime = -999f;

        // 새 회차인지 저장 복원인지는 다른 컴포넌트의 Start가 run.initialized를 바꾸기 전에 판정한다.
        // (EquipmentManager.Start가 먼저 실행되면 새 회차인데도 복원으로 판단해 체력 60으로 시작하던 문제)
        startedAsNewRun = SaveData.Instance == null || !SaveData.Instance.run.initialized;
    }

    private bool startedAsNewRun;

    // Called after initial equipment is installed, regardless of Start order.
    public void InitializeNewRunVitals()
    {
        if (!startedAsNewRun) return;
        if (playerStatus == null) playerStatus = GetComponent<PlayerStatus>();
        if (playerStatus == null) return;
        playerStatus.currentHp = playerStatus.maxHp;
        playerStatus.currentSp = playerStatus.maxSp;
        playerStatus.currentBpm = PlayerStatus.MinimumBpm;
        if (SaveData.Instance != null)
        {
            var run = SaveData.Instance.run;
            run.hp = playerStatus.currentHp;
            run.maxHp = playerStatus.maxHp;
            run.sp = playerStatus.currentSp;
            run.bpm = playerStatus.currentBpm;
            var bag = GetComponent<PotionBag>();
            if (bag != null) { bag.healPotionCount = run.healPotionCount; bag.bpmPotionCount = run.bpmPotionCount; }
        }
    }


    // 시작 시 GameManager/InventoryUI 연결 및 체력 초기화
    void Start()
    {
        if (GameManager.Instance == null)
        {
            Debug.LogError("GameManager 인스턴스를 찾을 수 없습니다. 씬에 GameManager를 배치해 주세요.");
            enabled = false;
            return;
        }

        if (playerStatus == null)
            playerStatus = GetComponent<PlayerStatus>();

        if (playerStatus == null)
        {
            Debug.LogError("PlayerStatus가 Player에 없습니다.");
            enabled = false;
            return;
        }

        currentJumpCount = stats.maxJumpCount;

        if (useCalculatedJumpForce)
            stats.jumpForce = CalculateJumpForceFromTiles();

        inventoryUI = FindInventoryUIAnyState();

        // 저장 데이터를 불러온 경우
        if (!startedAsNewRun && SaveData.Instance != null && SaveData.Instance.run.initialized)
        {
            LoadSaveData();
        }
        // 새 게임
        else
        {
            playerStatus.currentHp = playerStatus.maxHp;
            playerStatus.currentSp = playerStatus.maxSp;
            playerStatus.currentBpm = 91f;
        }

        Debug.Log(inventoryUI);
    }

    // 매 프레임 상태 업데이트(지면 체크, 점프/낙하 상태 갱신)
    void Update()
    {
        UpdateAttackMovementLock();
        if (isInventoryOpen || ChestRewardPanel.IsAnyOpen) return;

        // 지면 체크(일반 지면 + 점프스루 발판)
        Collider2D groundCollider = FindGroundCollider();
        isGrounded = groundCollider != null;
        if (isMeditating && !isGrounded)
            StopMeditating(true);

        if (isGrounded && groundCollider.TryGetComponent<SpriteRenderer>(out SpriteRenderer gSr))
            currentGroundOrder = gSr.sortingOrder;

        // 지면 이탈 시 낙하 추적 시작
        if (wasGrounded && !isGrounded)
        {
            isTrackingFall = true;
            fallStartY = transform.position.y;
        }

        // 하향 점프 상태 리셋 + 강화 입력 감지
        if (isDownJumping)
        {
            HandleEmpoweredDownJumpInput();

            // Physics2D가 착지 순간 Y 속도를 0으로 만들기 때문에 <= 0f 로 판정
            if (isGrounded && rb.linearVelocity.y <= 0f)
                ResetDownJump();
        }
        else
        {
            bool isDownHeld = moveInput.y < -0.1f;
            if (isDownHeld && !wasDownInputHeld)
                TryStartAirPlunge();
            wasDownInputHeld = isDownHeld;
        }

        // 코요테 타임 & 점프 횟수/버퍼 관리
        if (isGrounded && rb.linearVelocity.y <= 0.1f && !isDownJumping)
        {
            currentJumpCount = stats.maxJumpCount;
            coyoteTimer = coyoteTime;
            hasBurnedGroundJumpAfterCoyote = false;

            TryConsumeBufferedJump();
        }
        else
        {
            coyoteTimer -= Time.deltaTime;

            // 코요테 타임이 끝났는데 아직 첫 점프를 안 썼다면 지상 점프 권한 1회 소모
            if (!isGrounded && coyoteTimer <= 0f && !hasBurnedGroundJumpAfterCoyote)
            {
                int maxJump = stats.maxJumpCount;
                if (currentJumpCount == maxJump)
                    currentJumpCount = Mathf.Max(0, maxJump - 1);

                hasBurnedGroundJumpAfterCoyote = true;
            }
        }

        if (jumpBufferTimer > 0f)
        {
            jumpBufferTimer -= Time.deltaTime;
            TryConsumeBufferedJump();
        }

        // 가변 점프 높이(버튼 유지 시 상승 보정) + 강화 하강 중력
        if (!isDashing && !dialoguePhysicsLocked)
        {
            if (isDownJumping && isEmpoweredDownJump)
            {
                rb.gravityScale = originalGravity * empoweredDownJumpFallSpeedMultiplier;
            }
            else if (isAirPlunging)
            {
                // FixedUpdate가 airGravityScale을 적용하므로 이 값으로 가속을 유지한다
                airGravityScale = originalGravity * empoweredDownJumpFallSpeedMultiplier;
                rb.gravityScale = airGravityScale;
            }
            else if (isJumpHeld && !isGrounded && rb.linearVelocity.y > 0f)
            {
                jumpHoldTimer += Time.deltaTime;
                if (jumpHoldTimer <= maxJumpHoldTime)
                    airGravityScale = originalGravity * jumpHoldGravityMultiplier;
                else
                {
                    isJumpHeld = false;
                    airGravityScale = originalGravity;
                }
                rb.gravityScale = airGravityScale;
            }
            else
            {
                airGravityScale = originalGravity;
                rb.gravityScale = originalGravity;
            }
        }

        // 이동 지연 타이머 갱신
        if (isMoveDelayed && Time.time >= moveDelayEndTime)
            isMoveDelayed = false;

        // 공중 강화 하강 착지 충격 (낙하 피해는 아래에서 평소대로 처리)
        if (isAirPlunging && isGrounded && rb.linearVelocity.y <= 0f)
            LandAirPlunge();

        // 착지 시 낙하 데미지/스턴 처리
        if (!wasGrounded && isGrounded)
            HandleLandingFallDamage();

        wasGrounded = isGrounded;

        UpdateAnimatorParameters();
    }

    // 매 프레임 애니메이터 파라미터 갱신(MoveSpeed/VerticalVelocity/IsGrounded/IsDownJumping)
    private void UpdateAnimatorParameters()
    {
        if (animator == null) return;

        if (suppressKnockbackAirAnimation && !isKnockback
            && Time.time >= knockbackAirAnimationUnlockTime
            && isGrounded && rb.linearVelocity.y <= 0.1f)
            suppressKnockbackAirAnimation = false;

        bool suppressAir = suppressKnockbackAirAnimation && !isDownJumping;
        // 물리용 isGrounded/속도는 변경하지 않고, 애니메이터 입력만 보정합니다.
        animator.SetFloat(AnimMoveSpeed, suppressAir ? 0f : Mathf.Abs(rb.linearVelocity.x));
        animator.SetFloat(AnimVerticalVelocity, suppressAir ? 0f : rb.linearVelocity.y);
        animator.SetBool(AnimIsGrounded, suppressAir || isGrounded);
        animator.SetBool(AnimIsDownJumping, isDownJumping);
        if (HasPlungeParameter("IsEmpoweredDownJump", AnimatorControllerParameterType.Bool))
            animator.SetBool("IsEmpoweredDownJump", isEmpoweredDownJump || isAirPlunging || Time.time < empoweredLandingAnimationUntil);

        // 대시 진행 여부: Dash 상태는 이 값이 꺼질 때 Idle/Run/Fall로 빠져나간다
        if (HasPlungeParameter("IsDashing", AnimatorControllerParameterType.Bool))
            animator.SetBool("IsDashing", isDashing);
        // 대시가 끝났는데 소비되지 않은 Dash 트리거는 지운다
        // (강화 하강 중 대시하면 트리거가 남아 있다가 착지 후 뒤늦게 재생되는 문제 방지)
        if (!isDashing)
            animator.ResetTrigger(AnimDash);
    }

    // 입력 콜백: 이동(인벤토리 열림 중에는 인벤토리 커서 이동에 사용)
    public void OnMove(InputAction.CallbackContext context)
    {
        if (isGameOver) return;
        if (isMeditating)
        {
            Vector2 meditationMoveInput = context.ReadValue<Vector2>();

            if (meditationMoveInput.sqrMagnitude > 0.01f)
            {
                StopMeditating(true);
                // Continue through normal movement processing with this same input.
            }
            else
            {
                moveInput = Vector2.zero;
                return;
            }
        }

        if (IsControlBlocked)
        {
            moveInput = Vector2.zero;
            return;
        }

        if (playerStatus != null && !playerStatus.CanMove)
        {
            moveInput = Vector2.zero;
            return;
        }

        moveInput = context.ReadValue<Vector2>();
        // 키보드 2D Vector가 대각선에서 정규화되어도 횡이동 속도는 유지합니다.
        // 아날로그 스틱의 입력 세기는 그대로 둡니다.
        if (context.control != null && context.control.device is Keyboard)
            moveInput.x = Mathf.Abs(moveInput.x) > 0.01f ? Mathf.Sign(moveInput.x) : 0f;

        if (isInventoryOpen)
        {
            if (inventoryUI != null) inventoryUI.Navigate(moveInput);
            return;
        }

        if (ChestRewardPanel.IsAnyOpen) return;

        if (isDashing || isKnockback || isMoveDelayed) return;

        if (moveInput.x != 0) UpdateFacingDirection();
    }

    // 입력 콜백: 점프/하향 점프(점프 버퍼 + 코요테 타임 적용)
    public void OnJump(InputAction.CallbackContext context)
    {
        if (attackMovementLocked && !context.canceled) return;
        if (isGameOver) return;
        if (isMeditating) return;
        if (IsControlBlocked) return;
        if (playerStatus != null && !playerStatus.CanMove) return;
        if (isDashing || isKnockback || isMoveDelayed || isInventoryOpen || ChestRewardPanel.IsAnyOpen) return;

        // 버튼을 뗐을 때: 상승 속도 컷(짧은 점프)
        if (context.canceled)
        {
            isJumpHeld = false;
            if (rb.linearVelocity.y > 0f)
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, rb.linearVelocity.y * jumpCutMultiplier);

            if (!isDashing)
                rb.gravityScale = originalGravity;
            return;
        }

        if (!context.started) return;

        // 하향 점프 시작: 아래 + 점프 (Ground2 위에서만)
        if (moveInput.y < -0.1f && !isDownJumping)
        {
            Collider2D hit = Physics2D.OverlapBox(groundCheck.position, groundCheckSize, 0f, thinFloorLayer);
            if (hit != null)
            {
                isEmpoweredDownJump = false;
                StartCoroutine(ThinFloorDownJumpRoutine(hit));

                if (debugEmpoweredDownJump)
                    Debug.Log($"[DownJump] Start normal down jump t={Time.time:F3}");

                return;
            }

            return;
        }

        jumpBufferTimer = jumpBufferTime;
        TryConsumeBufferedJump();
    }

    // 하향 점프 종료 시 충돌 복구 + 강화 하강 착지 충격 처리
    // 일반/강화 모두 낙하 데미지 스턴 제외, 이동 딜레이는 강화 하강 착지에만 적용
    void ResetDownJump()
    {
        bool landedWithEmpowered = isEmpoweredDownJump;
        isDownJumping = false;

        if (ignoredThinFloorCollider != null && bodyCollider != null)
        {
            Physics2D.IgnoreCollision(bodyCollider, ignoredThinFloorCollider, false);
            ignoredThinFloorCollider = null;
        }

        // 하향 점프 착지는 일반/강화 모두 낙하 데미지 제외
        ignoreFallDamageOnNextLanding = true;

        if (landedWithEmpowered)
        {
            if (debugEmpoweredDownJump)
                Debug.Log($"[DownJump] Empowered landing impact t={Time.time:F3}");

            // 낙하 거리: ResetDownJump 호출 시점의 isGrounded가 true이므로 transform.position.y가 착지 Y
            float fallenDist = Mathf.Max(0f, fallStartY - transform.position.y);
            ApplyEmpoweredDownJumpImpact(fallenDist);
            ApplyMoveDelay(empoweredDownJumpMoveDelay);
            if (HasPlungeParameter("EmpoweredLand", AnimatorControllerParameterType.Trigger))
            {
                empoweredLandingAnimationUntil = Time.time + .35f;
                animator.ResetTrigger("EmpoweredLand");
                animator.SetTrigger("EmpoweredLand");
            }
        }

        isEmpoweredDownJump = false;
        downJumpStartTime = -999f;
        empowerWindowActive = false;
        wasDownInputHeld = moveInput.y < -0.1f;
    }

    // Ground2 통과용 하향 점프 루틴(시작 발판만 일시적으로 무시)
    private IEnumerator ThinFloorDownJumpRoutine(Collider2D startThinFloor)
    {
        suppressKnockbackAirAnimation = false;
        isDownJumping = true;
        isEmpoweredDownJump = false;
        downJumpStartTime = Time.time;
        empowerWindowActive = true;
        wasDownInputHeld = moveInput.y < -0.1f;

        isTrackingFall = true;
        fallStartY = transform.position.y;

        if (debugEmpoweredDownJump)
            Debug.Log($"[DownJump] Window open ({empoweredDownJumpWindow:F2}s) from t={downJumpStartTime:F3}");

        if (startThinFloor != null && bodyCollider != null)
        {
            ignoredThinFloorCollider = startThinFloor;
            Physics2D.IgnoreCollision(bodyCollider, ignoredThinFloorCollider, true);
        }

        rb.linearVelocity = new Vector2(rb.linearVelocity.x, -2f);

        if (ignoredThinFloorCollider != null)
        {
            while (ignoredThinFloorCollider != null)
            {
                if (bodyCollider == null) break;

                Bounds floorBounds = ignoredThinFloorCollider.bounds;
                Bounds playerBounds = bodyCollider.bounds;

                // 시작 발판을 충분히 통과하면 충돌 복구
                if (playerBounds.max.y < floorBounds.min.y - 0.02f)
                {
                    Physics2D.IgnoreCollision(bodyCollider, ignoredThinFloorCollider, false);
                    ignoredThinFloorCollider = null;
                    break;
                }

                yield return null;
            }
        }
    }

    // 입력 콜백: 대쉬
    public void OnDash(InputAction.CallbackContext context)
    {
        if (isGameOver) return;
        if (isMeditating) return;
        if (IsControlBlocked) return;
        if (TutorialManager.Instance != null && !TutorialManager.Instance.CanDash()) return;
        if (playerStatus != null && !playerStatus.CanAttackOrDash) return;
        if (attackMovementLocked || isKnockback || isMoveDelayed || isInventoryOpen || ChestRewardPanel.IsAnyOpen)
            return;

        if (!context.started)
            return;

        if (playerStatus == null)
        {
            Debug.LogError("PlayerStatus not assigned!");
            return;
        }

        if (!canDash || availableDashCount <= 0 || isDashing)
            return;

        if (!playerStatus.OnDash())
            return;

        availableDashCount--;
        canDash = availableDashCount > 0;

        // 대시 비용으로 탈진하면 대시는 취소되지만, 차감한 횟수는 쿨다운 뒤 돌려준다.
        // (재충전은 대시가 끝날 때만 시작되므로 여기서 시작하지 않으면 횟수가 영구히 사라진다)
        if (!playerStatus.CanAttackOrDash)
        {
            StartCoroutine(RestoreDashCharge());
            return;
        }

        dashRoutine = StartCoroutine(DashAction()); // 실제 이동
    }

    // 대쉬 실행 루틴(중력 무시 + 일정 거리 직진 후 정지)
    private IEnumerator DashAction()
    {
        CancelAirPlunge();
        isDashing = true;
        if (animator != null) animator.SetTrigger(AnimDash);

        float prevGravity = rb.gravityScale;
        rb.gravityScale = 0f;

        float dashDir = moveInput.x != 0 ? Mathf.Sign(moveInput.x) : lastHorizontalDirection;
        if (Mathf.Approximately(dashDir, 0f)) dashDir = 1f;
        // 대쉬 동안에는 시작 방향으로 고정합니다. 반대 입력은 종료 후 적용됩니다.
        lastHorizontalDirection = dashDir;
        transform.localScale = new Vector3(-dashDir, 1f, 1f);
        MovementFXDash?.Invoke(dashDir);
        AudioManager.Instance?.PlayWorldSound(WorldSoundId.PlayerDash);
        float effectiveDashDistance = dashDistance * (playerStatus != null ? playerStatus.DashDistanceMultiplier : 1f);
        float effectiveDashSpeed = dashSpeed * (playerStatus != null ? playerStatus.DashSpeedMultiplier : 1f);
        float moved = 0f;

        rb.linearVelocity = Vector2.zero;

        while (moved < effectiveDashDistance)
        {
            float step = effectiveDashSpeed * Time.fixedDeltaTime;
            float remain = effectiveDashDistance - moved;
            if (step > remain) step = remain;

            rb.MovePosition(rb.position + new Vector2(dashDir * step, 0f));
            moved += step;

            yield return new WaitForFixedUpdate();
        }

        rb.linearVelocity = Vector2.zero;
        rb.gravityScale = prevGravity;
        isDashing = false;
        dashRoutine = null;
        // 입력 콜백이 다시 발생하지 않아도 누르고 있는 방향을 즉시 반영합니다.
        UpdateFacingDirection();

        StartCoroutine(RestoreDashCharge());
    }

    private IEnumerator RestoreDashCharge()
    {
        yield return new WaitForSeconds(EffectiveDashCooldown);
        availableDashCount = Mathf.Min(availableDashCount + 1, MaxDashCount);
        canDash = availableDashCount > 0;
    }

    private AnimatorOverrideController weaponMotionController;
    private AnimationClip baseAttackMotion;
    private readonly Dictionary<string, AnimationClip> weaponAttackMotions = new Dictionary<string, AnimationClip>();

    public static string WeaponAttackClipName(WeaponType weapon)
    {
        switch (weapon)
        {
            case WeaponType.Dagger: return "Attack_SSword";
            case WeaponType.Blunt: return "Attack_Club";
            case WeaponType.Scythe: return "Attack_Sythe";
            default: return "Attack_Sword"; // Axe has no dedicated motion yet.
        }
    }

    public static WeaponType WeaponForAttackClip(string clipName, WeaponType fallback)
    {
        switch (clipName)
        {
            case "Attack_SSword": return WeaponType.Dagger;
            case "Attack_Club": return WeaponType.Blunt;
            case "Attack_Sythe": return WeaponType.Scythe;
            case "Attack_Sword": return fallback == WeaponType.Axe ? WeaponType.Axe : WeaponType.Sword;
            default: return fallback;
        }
    }

    private void ApplyWeaponAttackMotion()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        if (weaponMotionController == null)
        {
            foreach (var clip in animator.runtimeAnimatorController.animationClips)
                weaponAttackMotions[clip.name] = clip;
            if (!weaponAttackMotions.TryGetValue("Attack_Sword", out baseAttackMotion)) return;
            weaponMotionController = new AnimatorOverrideController(animator.runtimeAnimatorController);
            weaponMotionController.name = "Player weapon motions (runtime)";
            animator.runtimeAnimatorController = weaponMotionController;
        }
        if (weaponAttackMotions.TryGetValue(WeaponAttackClipName(currentWeapon), out var motion))
            weaponMotionController[baseAttackMotion] = motion;
    }

    private bool attackMovementLocked, attackMotionEntered;
    private float attackMotionRequestedAt;
    public bool AttackMovementLocked => attackMovementLocked;

    private static bool IsWeaponAttackState(AnimatorStateInfo state)
    {
        return state.IsName("Attack_Sword") || state.IsName("Attack_SSword")
            || state.IsName("Attack_Club") || state.IsName("Attack_Sythe");
    }

    private void UpdateAttackMovementLock()
    {
        if (!attackMovementLocked) return;
        if (isGameOver || isKnockback || animator == null || !animator.isActiveAndEnabled)
        {
            attackMovementLocked = false;
            if (animator != null) animator.ResetTrigger(AnimAttack);
            return;
        }
        bool inAttack = IsWeaponAttackState(animator.GetCurrentAnimatorStateInfo(0))
            || (animator.IsInTransition(0) && IsWeaponAttackState(animator.GetNextAnimatorStateInfo(0)));
        if (inAttack) attackMotionEntered = true;
        // Preserve held input; release only after the attack and its exit blend.
        // A rejected trigger must not leave movement locked indefinitely.
        else if (attackMotionEntered || Time.time - attackMotionRequestedAt > .5f)
        {
            attackMovementLocked = false;
            animator.ResetTrigger(AnimAttack);
        }
    }

    private void OnDestroy()
    {
        if (weaponMotionController != null) Destroy(weaponMotionController);
    }

    // 입력 콜백: 공격(인벤토리 열림 시에는 아이템 장착 확인 키)
    public void OnAttack(InputAction.CallbackContext context)
    {
        if (isGameOver) return;
        if (isMeditating) return;
        if (IsControlBlocked) return;
        if (playerStatus != null && !playerStatus.CanAttackOrDash) return;
        if (!context.started || attackMovementLocked || isDashing || isKnockback || isInventoryOpen || ChestRewardPanel.IsAnyOpen) return;

        if (TutorialManager.Instance != null && !TutorialManager.Instance.CanAttack()) return;

        float attackSpeedMultiplier = playerStatus != null
            ? playerStatus.AttackSpeedMultiplier
            : 1f;

        float effectiveAttackSpeed = stats.attackSpeed * attackSpeedMultiplier;

        if (Time.time < lastAttackTime + (1f / effectiveAttackSpeed))
            return;

        if (animator != null)
        {
            ApplyWeaponAttackMotion();
            attackMovementLocked = true;
            attackMotionEntered = false;
            attackMotionRequestedAt = Time.time;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            animator.SetFloat(AnimMoveSpeed, 0f);
            animator.SetTrigger(AnimAttack);
        }

        playerStatus.OnAttack();
        lastAttackTime = Time.time;
    }

    // 입력 콜백: 인벤토리 토글
    public void OnInventory(InputAction.CallbackContext context)
    {
        if (isMeditating) return;
        if (IsControlBlocked) return;
        if (TutorialManager.Instance != null && !TutorialManager.Instance.CanOpenInventory()) return;
        if (TutorialBookUI.IsAnyOpen) return;
        if (!context.started || ChestRewardPanel.IsAnyOpen) return;

        if (inventoryUI == null)
            inventoryUI = FindInventoryUIAnyState();

        if (inventoryUI == null)
        {
            Debug.LogWarning("InventoryUI를 찾을 수 없습니다. InventoryPanel에 InventoryUI가 붙어있는지 확인해 주세요.");
            return;
        }

        isInventoryOpen = !isInventoryOpen;
        OpenInventory();
    }
    // 입력 콜백: 인벤토리 아이템 버리기
    public void OnInventoryDrop(InputAction.CallbackContext context)
    {
        if (isMeditating) return;
        if (IsControlBlocked) return;
        if (TutorialManager.Instance != null && !TutorialManager.Instance.CanUseExtraAction()) return;
        if (!context.started)
            return;

        if (!isInventoryOpen)
            return;

        inventoryUI.DropCurrentSelection();
    }

    public PlayerStatus playerStatus; //플레이어 현재상태()

    // 입력 콜백: HP포션 사용
    public void OnHPPotion(InputAction.CallbackContext context)
    {
        if (isMeditating) return;
        if (IsControlBlocked) return;
        if (TutorialManager.Instance != null && !TutorialManager.Instance.CanUseExtraAction()) return;
        if (!context.started || isInventoryOpen || ChestRewardPanel.IsAnyOpen)
            return;

        PotionBag bag = GetComponent<PotionBag>();
        if (bag == null)
        {
            Debug.LogWarning("PotionBag이 Player에 없습니다.");
            return;
        }

        bag.UseHealPotion();
    }

    // 입력 콜백: BPM포션 사용
    public void OnBPMPotion(InputAction.CallbackContext context)
    {
        if (isMeditating) return;
        if (IsControlBlocked) return;
        if (TutorialManager.Instance != null && !TutorialManager.Instance.CanUseExtraAction()) return;
        if (!context.started || isInventoryOpen || ChestRewardPanel.IsAnyOpen)
            return;

        PotionBag bag = GetComponent<PotionBag>();
        if (bag == null)
        {
            Debug.LogWarning("PotionBag이 Player에 없습니다.");
            return;
        }

        bag.UseBPMPotion();
    }

    //============== 명상 / 인벤토리 선택 입력 ==============
    public void OnMeditating(InputAction.CallbackContext context)
    {
        //============== F를 누르기 시작했을 때 ==============

        if (context.started)
        {
            // 일시정지 메뉴/전환 중의 F는 인벤토리 장착에도 전달하지 않는다.
            // (기계장비는 장착 후 해제할 수 없으므로 잘못된 확정을 막아야 한다)
            if (IsControlBlocked || ShopInteractionState.BlockShopThisFrame)
                return;

            // 인벤토리가 열려 있으면
            // F = 선택한 아이템 장착
            if (isInventoryOpen)
            {
                if (inventoryUI != null)
                    inventoryUI.ConfirmCurrentSelection();

                return;
            }

            //============== 인벤토리가 닫혀 있으면 F = 명상 ==============

            if (TutorialManager.Instance != null &&
                !TutorialManager.Instance.CanUseExtraAction())
                return;

            if (isGameOver || !isGrounded || attackMovementLocked || isDownJumping ||
                IsControlBlocked ||
                isDashing ||
                isKnockback ||
                isMoveDelayed ||
                ChestRewardPanel.IsAnyOpen)
                return;

            if (meditatingRoutine != null)
                StopCoroutine(meditatingRoutine);

            meditatingRoutine = StartCoroutine(TryStartMeditatingAfterInteract());
        }

        //============== F를 떼었을 때 ==============

        if (context.canceled)
        {
            // 인벤토리에서는 명상을 취소하지 않음
            if (isInventoryOpen)
                return;

            StopMeditating();
        }
    }

    private IEnumerator TryStartMeditatingAfterInteract()
    {
        int inputFrame = Time.frameCount;
        yield return new WaitForEndOfFrame();

        if (TreasureChest.LastInteractFrame == inputFrame)
        {
            meditatingRoutine = null;
            yield break;
        }

        // Recheck after the interaction frame: damage, death, or leaving the floor
        // must not start a pending meditation.
        if (isGameOver || !isGrounded || isKnockback || isDashing || attackMovementLocked ||
            isDownJumping || isMoveDelayed || IsControlBlocked || isInventoryOpen || ChestRewardPanel.IsAnyOpen)
        {
            meditatingRoutine = null;
            yield break;
        }
        //============== 명상 시작 ==============
        yield return MeditatingRoutine();
    }

    private IEnumerator MeditatingRoutine()
    {
        isMeditating = true;
        SetMeditationAnimation(true);
        moveInput = Vector2.zero;

        if (rb != null)
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

        if (playerStatus != null)
        {
            playerStatus.isMeditating = true;

            Debug.Log(
                $"[명상 시작] BPM: {playerStatus.currentBpm} / SP: {playerStatus.currentSp}"
            );
        }

        // F를 떼거나 이동해서 명상이 취소될 때까지 유지
        while (isMeditating)
        {
            yield return null;
        }

        StopMeditating();
    }

    private void StopMeditating(bool immediate = false)
    {
        if (!isMeditating && meditatingRoutine == null)
            return;

        isMeditating = false;
        SetMeditationAnimation(false, immediate);

        if (playerStatus != null)
            playerStatus.isMeditating = false;

        if (meditatingRoutine != null)
        {
            StopCoroutine(meditatingRoutine);
            meditatingRoutine = null;
        }
    }

    // 보스/히로인 대화 중에는 물리 갱신이 중력을 되돌리지 않도록 플레이어를 제자리에 고정한다.
    private bool dialoguePhysicsLocked;

    public void SetDialoguePhysicsLocked(bool locked)
    {
        if (locked) CancelAirPlunge();
        dialoguePhysicsLocked = locked;
        if (rb == null) return;

        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
        airGravityScale = originalGravity;
        rb.gravityScale = locked ? 0f : originalGravity;
    }

    public void PauseKeyboardControl()
    {
        isKeyboardControlPaused = true;
        moveInput = Vector2.zero;
        isJumpHeld = false;
    }

    public void ResumeKeyboardControl()
    {
        isKeyboardControlPaused = false;
        isAutoMovingForward = false;
        moveInput = Vector2.zero;
        // A held direction does not emit another performed event after dialogue.
        var input = GetComponent<PlayerInput>();
        var moveAction = input != null ? input.actions?.FindAction("Move", false) : null;
        if (moveAction != null && moveAction.enabled)
        {
            moveInput = moveAction.ReadValue<Vector2>();
            if (moveAction.activeControl?.device is Keyboard)
                moveInput.x = Mathf.Abs(moveInput.x) > 0.01f ? Mathf.Sign(moveInput.x) : 0f;
        }
    }

    public void StartAutoMoveForward(float speed)
    {
        CancelAirPlunge();
        PauseKeyboardControl();

        if (dashRoutine != null)
        {
            StopCoroutine(dashRoutine);
            dashRoutine = null;
        }

        isDashing = false;
        isKnockback = false;
        suppressKnockbackAirAnimation = false;
        canDash = true;
        rb.gravityScale = originalGravity;

        autoMoveDirection = lastHorizontalDirection == 0f ? 1f : Mathf.Sign(lastHorizontalDirection);
        autoMoveSpeed = Mathf.Max(0f, speed);
        isAutoMovingForward = true;

        transform.localScale = new Vector3(-autoMoveDirection, 1, 1);
    }

    // 실제 공격 판정 처리(무기별 박스/넉백 + 일반몹/중간보스/메인보스 모두 적용)
    void Attack()
    {
        if (isGameOver) return;
        float dmg = stats.attackDamage;
        if (playerStatus != null)
            dmg *= playerStatus.AttackDamageMultiplier;

        bool isCritical = UnityEngine.Random.value < stats.critChance;
        if (isCritical)
            dmg *= stats.critDamage;

        float dir = -Mathf.Sign(transform.localScale.x);
        Vector2 size = GetWeaponAttackSize();
        Vector2 pos = (Vector2)transform.position + Vector2.right * dir * GetWeaponOffset();

        // 실제 타격 이벤트 위치에서 무기 타입에 맞는 공격 이펙트를 재생합니다.
        if (combatEffects == null)
            combatEffects = GetComponent<PlayerCombatEffects>();
        combatEffects?.PlayAttackEffect(currentWeapon, pos, dir, attackSize: size);
        CombatSound.PlaySwing(currentWeapon);

        // IDamageable 구현 오브젝트에 데미지 전달 (적/보스 통합)
        Collider2D[] hits = Physics2D.OverlapBoxAll(pos, size, 0f, enemyLayer);
        HashSet<int> damagedIds = new HashSet<int>();
        int damagedMonsterCount = 0;
        bool damagedBoss = false;

        foreach (var hit in hits)
        {
            if (hit == null) continue;
            TutorialTrainingDummy tutorialDummy = FindTutorialDummy(hit);
            if (tutorialDummy != null)
            {
                if (TutorialManager.Instance != null && !TutorialManager.Instance.CanDamageTarget(tutorialDummy)) continue;
                int tutorialDummyId = tutorialDummy.GetInstanceID();
                if (!damagedIds.Add(tutorialDummyId)) continue;
                tutorialDummy.NotifyDamagedByAttack();
                CombatSound.PlayImpact(tutorialDummy, isCritical);
                damagedMonsterCount++;
                continue;
            }

            IDamageable target = hit.GetComponentInParent<IDamageable>();
            if (target == null) continue;
            if (target is Stage1_BossSwordWave wave)
            {
                wave.TakeDamage(dmg, transform.position);
                continue;
            }
            MonoBehaviour targetBehaviour = target as MonoBehaviour;
            if (targetBehaviour == null) continue;
            int id = (target as UnityEngine.Object)?.GetInstanceID() ?? 0;
            if (!damagedIds.Add(id)) continue;
            // 적에게 무기별 넉백 파워 전달 후 데미지 적용
            EnemyController enemy = targetBehaviour.GetComponent<EnemyController>();
            if (enemy != null) enemy.SetNextKnockbackPower(GetWeaponKnockbackPower());
            CombatSound.ApplyPlayerHit(target, dmg, transform.position, isCritical);
            damagedMonsterCount++;

            int targetLayer = targetBehaviour.gameObject.layer;
            int hitLayer = hit.gameObject.layer;
            if (IsBossLayer(targetLayer) || IsBossLayer(hitLayer))
                damagedBoss = true;
        }

        playerStatus?.OnAttackHit(damagedMonsterCount, damagedBoss);

        // 파괴 가능 오브젝트(모든 레이어 탐색)
        Collider2D[] breakableHits = Physics2D.OverlapBoxAll(pos, size, 0f, ~0);
        var hitBreakables = new HashSet<BreakableObject>();
        foreach (var bHit in breakableHits)
        {
            if (bHit == null) continue;
            // Projectile destruction does not count as hitting a monster or grant hit rewards.
            var swordWave = bHit.GetComponentInParent<Stage1_BossSwordWave>();
            if (swordWave != null) swordWave.TakeDamage(dmg, transform.position);
            BreakableObject breakable = bHit.GetComponentInParent<BreakableObject>();
            if (breakable != null && hitBreakables.Add(breakable)) breakable.TakeDamage();
        }
    }

    private bool IsBossLayer(int layer)
    {
        return layer == LayerMask.NameToLayer("MidBoss")
            || layer == LayerMask.NameToLayer("MainBoss");
    }

    // 인벤토리 UI 토글 + 게임 일시정지/재개
    private void OpenInventory()
    {
        if (isInventoryOpen)
        {
            Debug.Log("인벤토리 열기 - 게임 멈춘됨");
            if (inventoryUI != null) inventoryUI.Open();
            Time.timeScale = 0f;
        }
        else
        {
            Debug.Log("인벤토리 닫기 - 게임 재개시");
            if (inventoryUI != null) inventoryUI.Close();
            Time.timeScale = 1f;
        }
    }

    // 포션 사용 처리(고정량 + 비율 회복)
    private void UsePotion()
    {
        PotionBag bag = GetComponent<PotionBag>();
        if (bag == null || bag.healPotionCount <= 0)
        {
            if (bag != null) UISound.Play(UISoundId.PotionFail);
            Debug.Log("포션이 없습니다!");
            return;
        }

        bag.UseHealPotion();
        Debug.Log("포션 사용! 남은 포션: " + bag.healPotionCount + " | 현재 HP: " + playerStatus.currentHp);
    }

    // 인벤토리 아이템 장착 시 호출: 모든 스탯을 GameManager에 합산
    public void ApplyItemStats(ItemData item)
    {
        if (item == null) return;
        stats.Add(item);

        // 최대 체력 증가 시 현재 체력도 함께 보정
        playerStatus.currentHp = Mathf.Min(playerStatus.currentHp + item.hp, playerStatus.maxHp);

        Debug.Log($"아이템 스탯 적용: HP+{item.hp}, 방어+{item.defense}, 이동속도+{item.moveSpeed}, 공격력+{item.attack}, 공격속도+{item.attackSpeed}, 치확+{item.criticalChance}, 치피+{item.criticalDamage}");
    }

    // 인벤토리 아이템 해제 시 호출: 모든 스탯을 GameManager에서 차감
    public void RemoveItemStats(ItemData item)
    {
        if (item == null) return;
        stats.Remove(item);

        // 최대 체력이 줄어들면 현재 체력도 최대치 이내로 보정
        playerStatus.currentHp = Mathf.Min(playerStatus.currentHp, playerStatus.maxHp);

        Debug.Log($"아이템 스탯 제거: HP-{item.hp}, 방어-{item.defense}, 이동속도-{item.moveSpeed}, 공격력-{item.attack}, 공격속도-{item.attackSpeed}, 치확-{item.criticalChance}, 치피-{item.criticalDamage}");
    }

    // 인벤토리 무기 타입을 플레이어 무기 타입으로 변환해 적용
    public void SetCurrentWeaponFromInventoryType(InventoryWeaponType inventoryWeaponType)
    {
        switch (inventoryWeaponType)
        {
            case InventoryWeaponType.Sword:
                currentWeapon = WeaponType.Sword;
                break;
            case InventoryWeaponType.Blunt:
                currentWeapon = WeaponType.Blunt;
                break;
            case InventoryWeaponType.Spear:
            case InventoryWeaponType.Dagger:
                currentWeapon = WeaponType.Dagger;
                break;
            case InventoryWeaponType.Scythe:
                currentWeapon = WeaponType.Scythe;
                break;
            default:
                break;
        }

        Debug.Log($"현재 무기 타입 변경: {currentWeapon}");
    }

    // 일반 피격 처리(무적 프레임 적용)
    // IDamageable 구현 — applyKnockback/applyIFrame으로 동작 제어
    public void TakeDamage(float damage, Vector2 sourcePos, bool applyKnockback = true, bool applyIFrame = true)
    {
        float actualDamage = TakeDamageInternal(damage, sourcePos, applyIFrame, applyKnockback);
        if (actualDamage > 0f)
        {
            if (combatEffects == null)
                combatEffects = GetComponent<PlayerCombatEffects>();
            combatEffects?.PlayDamageEffect(actualDamage);

            // 실제로 피해를 받았을 때만 깜빡임 실행
            // (대시/무적으로 피해가 거절되면 깜빡임을 다시 시작하지 않는다)
            StartHitBlink();
        }
    }

    // 방향 자동 계산 버전
    public void TakeDamage(float damage)
    {
        float dir = (transform.localScale.x > 0) ? -1f : 1f;
        Vector2 auto = (Vector2)transform.position + new Vector2(-dir * 2f, 0);
        TakeDamage(damage, auto);
    }

    // 환경 피해(함정 등): iFrame/넉백 없음
    public void TakeDamageEnvironmental(float damage)
        => TakeDamage(damage, transform.position, false, false);

    // 하위 호환 — 기존 NoIFrame 호출 대체
    public void TakeDamageNoIFrame(float damage, Vector2 sourcePos)
        => TakeDamage(damage, sourcePos, true, false);
    private float TakeDamageInternal(float damage, Vector2 enemyPos, bool applyIFrame, bool applyKnockback = true)
    {
        if (isGameOver || isDashing) return 0f;
        if (applyIFrame && isDamageInvincible) return 0f;
        if (isMeditating || meditatingRoutine != null)
            StopMeditating(true);

        float defenseRate = stats.defense / (stats.defense + 100f);
        float finalDamage = Mathf.Max(damage * 0.2f, damage * (1f - defenseRate));

        bool suppressHpDamage = TutorialManager.Instance != null && TutorialManager.Instance.ShouldSuppressPlayerHpDamage();
        if (!suppressHpDamage)
            playerStatus.TakeDamage(finalDamage, enemyPos);
        Debug.Log(gameObject.name + " 피격! 원래 데미지: " + damage + " -> 최종 데미지: " + finalDamage + " | 남은 HP: " + playerStatus.currentHp);

        if (applyKnockback)
        {
            if (!isDownJumping && (suppressKnockbackAirAnimation
                || (isGrounded && rb.linearVelocity.y <= 0.1f)))
            {
                suppressKnockbackAirAnimation = true;
                knockbackAirAnimationUnlockTime = Time.time + Mathf.Max(0f, knockbackDuration);
            }
            CancelAirPlunge();
            isKnockback = true;
            rb.linearVelocity = Vector2.zero;

            float knockbackDirX = (enemyPos.x > transform.position.x) ? -1f : 1f;
            if (Mathf.Approximately(enemyPos.x, transform.position.x)) knockbackDirX = 1f;

            Vector2 knockbackForce = new Vector2(knockbackDirX * knockbackForceX, knockbackForceY);
            rb.AddForce(knockbackForce, ForceMode2D.Impulse);

            StartCoroutine(KnockbackRoutine());
            StartCoroutine(IgnoreEnemyCollisionRoutine());
        }

        if (applyIFrame)
        {
            if (invincibleRoutine != null) StopCoroutine(invincibleRoutine);
            invincibleRoutine = StartCoroutine(DamageInvincibleRoutine());
        }

        if (playerStatus.currentHp <= 0) GameOver();
        return suppressHpDamage ? 0f : finalDamage;
    }

    // 넉백 상태 해제 루틴
    private IEnumerator KnockbackRoutine()
    {
        yield return new WaitForSeconds(knockbackDuration);
        isKnockback = false;
    }

    // 피격 무적 + 깜빡임: HitFlashEffect 컴포넌트에 시각 효과 위임
    private IEnumerator DamageInvincibleRoutine()
    {
        isDamageInvincible = true;
        yield return new WaitForSeconds(damageInvincibleTime);
        isDamageInvincible = false;
        invincibleRoutine = null;
    }

    // 환경 피해(함정 등) 깜빡임: iFrame 없이 시각 효과만
    private void StartHitBlink()
    {
        if (isGameOver) return;
        hitFlash?.Play(damageInvincibleTime);
    }

    // 공격 적중 시 짧은 히트 스탑(타격감 강화)
    private IEnumerator HitStopRoutine()
    {
        if (isHitStopRunning) yield break;
        if (Time.timeScale <= 0f) yield break;

        int version = ++hitStopVersion;
        isHitStopRunning = true;
        hitStopPreviousScale = Time.timeScale;
        hitStopPreviousFixed = Time.fixedDeltaTime;

        Time.timeScale = hitStopTimeScale;
        Time.fixedDeltaTime = 0.02f * Time.timeScale;

        yield return new WaitForSecondsRealtime(hitStopDuration);

        if (version == hitStopVersion)
            RestoreHitStop();
    }

    // A scene unload or disabled player can stop the coroutine before it restores global time.
    // Release only the values owned by this hit stop, preserving a menu's pause or another effect.
    private void RestoreHitStop()
    {
        if (!isHitStopRunning) return;
        ++hitStopVersion;
        if (Mathf.Approximately(Time.timeScale, hitStopTimeScale))
            Time.timeScale = hitStopPreviousScale;
        if (Mathf.Approximately(Time.fixedDeltaTime, 0.02f * hitStopTimeScale))
            Time.fixedDeltaTime = hitStopPreviousFixed;
        isHitStopRunning = false;
    }

    // 플레이어-적 충돌 일시 무시 루틴(연속 피격 완화)
    private IEnumerator IgnoreEnemyCollisionRoutine()
    {
        int pL = LayerMask.NameToLayer("Player");
        int eL = LayerMask.NameToLayer("Enemy");

        if (pL != -1 && eL != -1)
        {
            Physics2D.IgnoreLayerCollision(pL, eL, true);
            isIgnoringEnemyCollision = true;
            yield return new WaitForSeconds(0.5f);
            RestoreEnemyCollision();
        }
    }

    // 레이어 충돌 설정은 씬이 바뀌어도 유지되므로, 루틴이 중간에 끊겨도 반드시 되돌린다.
    private bool isIgnoringEnemyCollision;

    private void RestoreEnemyCollision()
    {
        if (!isIgnoringEnemyCollision)
            return;

        int pL = LayerMask.NameToLayer("Player");
        int eL = LayerMask.NameToLayer("Enemy");
        if (pL != -1 && eL != -1)
            Physics2D.IgnoreLayerCollision(pL, eL, false);
        isIgnoringEnemyCollision = false;
    }

    // 바라보는 방향 갱신(입력 기준)
    private void UpdateFacingDirection()
    {
        if (attackMovementLocked || isDashing || isKnockback || isMoveDelayed || isMeditating || IsControlBlocked ||
            isInventoryOpen || ChestRewardPanel.IsAnyOpen ||
            (playerStatus != null && !playerStatus.CanMove) || Mathf.Abs(moveInput.x) <= 0.01f)
            return;
        lastHorizontalDirection = Mathf.Sign(moveInput.x);
        transform.localScale = new Vector3(-Mathf.Sign(moveInput.x), 1, 1);
    }

    // 무기별 공격 박스 크기 반환
    private Vector2 GetWeaponAttackSize()
    {
        switch (currentWeapon)
        {
            case WeaponType.Sword: return new Vector2(1.95f, 1.2f);
            case WeaponType.Blunt: return new Vector2(1.55f, 1.9f);
            case WeaponType.Dagger: return new Vector2(1.45f, 1.0f);
            case WeaponType.Axe: return new Vector2(1.85f, 1.75f);
            case WeaponType.Scythe: return new Vector2(2.4f, 1.45f);
            default: return new Vector2(2.0f, 1.2f);
        }
    }

    // 무기별 공격 박스 전방 오프셋 반환
    private float GetWeaponOffset()
    {
        switch (currentWeapon)
        {
            case WeaponType.Sword: return 0.9f;
            case WeaponType.Blunt: return 0.75f;
            case WeaponType.Dagger: return 0.7f;
            case WeaponType.Axe: return 0.85f;
            case WeaponType.Scythe: return 1.15f;
            default: return 0.95f;
        }
    }

    // 무기별 넉백 수치 반환
    public float GetWeaponKnockbackPower()
    {
        switch (currentWeapon)
        {
            case WeaponType.Sword: return 4.5f;
            case WeaponType.Blunt: return 8.5f;
            case WeaponType.Dagger: return 2.6f;
            case WeaponType.Axe: return 7f;
            case WeaponType.Scythe: return 4f;
            default: return 5f;
        }
    }

    // 플레이어 사망 처리(DeathScene으로 이동)
    void GameOver()
    {
        if (isGameOver) return;
        isGameOver = true;
        CombatSound.Play(CombatSoundId.PlayerDeath);
        StopMeditating(true);
        //============== 보스 HP바 즉시 숨기기 ==============
        if (MainBossHealthUI.Instance != null)
            MainBossHealthUI.Instance.HideImmediate();
        if (MidBossHealthUI.Instance != null)
            MidBossHealthUI.Instance.HideImmediate();
        StopAllCoroutines();
        if (bodyCollider != null && ignoredThinFloorCollider != null)
        { Physics2D.IgnoreCollision(bodyCollider, ignoredThinFloorCollider, false); ignoredThinFloorCollider = null; }
        int playerLayerIndex = LayerMask.NameToLayer("Player"), enemyLayerIndex = LayerMask.NameToLayer("Enemy");
        if (playerLayerIndex != -1 && enemyLayerIndex != -1) Physics2D.IgnoreLayerCollision(playerLayerIndex, enemyLayerIndex, false);
        if (isHitStopRunning) { Time.timeScale = 1f; Time.fixedDeltaTime = .02f; isHitStopRunning = false; }
        StartCoroutine(GameOverRoutine());
    }

    private IEnumerator GameOverRoutine()
    {
        enabled = false;
        moveInput = Vector2.zero;
        isDashing = false;
        rb.gravityScale = originalGravity;
        var input = GetComponent<PlayerInput>();
        if (input != null) input.DeactivateInput();
        if (SaveData.Instance != null)
        {
            SaveData.Instance.persistent.deathCount++;

            // 사망 연출이나 데스씬 도중 종료해도 사망이 취소되지 않도록 결과를 바로 기록한다.
            // 실패하면 안내만 하고 진행한다. 데스씬 마지막 저장에서 다시 시도한다.
            if (SaveManager.Instance != null && SaveData.Instance.currentSlot > 0 &&
                !SaveManager.Instance.SaveDeathCheckpoint(
                    SaveData.Instance.currentSlot,
                    RunSoulReward.Calculate(SaveData.Instance.run)))
                SaveFailureNotice.Show();
        }
        yield return PlayerDeathMotion.Play(gameObject, animator, rb, groundLayer | thinFloorLayer);

        float t = 0f;

        while (t < fadeDuration)
        {
            t += Time.unscaledDeltaTime;
            if (fadeGroup != null) fadeGroup.alpha = Mathf.Lerp(0, 1, t / fadeDuration);
            yield return null;
        }

        // 사망 연출 중 열린 일시정지 등으로 멈춘 시간이 데스씬까지 넘어가지 않게 한다.
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        ShopInteractionState.IsPauseMenuOpen = false;
        SceneManager.LoadScene("DeathScene");
    }

    // 비활성 오브젝트까지 포함해서 InventoryUI 탐색
    private InventoryUI FindInventoryUIAnyState()
    {
        InventoryUI found = FindFirstObjectByType<InventoryUI>();
        if (found != null) return found;

        var all = Resources.FindObjectsOfTypeAll<InventoryUI>();
        foreach (var ui in all)
        {
            if (ui == null) continue;
            if (!ui.gameObject.scene.IsValid()) continue; // 에셋/프리팹 제외
            return ui;
        }

        return null;
    }

    // 목표 타일 높이에 맞는 점프 힘 계산
    private float CalculateJumpForceFromTiles()
    {
        float gravity = Mathf.Abs(Physics2D.gravity.y * originalGravity);
        if (gravity <= 0.0001f) return stats.jumpForce;

        float targetHeight = Mathf.Max(0.1f, tileHeight * jumpHeightInTiles);
        return Mathf.Sqrt(2f * gravity * targetHeight);
    }

    // 현재 상태에서 점프 가능한지 확인(코요테 타임/다단 점프 포함)
    private bool CanJumpNow()
    {
        if (currentJumpCount <= 0) return false;
        if (isGrounded) return true;
        if (coyoteTimer > 0f) return true;

        // 공중 추가 점프는 첫 점프를 소모했을 때만 허용
        return currentJumpCount < stats.maxJumpCount;
    }

    // 점프 입력 버퍼를 실제 점프로 소비
    private bool TryConsumeBufferedJump()
    {
        if (attackMovementLocked) return false;
        if (jumpBufferTimer <= 0f) return false;
        if (!CanJumpNow()) return false;

        bool isExtraJump = !isGrounded && coyoteTimer <= 0f
            && currentJumpCount < stats.maxJumpCount;
        suppressKnockbackAirAnimation = false;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, stats.jumpForce);
        currentJumpCount--;

        if (isExtraJump && animator != null && animator.HasState(0, AnimJumpState))
        {
            animator.SetBool(AnimIsGrounded, false);
            animator.SetFloat(AnimVerticalVelocity, stats.jumpForce);
            animator.Play(AnimJumpState, 0, 0f);
        }

        isJumpHeld = true;
        jumpHoldTimer = 0f;
        jumpBufferTimer = 0f;

        // 착지 직후 버퍼 점프 시에도 coyoteTimer를 소진해야 함
        // (isGrounded 여부와 무관하게 점프 성공 시 항상 초기화)
        coyoteTimer = 0f;
        hasBurnedGroundJumpAfterCoyote = true;
        MovementFXJump?.Invoke(MovementFXDirection);
        if (isExtraJump && stats.maxJumpCount >= 2)
            AudioManager.Instance?.PlayWorldSound(WorldSoundId.PlayerJump);

        return true;
    }

    // 머리 위 발판 모서리 걸림 시 좌우로 살짝 밀어주는 보정
    private void HandleCornerCorrection()
    {
        if (bodyCollider == null) return;
        if (isGrounded) return;
        if (rb.linearVelocity.y <= 0f) return;

        cornerCorrectionTimer -= Time.fixedDeltaTime;
        if (cornerCorrectionTimer > 0f) return;

        Bounds b = bodyCollider.bounds;
        float skin = 0.02f;
        Vector2 topLeft = new Vector2(b.min.x + skin, b.max.y);
        Vector2 topRight = new Vector2(b.max.x - skin, b.max.y);
        int ceilingMask = groundLayer | thinFloorLayer;

        bool hitLeft = Physics2D.Raycast(topLeft, Vector2.up, cornerCorrectionCheckDistance, ceilingMask);
        bool hitRight = Physics2D.Raycast(topRight, Vector2.up, cornerCorrectionCheckDistance, ceilingMask);

        // 한쪽만 걸렸을 때 반대쪽으로 밀기
        if (hitLeft == hitRight) return;

        float pushX = hitLeft ? cornerCorrectionPushX : -cornerCorrectionPushX;
        rb.position += new Vector2(pushX, 0f);
        cornerCorrectionTimer = cornerCorrectionCooldown;
    }

    // 현재 속도 비율(0~1)에 따라 가속/감속 계수 계산
    private float GetHorizontalControlRate(bool accelerating, bool grounded, float speed01)
    {
        speed01 = Mathf.Clamp01(speed01);

        if (grounded)
        {
            if (accelerating)
                return Mathf.Lerp(groundAccelAtLowSpeed, groundAccelAtHighSpeed, speed01);
            return Mathf.Lerp(groundDecelAtLowSpeed, groundDecelAtHighSpeed, speed01);
        }

        if (accelerating)
            return Mathf.Lerp(airAccelAtLowSpeed, airAccelAtHighSpeed, speed01);
        return Mathf.Lerp(airDecelAtLowSpeed, airDecelAtHighSpeed, speed01);
    }

    // 하강 시작 후 일정 시간 내 "아래" 신규 입력을 받으면 강화 하강 전환
    //============== 공중 강화 하강 ==============
    // 점프·낙하 중 아래 키를 새로 누르면 발동한다. (얇은 발판 하향 점프의 강화 하강과 별도)
    // 조건: 발밑 땅까지 airPlungeMinHeight 이상, 쿨다운 종료, 대시·넉백·경직·조작 잠금 아님
    private void TryStartAirPlunge()
    {
        if (isGrounded || isAirPlunging || isDownJumping || isGameOver || isMeditating) return;
        if (isDashing || isKnockback || isMoveDelayed || attackMovementLocked || IsControlBlocked || dialoguePhysicsLocked) return;
        if (Time.time < airPlungeReadyTime) return;
        if (playerStatus != null && !playerStatus.CanMove) return;
        if (TutorialManager.Instance != null && !TutorialManager.Instance.CanUseEmpoweredDownJump()) return;

        // 발밑 땅이 너무 가까우면 발동하지 않는다 (낮은 점프로 연타하는 것 방지)
        Vector2 origin = groundCheck != null ? (Vector2)groundCheck.position : (Vector2)transform.position;
        if (Physics2D.Raycast(origin, Vector2.down, airPlungeMinHeight, groundLayer | thinFloorLayer).collider != null)
            return;

        isAirPlunging = true;
        airPlungeStartY = transform.position.y;
        isJumpHeld = false;

        // 상승 중이면 즉시 하강으로 전환하고, 하강 중이면 속도를 보정한다
        float vy = rb.linearVelocity.y;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x,
            vy > 0f ? 0f : vy * empoweredDownJumpFallSpeedMultiplier);

        if (debugEmpoweredDownJump)
            Debug.Log($"[AirPlunge] Start y={airPlungeStartY:F2} t={Time.time:F3}");
    }

    private void LandAirPlunge()
    {
        isAirPlunging = false;
        airPlungeReadyTime = Time.time + Mathf.Max(0f, airPlungeCooldown);
        airGravityScale = originalGravity;

        float fallenDist = Mathf.Max(0f, airPlungeStartY - transform.position.y);
        if (debugEmpoweredDownJump)
            Debug.Log($"[AirPlunge] Landing impact fallen={fallenDist:F2} t={Time.time:F3}");

        ApplyEmpoweredDownJumpImpact(fallenDist);
        ApplyMoveDelay(empoweredDownJumpMoveDelay);
        if (HasPlungeParameter("EmpoweredLand", AnimatorControllerParameterType.Trigger))
        {
            empoweredLandingAnimationUntil = Time.time + .35f;
            animator.ResetTrigger("EmpoweredLand");
            animator.SetTrigger("EmpoweredLand");
        }
    }

    // 대시·넉백·자동 이동·대화 시작 시 공중 강화 하강을 취소한다 (충격 없음, 쿨다운 없음)
    private void CancelAirPlunge()
    {
        if (!isAirPlunging) return;
        isAirPlunging = false;
        airGravityScale = originalGravity;
    }

    private void HandleEmpoweredDownJumpInput()
    {
        if (!empowerWindowActive || isEmpoweredDownJump)
        {
            wasDownInputHeld = moveInput.y < -0.1f;
            return;
        }

        float elapsed = Time.time - downJumpStartTime;
        if (elapsed > empoweredDownJumpWindow)
        {
            empowerWindowActive = false;
            if (debugEmpoweredDownJump)
                Debug.Log($"[DownJump] Window expired (elapsed={elapsed:F3})");

            wasDownInputHeld = moveInput.y < -0.1f;
            return;
        }

        bool isDownHeld = moveInput.y < -0.1f;
        bool downPressedThisFrame = isDownHeld && !wasDownInputHeld;

        if (downPressedThisFrame)
        {
            if (TutorialManager.Instance != null && !TutorialManager.Instance.CanUseEmpoweredDownJump())
            {
                wasDownInputHeld = isDownHeld;
                return;
            }

            isEmpoweredDownJump = true;
            empowerWindowActive = false;

            // 강화 하강 전환 즉시 하강 속도 보정(체감 즉시 반영)
            if (rb.linearVelocity.y < 0f)
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, rb.linearVelocity.y * empoweredDownJumpFallSpeedMultiplier);

            if (debugEmpoweredDownJump)
                Debug.Log($"[DownJump] Empowered ON at elapsed={elapsed:F3}");
        }

        wasDownInputHeld = isDownHeld;
    }

    // 발밑 사각형 범위로 지면 접촉 여부 확인 (하향 점프 중 무시 발판 제외)
    // groundCheckSize: 인스펙터에서 설정한 너비/높이로 OverlapBox 수행
    private Collider2D FindGroundCollider()
    {
        Collider2D[] hits = Physics2D.OverlapBoxAll(groundCheck.position, groundCheckSize, 0f, groundLayer | thinFloorLayer);
        foreach (var hit in hits)
        {
            if (hit == null) continue;
            if (isDownJumping && ignoredThinFloorCollider != null && hit == ignoredThinFloorCollider) continue;
            return hit;
        }

        return null;
    }

    // 강화 하향 점프 착지 충격(범위 내 일반몹/중간보스 모두 데미지+넉백)
    // 강화 하강 착지 충격: 기본 데미지 + 낙하 거리 비례 데미지(유닛당 empoweredDownJumpDamagePerUnit)
    private void ApplyEmpoweredDownJumpImpact(float fallenDistance)
    {
        float totalDamage = empoweredDownJumpDamage + fallenDistance * empoweredDownJumpDamagePerUnit;

        Vector2 center = (Vector2)transform.position + empoweredDownJumpImpactOffset;
        Collider2D[] hits = Physics2D.OverlapBoxAll(center, empoweredDownJumpImpactSize, 0f, enemyLayer);

        HashSet<int> damagedRootIds = new HashSet<int>();
        int damagedCount = 0;

        Collider2D[] tutorialHits = Physics2D.OverlapBoxAll(center, empoweredDownJumpImpactSize, 0f, ~0);
        foreach (var tutorialHit in tutorialHits)
        {
            if (tutorialHit == null) continue;

            var swordWave = tutorialHit.GetComponentInParent<Stage1_BossSwordWave>();
            if (swordWave != null) swordWave.TakeDamage(totalDamage, transform.position);

            TutorialTrainingDummy tutorialDummy = FindTutorialDummy(tutorialHit);
            if (tutorialDummy == null) continue;
            if (TutorialManager.Instance != null && !TutorialManager.Instance.CanDamageTarget(tutorialDummy)) continue;

            int tutorialDummyId = tutorialDummy.GetInstanceID();
            if (!damagedRootIds.Add(tutorialDummyId)) continue;

            tutorialDummy.NotifyDamagedByEmpoweredDownJump();
            damagedCount++;

            if (debugEmpoweredDownJump)
                Debug.Log($"[DownJump] Destroy tutorial dummy {tutorialDummy.name}");
        }

        foreach (var hit in hits)
        {
            if (hit == null) continue;

            TutorialTrainingDummy dummy = FindTutorialDummy(hit);

            if (dummy != null)
            {
                continue;
            }

            IDamageable target = hit.GetComponentInParent<IDamageable>();
            if (target == null) continue;
            if (target is Stage1_BossSwordWave) continue; // already handled by the all-layer projectile query
            int rootId = (target as UnityEngine.Object)?.GetInstanceID() ?? 0;
            if (!damagedRootIds.Add(rootId)) continue;
            CombatSound.ApplyPlayerHit(target, totalDamage, transform.position);
            damagedCount++;
            if (debugEmpoweredDownJump)
                Debug.Log($"[DownJump] Hit {(target as MonoBehaviour)?.name}, dmg={totalDamage:F1}");
        }

        if (debugEmpoweredDownJump)
            Debug.Log($"[DownJump] Impact summary: colliders={hits.Length}, targetsDamaged={damagedCount}, totalDmg={totalDamage:F1}, dist={fallenDistance:F1}");
    }

    // 이동 지연 적용(중복 시 더 긴 시간 유지)
    private int DestroyTutorialDummiesInEmpoweredDownJumpRange(HashSet<int> damagedIds = null)
    {
        damagedIds ??= new HashSet<int>();

        Vector2 center = (Vector2)transform.position + empoweredDownJumpImpactOffset;
        Collider2D[] tutorialHits = Physics2D.OverlapBoxAll(center, empoweredDownJumpImpactSize, 0f, ~0);
        int destroyedCount = 0;

        foreach (var tutorialHit in tutorialHits)
        {
            if (tutorialHit == null) continue;

            TutorialTrainingDummy tutorialDummy = FindTutorialDummy(tutorialHit);
            if (tutorialDummy == null) continue;
            if (TutorialManager.Instance != null && !TutorialManager.Instance.CanDamageTarget(tutorialDummy)) continue;

            int tutorialDummyId = tutorialDummy.GetInstanceID();
            if (damagedIds != null && !damagedIds.Add(tutorialDummyId)) continue;

            tutorialDummy.NotifyDamagedByEmpoweredDownJump();
            destroyedCount++;

            if (debugEmpoweredDownJump)
                Debug.Log($"[DownJump] Destroy tutorial dummy {tutorialDummy.name}");
        }

        return destroyedCount;
    }

    private TutorialTrainingDummy FindTutorialDummy(Collider2D hit)
    {
        if (hit == null) return null;

        TutorialTrainingDummy dummy = hit.GetComponentInParent<TutorialTrainingDummy>();
        if (dummy != null) return dummy;

        return hit.GetComponentInChildren<TutorialTrainingDummy>(true);
    }

    public void ApplyMoveDelay(float delay)
    {
        float targetEnd = Time.time + Mathf.Max(0f, delay);
        if (!isMoveDelayed)
        {
            isMoveDelayed = true;
            moveInput.x = 0f;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            moveDelayEndTime = targetEnd;
            return;
        }

        moveDelayEndTime = Mathf.Max(moveDelayEndTime, targetEnd);
    }

    // 착지 시 낙하 데미지/스턴 처리(강화 하강 착지는 1회 무시)
    private void HandleLandingFallDamage()
    {
        if (!isTrackingFall)
        {
            ignoreFallDamageOnNextLanding = false;
            return;
        }

        float fallenHeight = fallStartY - transform.position.y;

        if (ignoreFallDamageOnNextLanding)
        {
            if (debugEmpoweredDownJump)
                Debug.Log($"[Fall] ignored after empowered landing (fallen={fallenHeight:F2})");

            ignoreFallDamageOnNextLanding = false;
            isTrackingFall = false;
            return;
        }

        if (!isDownJumping && fallenHeight >= fallDamageMinHeight)
        {
            // 낙하 거리 비례 데미지: 기본 데미지 + (초과 낙하 거리 × 거리 계수)
            float excessHeight = fallenHeight - fallDamageMinHeight;
            float totalFallDamage = fallDamageAmount + excessHeight * fallDamagePerUnit;

            // 튜토리얼의 체력 피해 방지 설정은 낙하 피해에도 똑같이 적용한다
            bool suppressHpDamage = TutorialManager.Instance != null &&
                TutorialManager.Instance.ShouldSuppressPlayerHpDamage();
            if (!suppressHpDamage)
                playerStatus.TakeDamage(totalFallDamage, transform.position);
            ApplyMoveDelay(fallDamageStunDelay);

            if (debugEmpoweredDownJump)
                Debug.Log($"[Fall] damage applied: fallen={fallenHeight:F2}, dmg={totalFallDamage:F1}(base={fallDamageAmount}+excess={excessHeight:F1}*{fallDamagePerUnit}), stun={fallDamageStunDelay}, hp={playerStatus.currentHp:F1}");

            if (playerStatus.currentHp <= 0f)
                GameOver();
        }

        isTrackingFall = false;
    }

    // 디버그 시각화: 무기 공격 박스 + 강화하강 충격 박스(인스펙터 토글)
    private void OnDrawGizmos()
    {
        float facing = transform.localScale.x;
        if (Mathf.Approximately(facing, 0f)) facing = 1f;

        float dir = -Mathf.Sign(facing);

        if (showWeaponAttackGizmo)
        {
            Vector2 size = GetWeaponAttackSize();
            Vector3 pos = transform.position + Vector3.right * dir * GetWeaponOffset();

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(pos, new Vector3(size.x, size.y, 0));
        }

        if (showEmpoweredImpactGizmo)
        {
            Gizmos.color = new Color(1f, 0.4f, 0.1f, 0.8f);
            Vector3 impactCenter = transform.position + (Vector3)empoweredDownJumpImpactOffset;
            Gizmos.DrawWireCube(impactCenter, new Vector3(empoweredDownJumpImpactSize.x, empoweredDownJumpImpactSize.y, 0f));
        }

        if (showGroundCheckGizmo && groundCheck != null)
        {
            // 파란색: 일반 지면(groundLayer) 감지 박스
            Gizmos.color = Color.blue;
            Gizmos.DrawWireCube(groundCheck.position, new Vector3(groundCheckSize.x, groundCheckSize.y, 0f));
            // 초록색: Ground2(thinFloorLayer) 감지 박스 — 동일 크기
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(groundCheck.position + Vector3.down * 0.02f,
                new Vector3(groundCheckSize.x * 0.9f, groundCheckSize.y, 0f));
        }
    }

    // 물리 프레임 이동 처리(관성/미끄러짐 제거 + 모서리 보정)
    void FixedUpdate()
    {
        if (dialoguePhysicsLocked)
        {
            rb.gravityScale = 0f;
            rb.linearVelocity = Vector2.zero;
            return;
        }

        if (isMeditating)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        if (isDashing || isKnockback) return;

        if (isAutoMovingForward && !attackMovementLocked)
        {
            HandleCornerCorrection();
            rb.gravityScale = originalGravity;
            rb.linearVelocity = new Vector2(autoMoveDirection * autoMoveSpeed, rb.linearVelocity.y);
            return;
        }

        if (isDownJumping)
        {
            // 하향 점프 중 확장 포인트(현재는 별도 처리 없음)
            return;
        }

        if (isMoveDelayed)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        if (!isKnockback && Mathf.Abs(moveInput.x) <= 0.01f && !isDownJumping)
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

        HandleCornerCorrection();

        float maxSpeed = stats.moveSpeed;
        if (playerStatus != null)
            maxSpeed *= playerStatus.MoveSpeedMultiplier;
        // 대쉬/피격/이동 지연이 풀린 뒤에도 이동 입력과 보는 방향이 일치하게 합니다.
        UpdateFacingDirection();
        float targetSpeedX = attackMovementLocked ? 0f : moveInput.x * maxSpeed;

        // 관성/미끄러짐 완전 제거: 항상 즉시 목표 속도로 고정
        if (Mathf.Abs(moveInput.x) <= 0.01f)
            targetSpeedX = 0f;

        // 지면 위 + 이동 입력 없음: gravityScale=0으로 중력 자체를 차단
        // velocity=0만으로는 Physics 스텝에서 중력이 재적용되어 경사 미끄러짐 발생
        // Ground2(얇은 발판) 위에서는 gravityScale=0 금지:
        //   Platform Effector 2D가 중력 방향 기준으로 일방통행을 계산하므로
        //   중력이 꺼지면 플레이어가 발판 안으로 빠지는 문제 발생
        bool isOnThinFloor = Physics2D.OverlapBox(groundCheck.position, groundCheckSize, 0f, thinFloorLayer) != null;

        bool isStationary = isGrounded
            && Mathf.Abs(targetSpeedX) <= 0.01f
            && !isDownJumping
            && !isOnThinFloor
            && rb.linearVelocity.y <= 0f;

        // 점프 버튼 유지 보정은 Update에서 정한 airGravityScale로 유지한다 (기본 중력으로 덮어쓰지 않음)
        rb.gravityScale = isStationary ? 0f : airGravityScale;

        float finalY = isStationary ? 0f : rb.linearVelocity.y;
        rb.linearVelocity = new Vector2(targetSpeedX, finalY);
    }

    // ------------------ 세이브 ------------------------
    // 현재 플레이어 상태를 SaveData에 저장
    public void UpdateSaveData()
    {
        if (runtimeState == null)
            runtimeState = GetComponent<PlayerRuntimeState>();

        runtimeState?.Capture();
    }

    // 저장된 플레이어 상태 적용
    public void LoadSaveData()
    {
        if (runtimeState == null)
            runtimeState = GetComponent<PlayerRuntimeState>();

        runtimeState?.Restore();
    }
}
