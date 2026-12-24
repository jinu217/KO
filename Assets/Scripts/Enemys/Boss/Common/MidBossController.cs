using System.Collections;
using UnityEngine;

// Basic Attack + Skills 데이터만 실행하는 중간보스 공통 컨트롤러
public class MidBossController : MonoBehaviour, IDamageable, IBossSkillContext
{
    private enum AttackGizmoSelection
    {
        All,
        BasicAttack,
        Skill1,
        Skill2,
        Skill3,
        Skill4,
        Skill5
    }

    [Header("데이터")]
    [Tooltip("보스의 체력, 이동, 기본 공격과 일반 스킬 설정이 들어 있는 데이터 에셋입니다.")]
    public BossDataBase data;
    [Header("레이어")]
    [Tooltip("공격 판정과 플레이어 탐색에 사용할 플레이어 레이어입니다.")]
    public LayerMask playerLayer;
    [Tooltip("벽 감지와 착지 판정에 사용할 지형 레이어입니다.")]
    public LayerMask wallLayer;
    [Header("감지 위치")]
    [Tooltip("보스 전방의 벽을 확인할 기준 위치입니다. 보스의 자식 오브젝트인 벽 감지 위치를 연결합니다.")]
    public Transform wallCheck;
    [SerializeField, Tooltip("플레이어와의 X축 차이가 이 값보다 작으면 방향을 전환하지 않습니다.")]
    private float turnDeadZone = 0.2f;
    [Header("기즈모")]
    [SerializeField, Tooltip("공격 범위 기즈모 표시 여부")] private bool showGizmos = true;
    [SerializeField, Tooltip("전체, 기본 공격 또는 확인할 스킬 하나를 선택")]
    private AttackGizmoSelection attackGizmoSelection = AttackGizmoSelection.All;
    [SerializeField, Tooltip("감지 범위, 추적 범위와 벽 감지선도 함께 표시")]
    private bool showDetectionGizmos;
    [Header("디버그")]
    [SerializeField, Tooltip("기본 공격과 스킬의 시작·종료 및 쿨타임 변경 내용을 콘솔에 출력합니다.")]
    private bool logSkillUsage = true;
    [SerializeField, Tooltip("실행 중 확인하기 위한 현재 체력입니다. 게임 시작 시 데이터의 최대 체력으로 초기화됩니다.")]
    protected float currentHp;

    [Header("사망 애니메이션")]
    [SerializeField, Tooltip("비워두면 자식 Animator에서 이름이 _Death로 끝나는 클립/상태를 찾습니다.")]
    private Animator deathAnimator;
    [SerializeField, Tooltip("특수한 상태 이름일 때만 입력. 예: Base Layer.MidBoss1_Death")]
    private string deathStateName;
    [SerializeField, Min(0f), Tooltip("사망 모션을 끝까지 재생한 뒤 마지막 자세를 유지하는 시간입니다.")]
    private float deathEndHold = 0.15f;

    protected Rigidbody2D rb;
    protected SpriteRenderer spriteRenderer;
    protected Collider2D bossCollider;
    private Collider2D playerBodyCollider;

    internal Collider2D FindStrikeFollowThrough(BossAttackStepData step, Bounds weapon)
    {
        if (bossCollider == null || !bossCollider.isActiveAndEnabled) return null;
        bool sweep = step.actionType == BossActionType.Slam || (Effects != null && Effects.SweepsPastBody(step));
        Bounds body = bossCollider.bounds;
        Vector2 authoredCenter = (Vector2)transform.position + new Vector2(
            LookDirection * step.hitboxOffset.x, step.hitboxOffset.y);
        // The impact pose can be above the player, or the blade can already be retracting.
        // Keep the original weapon query and also cover the intended swing at standing height.
        float origin = body.center.x;
        float weaponEnd = LookDirection > 0 ? weapon.max.x : weapon.min.x;
        float forward = (weaponEnd - origin) * LookDirection;
        float bottom = weapon.min.y;
        float top = weapon.max.y;
        if (sweep)
        {
            float authoredReach = (authoredCenter.x - origin) * LookDirection + step.hitboxSize.x * .5f;
            forward = Mathf.Max(forward, authoredReach);
            bottom = authoredCenter.y - step.hitboxSize.y * .5f;
            top = authoredCenter.y + step.hitboxSize.y * .5f;
            if (this is Stage1_MidBoss axe)
                forward = Mathf.Max(forward + axe.MeleeReachBonus, Mathf.Max(weapon.size.x, weapon.size.y));
        }
        const float tipAllowance = .35f;
        if (sweep && (weapon.min.y < bottom || weapon.max.y > top))
        {
            var tip = new Vector2(weaponEnd + LookDirection * tipAllowance * .5f, weapon.center.y);
            var atTip = Physics2D.OverlapBox(tip, new Vector2(tipAllowance, weapon.size.y + .30f), 0f, playerLayer);
            if (atTip != null) return atTip;
        }
        float front = origin + LookDirection * (Mathf.Max(0f, forward) + tipAllowance);
        float back = sweep ? origin - LookDirection * (body.extents.x + .45f) : origin;
        Vector2 size = new Vector2(Mathf.Abs(front - back), top - bottom + .30f);
        Vector2 center = new Vector2((front + back) * .5f, (bottom + top) * .5f);
        return Physics2D.OverlapBox(center, size, 0f, playerLayer);
    }

    internal Collider2D PlayerOverlappingBody()
    {
        if (bossCollider == null || !bossCollider.isActiveAndEnabled || playerTransform == null)
            return null;
        if (playerBodyCollider == null || playerBodyCollider.transform != playerTransform)
            playerBodyCollider = playerTransform.GetComponent<Collider2D>();
        if (playerBodyCollider == null || !playerBodyCollider.isActiveAndEnabled
            || (playerLayer.value & (1 << playerBodyCollider.gameObject.layer)) == 0
            || !bossCollider.bounds.Intersects(playerBodyCollider.bounds))
            return null;

        // Boss/player movement ignores collisions. Test the actual collider shapes at impact.
        var separation = bossCollider.Distance(playerBodyCollider);
        return separation.isValid && separation.isOverlapped ? playerBodyCollider : null;
    }
    protected Transform playerTransform;
    protected int lookDirection = 1;

    protected bool isChasing;
    protected bool isAttacking;
    protected bool isDead;
    private bool healthUIShown;
    public bool IsDead => isDead;
    public event System.Action Defeated;
    protected int currentPhase = 1;
    protected int currentSkillIndex = -1;
    private bool buffActive;
    private bool initialCooldownsApplied;
    // 공격 종료 플래그를 Animator가 한 번 평가한 뒤 다음 패턴을 시작한다.
    private int nextCombatFrame = -1;
    protected bool AnimatorRecoveryPending => Time.frameCount <= nextCombatFrame;
    protected void DeferNextCombatAction() => nextCombatFrame = Time.frameCount + 1;
    private float lastBasicTime = -999f;
    private float[] lastSkillTimes;
    private int[] skillUseCounts;
    private bool[] distanceCooldownReduced;
    private Coroutine buffRoutine;
    private float moveMultiplier = 1f;
    private float damageMultiplier = 1f;
    private float attackSpeedMultiplier = 1f;
    private float cooldownMultiplier = 1f;
    private float basicCooldownMultiplier = 1f;
    private float defenseBonus;
    private float moveAdd;
    private float damageAdd;
    private float attackSpeedAdd;
    private float cooldownAdd;
    private float basicCooldownAdd;
    private float maxHpBonus;

     //============== FX 연동 시작 ==============
    // BossEffects는 같은 오브젝트에 붙어 있으며, 파생 클래스(Stage4_MidBoss 등)에서 Effects?.BeginSkill(...) 형태로 사용합니다.
    private BossEffects fxCache;
    private bool fxSearched;
    protected BossEffects Effects
    {
        get
        {
            if (!fxSearched) { fxCache = GetComponent<BossEffects>(); fxSearched = true; }
            return fxCache;
        }
    }

    // BossEffects / BossClipEffects가 이펙트 방향을 정할 때 사용 (1 = 오른쪽, -1 = 왼쪽)
    public int FXDirection => lookDirection < 0 ? -1 : 1;

    // 추적 이동 중일 때만 true → 먼지 이펙트에 사용 (BossEffects 쪽에서 지면 판정과 시작 지연도 추가로 확인)
    public bool FXChasing => !isDead && !isAttacking && !dialoguePaused && isChasing
        && rb != null && Mathf.Abs(rb.linearVelocity.x) > 0.05f;
    //============== FX 연동 끝 ==============

    //============== 피격 연출 연동 시작 ==============
    // BossHitFeedback은 같은 오브젝트에 붙어 있으면 자동으로 찾고, 없으면 아무 일도 하지 않습니다.
    private BossHitFeedback hitFeedbackCache;
    private bool hitFeedbackSearched;
    protected BossHitFeedback HitFeedback
    {
        get
        {
            if (!hitFeedbackSearched) { hitFeedbackCache = GetComponent<BossHitFeedback>(); hitFeedbackSearched = true; }
            return hitFeedbackCache;
        }
    }
    //============== 피격 연출 연동 끝 ==============

    
    //============== 대화 중 AI 정지 ==============
    protected bool dialoguePaused;

    public void SetDialoguePaused(bool paused)
    {
        dialoguePaused = paused;

        if (paused)
        {
            StopMove();

            if (rb != null)
                rb.angularVelocity = 0f;
        }
    }

    // 플레이어를 처음 인식했을 때 보스별 추가 처리를 위한 훅
    protected virtual void OnPlayerDetected()
    {
        Effects?.PlayNotice(lookDirection);
    }

    // 사망 애니메이션 이후, 보스 비활성화 전에 실행할 추가 처리
    protected virtual IEnumerator BeforeDeactivateAfterDeath()
    {
        yield break;
    }

    protected virtual void Awake()
    {
        EnemyVisualSorting.Install(gameObject);
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        bossCollider = GetComponent<Collider2D>();
    }

    protected virtual void Start()
    {
        if (data == null)
        {
            Debug.LogError($"{name}에 MidBossData가 연결되지 않았습니다.");
            enabled = false;
            return;
        }

        // 이번 회차에 이미 처치한 보스면 다시 등장시키지 않는다 (상점 저장 후 이어하기로 재처치 방지)
        if (IsDefeatedThisRun())
        {
            RestoreDefeatedState();
            return;
        }

        currentHp = data.maxHp;
        GameObject player = GameObject.FindWithTag("Player");
        if (player != null)
        {
            playerTransform = player.transform;
            playerBodyCollider = player.GetComponent<Collider2D>();
            if (bossCollider != null && playerBodyCollider != null)
                Physics2D.IgnoreCollision(bossCollider, playerBodyCollider, true);
        }

        lastSkillTimes = new float[data.skills != null ? data.skills.Count : 0];
        // 실제 초기 쿨타임은 플레이어를 최초 인식하는 순간 적용한다.
        lastBasicTime = -999f;
    }

    protected virtual void Update()
    {
        if (data == null || isDead) return;
        FindAndDetectPlayer();
        // 대화 중에는 페이즈 변경 및 전투 AI를 실행하지 않습니다.
        if (dialoguePaused)
        {
            StopMove();
            return;
        }
        UpdatePhase();
        ApplyInitialCooldownsOnFirstDetection();
        // 스킬 실행 중 이동은 BossSkillExecutor가 담당합니다.
        if (isAttacking || AnimatorRecoveryPending) return;
        if (UpdatePriorityBehavior()) { StopMove(); return; }
        if (!CanRunCombatAI()) { StopMove(); return; }
        if (!isChasing || playerTransform == null) { StopMove(); return; }

        ReduceDashSkillCooldownsByDistance();
        FacePlayer();
        BossSkillData skill = GetReadySkill(out int index) ?? GetBasicAttackData();
        if (!InCastRange(skill)) return;
        StopMove();

        if (index >= 0) runningSkill = StartCoroutine(ExecuteSkill(skill, index));
        else if (skill != null && Time.time >= lastBasicTime + AdjustBasicCooldown(skill.cooldown))
            runningSkill = StartCoroutine(ExecuteSkill(skill, -1));
    }

    protected virtual void FixedUpdate()
    {
        if (data == null || isDead || dialoguePaused || isAttacking || AnimatorRecoveryPending || !CanRunCombatAI() || !isChasing || playerTransform == null) return;
        BossSkillData skill = GetReadySkill(out _) ?? GetBasicAttackData();
        if (InCastRange(skill)) { StopMove(); return; }
        if (IsWallInFront()) { StopMove(); return; }
        float moveSpeed = (data.chaseSpeed * moveMultiplier + moveAdd) * GetExternalMoveMultiplier();
        rb.linearVelocity = new Vector2(lookDirection * Mathf.Max(0f, moveSpeed), rb.linearVelocity.y);
    }

    private void FindAndDetectPlayer()
    {
        if (playerTransform == null)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null)
                playerTransform = player.transform;
        }

        if (playerTransform == null)
            return;

        float distance = Vector2.Distance(
            transform.position,
            playerTransform.position
        );

        if (!isChasing && distance <= data.detectRange)
        {
            isChasing = true;

            //============== 최초 감지 이벤트 ==============
            OnPlayerDetected();

            // 보스별 조건을 통과한 경우에만 HP UI를 표시합니다.
            ShowHealthUIIfAllowed();
        }
        else if (isChasing && distance > data.chaseRange)
        {
            isChasing = false;
        }
    }

    // 일반 미드보스는 즉시 표시합니다.
    // 메인보스는 조우 대사가 끝날 때까지 표시를 보류할 수 있습니다.
    protected virtual bool CanShowHealthUIOnDetection()
    {
        return true;
    }

    protected void ShowHealthUIIfAllowed()
    {
        if (healthUIShown || !CanShowHealthUIOnDetection())
            return;

        healthUIShown = true;
        ShowHealthUI();
    }


    // 최초 인식 시 일반 공격은 즉시 준비하고, 나머지 스킬은 쿨타임이 50% 지난 상태로 시작한다.
    private void ApplyInitialCooldownsOnFirstDetection()
    {
        if (initialCooldownsApplied || !isChasing) return;

        initialCooldownsApplied = true;
        lastBasicTime = -999f;
        EnsureTimers();

        for (int i = 0; i < lastSkillTimes.Length; i++)
        {
            BossSkillData skill = GetSkillData(i);
            float cooldown = skill != null ? AdjustCooldown(skill.cooldown) : 0f;
            lastSkillTimes[i] = Time.time - cooldown * 0.5f;
        }
    }

    private void FacePlayer()
    {
        float delta = playerTransform.position.x - transform.position.x;
        if (Mathf.Abs(delta) <= turnDeadZone) return;
        lookDirection = delta > 0f ? 1 : -1;
        ApplyFacingDirection();
    }

    // 보스별 시각 하이어라키에 맞게 방향 전환 방법을 재정의합니다.
    protected virtual void ApplyFacingDirection()
    {
        if (spriteRenderer != null) spriteRenderer.flipX = lookDirection < 0;
    }

    private BossSkillData GetReadySkill(out int index)
    {
        index = -1;
        if (data.skills == null) return null;
        EnsureTimers();
        for (int i = 0; i < data.skills.Count; i++)
        {
            BossSkillData skill = GetSkillData(i);
            if (skill == null || currentPhase < skill.minimumPhase) continue;
            float remaining = lastSkillTimes[i] + AdjustCooldown(skill.cooldown) - Time.time;
            bool normalReady = remaining <= 0f;
            bool forceReady = skill.forceCastMinDistance > 0f
                && skill.forceCastRemainingCooldown > 0f
                && remaining <= skill.forceCastRemainingCooldown
                && Vector2.Distance(transform.position, playerTransform.position) >= skill.forceCastMinDistance;
            if (!normalReady && !forceReady) continue;
            if ((buffActive || IsExternalBuffBlocking()) && skill.HasBuff) continue;
            if (!InCastRange(skill)) continue;
            index = i;
            return skill;
        }
        return null;
    }

    private bool InCastRange(BossSkillData skill)
    {
        if (skill == null || playerTransform == null) return false;
        return skill.castRange <= 0f || Vector2.Distance(transform.position, playerTransform.position) <= skill.castRange;
    }

    private Coroutine runningSkill;

    protected void InterruptCurrentSkill()
    {
        if (runningSkill == null) return;
        StopCoroutine(runningSkill);
        runningSkill = null;
        Effects?.EndSkill();
        OnSkillExecutionFinished(currentSkillIndex);
        currentSkillIndex = -1;
        isAttacking = false;
        DeferNextCombatAction();
        StopMove();
    }

    private IEnumerator ExecuteSkill(BossSkillData skill, int index)
    {
        isAttacking = true;
        currentSkillIndex = index;
        StopMove();
        if (index < 0) lastBasicTime = Time.time;
        else
        {
            EnsureTimers();
            lastSkillTimes[index] = Time.time;
            skillUseCounts[index]++;
            distanceCooldownReduced[index] = false;
        }
        LogSkillDebug(index < 0 ? "기본 공격 시작" : $"{index + 1}스킬 시작", skill);
        Effects?.BeginSkill(skill, index);
        OnSkillExecutionStarted(skill, index);
        yield return BossSkillExecutor.Execute(skill, this);
        yield return WaitForSkillAnimation(skill, index);
        Effects?.EndSkill();
        OnSkillExecutionFinished(index);
        LogSkillDebug(index < 0 ? "기본 공격 종료" : $"{index + 1}스킬 종료", skill);
        currentSkillIndex = -1;
        isAttacking = false;
        DeferNextCombatAction();
        runningSkill = null;
    }

    private void EnsureTimers()
    {
        int count = data.skills != null ? data.skills.Count : 0;
        if (lastSkillTimes == null || lastSkillTimes.Length != count)
            lastSkillTimes = new float[count];
        if (skillUseCounts == null || skillUseCounts.Length != count)
            skillUseCounts = new int[count];
        if (distanceCooldownReduced == null || distanceCooldownReduced.Length != count)
            distanceCooldownReduced = new bool[count];
    }

    protected bool IsWallInFront()
    {
        if (wallCheck == null) return false;
        return Physics2D.Raycast(wallCheck.position, Vector2.right * lookDirection, data.wallCheckDistance, wallLayer).collider != null;
    }

    protected void StopMove()
    {
        if (rb != null) rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
    }

    private float AdjustCooldown(float value)
        => Mathf.Max(0f, (value * cooldownMultiplier + cooldownAdd) * GetExternalCooldownMultiplier());
    private float AdjustBasicCooldown(float value)
        => Mathf.Max(0f, (value * basicCooldownMultiplier + basicCooldownAdd) * GetExternalBasicCooldownMultiplier());

    public virtual void TakeDamage(float damage, Vector2 sourcePos, bool applyKnockback = false, bool applyIFrame = false)
    {
        if (isDead) return;
        float actualDamage = Mathf.Max(0f, damage - defenseBonus) * (1f - buffDamageReduction);
        currentHp -= actualDamage;
        if (actualDamage > 0f) CombatSound.ConfirmPlayerHit(this);
        if (actualDamage > 0f) Effects?.PlayHit(sourcePos);
        UpdateHealthUI();
        isChasing = true;

        if (currentHp <= 0f)
        {
            // 마지막 일격: 피격 연출을 끊고 색/속도를 복구한 뒤 사망 처리
            HitFeedback?.Cancel();
            Die();
        }
        else if (actualDamage > 0f)
        {
            // 공격 중/대화 중에는 히트스톱을 건너뛰고 깜빡임만 재생
            HitFeedback?.Play(!isAttacking && !dialoguePaused);
        }
    }

    protected virtual void Die()
    {
        if (isDead) return;
        Effects?.EndSkill();
        Effects?.PlayDeath();
        isDead = true;
        //====== 코인 지급 ======
        CoinReward coinReward = GetComponent<CoinReward>();
        if (coinReward != null)
        {
            coinReward.GiveCoin();
        }
        //====== 처치 기록 ======
        currentHp = 0f;
        isChasing = false;
        isAttacking = false;
        currentSkillIndex = -1;
        RecordKill();
        HideHealthUI();
        // 공격, 돌진, 점프, 버프 및 페이즈 진입의 남은 실행을 취소합니다.
        StopAllCoroutines();
        buffRoutine = null;
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            rb.simulated = false;
        }
        foreach (Collider2D collider in GetComponentsInChildren<Collider2D>(true))
            collider.enabled = false;
        StartCoroutine(PlayDeathAndDeactivate());
    }

    protected virtual Animator GetDeathAnimator()
    {
        if (deathAnimator != null) return deathAnimator;
        foreach (Animator candidate in GetComponentsInChildren<Animator>(true))
        {
            if (candidate.runtimeAnimatorController == null) continue;
            foreach (AnimationClip clip in candidate.runtimeAnimatorController.animationClips)
                if (clip != null && clip.name.EndsWith("_Death", System.StringComparison.OrdinalIgnoreCase))
                    return candidate;
        }
        return GetComponentInChildren<Animator>(true);
    }

    private bool FindDeathState(Animator animator, out int hash, out float length)
    {
        hash = 0; length = 0f;
        if (animator == null || animator.runtimeAnimatorController == null) return false;
        if (!string.IsNullOrWhiteSpace(deathStateName))
        {
            string path = deathStateName.Contains(".") ? deathStateName : "Base Layer." + deathStateName;
            hash = Animator.StringToHash(path);
            return animator.HasState(0, hash);
        }
        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
        {
            if (clip == null || !clip.name.EndsWith("_Death", System.StringComparison.OrdinalIgnoreCase)) continue;
            int candidate = Animator.StringToHash("Base Layer." + clip.name);
            if (!animator.HasState(0, candidate)) continue;
            hash = candidate; length = clip.length;
            return true;
        }
        return false;
    }

    private IEnumerator PlayDeathAndDeactivate()
    {
        Animator animator = GetDeathAnimator();
        if (FindDeathState(animator, out int stateHash, out float clipLength)
            && animator.gameObject.activeInHierarchy)
        {
            animator.enabled = true;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.speed = 1f;
            animator.applyRootMotion = false;
            foreach (var parameter in animator.parameters)
            {
                if (parameter.type == AnimatorControllerParameterType.Trigger)
                    animator.ResetTrigger(parameter.nameHash);
                else if (parameter.type == AnimatorControllerParameterType.Bool)
                {
                    if (parameter.name == "IsDead") animator.SetBool(parameter.nameHash, true);
                    else if (parameter.name == "IsAttacking" || parameter.name == "IsChasing")
                        animator.SetBool(parameter.nameHash, false);
                }
                else if (parameter.type == AnimatorControllerParameterType.Float)
                {
                    if (parameter.name == "MoveSpeed") animator.SetFloat(parameter.nameHash, 0f);
                    else if (parameter.name == "AttackSpeed") animator.SetFloat(parameter.nameHash, 1f);
                }
            }
            // Direct entry avoids pending attack transitions. Setup disables Death self-transitions.
            animator.Play(stateHash, 0, 0f);
            yield return null;
            float elapsed = 0f;
            while (animator != null && animator.isActiveAndEnabled)
            {
                var state = animator.GetCurrentAnimatorStateInfo(0);
                if (state.fullPathHash == stateHash && state.normalizedTime >= 1f) break;
                // Fallback only for a controller that unexpectedly exits/interrupts Death.
                if (state.fullPathHash != stateHash && elapsed > Mathf.Max(clipLength, 1f) + 1f) break;
                elapsed += animator.updateMode == AnimatorUpdateMode.UnscaledTime
                    ? Time.unscaledDeltaTime : Time.deltaTime;
                yield return null;
            }
            if (deathEndHold > 0f) yield return new WaitForSeconds(deathEndHold);
        }
        // 사망 후 대화
        yield return BeforeDeactivateAfterDeath();

        // 처치 후 대화까지 끝난 시점에 처치 기록을 남긴다.
        RecordDefeatedThisRun();

        // Retain the original event order: deactivate first, then notify room clear/rewards.
        gameObject.SetActive(false);
        Defeated?.Invoke();
    }

    //============== 회차 내 처치 기록 ==============
    private string DefeatId => gameObject.scene.name + "/" + name;

    private bool IsDefeatedThisRun()
    {
        var ids = SaveData.Instance != null ? SaveData.Instance.run?.defeatedBossIds : null;
        return ids != null && ids.Contains(DefeatId);
    }

    private void RecordDefeatedThisRun()
    {
        if (SaveData.Instance == null || SaveData.Instance.run == null)
            return;

        SaveData.Instance.run.defeatedBossIds ??= new System.Collections.Generic.List<string>();
        if (!SaveData.Instance.run.defeatedBossIds.Contains(DefeatId))
            SaveData.Instance.run.defeatedBossIds.Add(DefeatId);
    }

    // 보상·처치 수 기록 없이 처치된 상태로만 만든다 (문/방 클리어 판정은 정상 처리됨)
    private void RestoreDefeatedState()
    {
        isDead = true;
        currentHp = 0f;
        isChasing = false;
        isAttacking = false;
        currentSkillIndex = -1;
        gameObject.SetActive(false);
        Defeated?.Invoke();
    }

    public Transform BossTransform => transform;
    public Rigidbody2D BossBody => rb;
    public LayerMask PlayerLayer => playerLayer;
    public int LookDirection => lookDirection;
    public Vector2 PlayerPosition => playerTransform != null ? playerTransform.position : transform.position;
    public bool IsWallAhead() => IsWallInFront();
    public bool IsGrounded()
    {
        if (bossCollider == null) return false;
        Bounds bounds = bossCollider.bounds;
        Vector2 origin = new Vector2(bounds.center.x, bounds.min.y + 0.03f);
        float width = Mathf.Max(0.1f, bounds.size.x * 0.75f);
        return Physics2D.BoxCast(origin, new Vector2(width, 0.08f), 0f, Vector2.down, 0.12f, wallLayer).collider != null;
    }
    public float GetDistanceToGround()
    {
        if (bossCollider == null) return 0f;
        Bounds bounds = bossCollider.bounds;
        RaycastHit2D hit = Physics2D.Raycast(new Vector2(bounds.center.x, bounds.min.y + 0.03f), Vector2.down, 100f, wallLayer);
        return hit.collider != null ? hit.distance : 0f;
    }
    public virtual void RefreshSkillDirection()
    {
        // 보스 공통: 시전 시작 방향을 유지. 추적 이동은 Update/FixedUpdate의
        // isAttacking 검사로 차단하며 돌진 등 실행기 자체 이동은 허용합니다.
        if (isDead || isAttacking) return;
        if (playerTransform != null) FacePlayer();
    }
    public virtual void OnSkillAttackHit(BossAttackStepData step) { }
    protected virtual BossSkillData GetBasicAttackData() => data.basicAttack;
    protected virtual void OnSkillExecutionStarted(BossSkillData skill, int index) { }
    // 게임플레이 효과 실행이 끝나도 필요한 마무리 모션 동안 AI 잠금을 유지합니다.
    protected virtual IEnumerator WaitForSkillAnimation(BossSkillData skill, int index) { yield break; }
    protected virtual void OnSkillExecutionFinished(int index) { }
    protected virtual BossSkillData GetSkillData(int index)
    {
        if (data.skills == null || index < 0 || index >= data.skills.Count) return null;
        return data.skills[index];
    }
    protected virtual float GetExternalMoveMultiplier() => 1f;
    protected virtual float GetExternalAttackSpeedMultiplier() => 1f;
    protected virtual float GetExternalDamageMultiplier() => 1f;
    protected virtual float GetExternalCooldownMultiplier() => 1f;
    protected virtual float GetExternalBasicCooldownMultiplier() => 1f;
    protected virtual bool IsExternalBuffBlocking() => false;
    protected virtual bool CanRunCombatAI() => true;
    protected virtual bool UpdatePriorityBehavior() => false;
    protected void ResetAllSkillCooldowns()
    {
        lastBasicTime = -999f;
        EnsureTimers();
        for (int i = 0; i < lastSkillTimes.Length; i++) lastSkillTimes[i] = -999f;
    }

    [Header("돌진 스킬 거리 쿨타임 감소")]
    [SerializeField, Min(0f), Tooltip("돌진 공격이 포함된 일반 스킬 사용 후, 플레이어가 이 거리 이상 멀어지면 해당 주기의 남은 쿨타임을 한 번 50% 줄입니다. 0이면 공통 자동 감소를 끕니다. 기본 공격과 전용 욕망 스킬은 제외합니다.")]
    private float dashCooldownReductionDistance = 6f;

    protected virtual float GetDashCooldownReductionDistance(int skillIndex)
        => dashCooldownReductionDistance;

    private void ReduceDashSkillCooldownsByDistance()
    {
        if (data.skills == null) return;
        for (int i = 0; i < data.skills.Count; i++)
        {
            float distance = GetDashCooldownReductionDistance(i);
            if (distance <= 0f) continue;
            BossSkillData skill = GetSkillData(i);
            if (skill == null || skill.excludeDistanceCooldownReduction || !skill.HasActive || skill.active?.attackSteps == null) continue;
            foreach (BossAttackStepData step in skill.active.attackSteps)
            {
                if (step == null || step.actionType != BossActionType.DashAttack) continue;
                TryReduceRemainingSkillCooldownByDistance(i, distance);
                break;
            }
        }
    }

    // 보스 전용 규칙에서도 호출한다. 해당 스킬을 한 번 이상 사용한 뒤,
    // 한 쿨타임 주기당 한 번만 현재 남은 쿨타임을 지정 배율로 줄인다.
    protected bool TryReduceRemainingSkillCooldownByDistance(int skillIndex, float minimumDistance, float remainingMultiplier = 0.5f)
    {
        if (data == null || playerTransform == null || isDead || isAttacking)
            return false;

        EnsureTimers();
        if (skillIndex < 0 || skillIndex >= lastSkillTimes.Length
            || skillUseCounts[skillIndex] <= 0 || distanceCooldownReduced[skillIndex])
            return false;

        BossSkillData skill = GetSkillData(skillIndex);
        if (skill == null || skill.excludeDistanceCooldownReduction || Vector2.Distance(transform.position, playerTransform.position) < minimumDistance)
            return false;

        float cooldown = AdjustCooldown(skill.cooldown);
        float remaining = lastSkillTimes[skillIndex] + cooldown - Time.time;
        if (remaining <= 0f)
            return false;

        float multiplier = Mathf.Clamp01(remainingMultiplier);
        float reducedRemaining = remaining * multiplier;
        lastSkillTimes[skillIndex] = Time.time + reducedRemaining - cooldown;
        distanceCooldownReduced[skillIndex] = true;
        if (logSkillUsage)
        {
            float distance = Vector2.Distance(transform.position, playerTransform.position);
            Debug.Log($"[BossSkill] {name} | {skillIndex + 1}스킬 거리 쿨타임 감소 | "
                + $"거리 {distance:F2}/{minimumDistance:F2} | 남은 시간 {remaining:F2}s → {reducedRemaining:F2}s", this);
        }
        return true;
    }

    protected void LogSkillDebug(string state, BossSkillData skill)
    {
        if (!logSkillUsage || skill == null) return;
        float distance = playerTransform != null
            ? Vector2.Distance(transform.position, playerTransform.position)
            : -1f;
        Debug.Log($"[BossSkill] {name} | {state} | {skill.skillName} | "
            + $"Phase {currentPhase} | 거리 {(distance >= 0f ? distance.ToString("F2") : "없음")} | 쿨타임 {skill.cooldown:F2}s", this);
    }
    protected virtual void UpdatePhase() { currentPhase = 1; }
    protected virtual void ShowHealthUI() => MidBossHealthUI.Instance?.Show(name, currentHp, data.maxHp);
    protected virtual void UpdateHealthUI() => MidBossHealthUI.Instance?.UpdateHP(currentHp);
    protected virtual void HideHealthUI() => MidBossHealthUI.Instance?.Hide();
    protected virtual void RecordKill()
    {
        if (SaveData.Instance != null) SaveData.Instance.run.midBossKillCount++;
    }
    public float GetSkillDamage(float baseDamage)
        => Mathf.Max(0f, (baseDamage * damageMultiplier + damageAdd) * GetExternalDamageMultiplier());
    public float GetSkillDelay(float baseDelay)
        => baseDelay / Mathf.Max(0.01f, (data != null ? Mathf.Max(.1f, data.attackSpeed) : 1f) * (attackSpeedMultiplier + attackSpeedAdd) * GetExternalAttackSpeedMultiplier());

    public void ApplySkillBuff(BossBuffSkillData buff)
    {
        if (isDead || buff == null || buff.duration <= 0f || buff.effects == null || buff.effects.Count == 0) return;
        if (buffRoutine != null) StopCoroutine(buffRoutine);
        buffRoutine = StartCoroutine(BuffRoutine(buff));
    }

    private float buffDamageReduction;
    private float buffRegenPercent;

    private IEnumerator BuffRoutine(BossBuffSkillData buff)
    {
        ResetBuff();
        buffActive = true;
        foreach (BossBuffEffectData effect in buff.effects) ApplyEffect(effect);
        float end = Time.time + buff.duration;
        while (!isDead && Time.time < end)
        {
            yield return null;
            if (!isDead && buffRegenPercent > 0f)
            {
                float elapsed = Mathf.Min(Time.deltaTime, Mathf.Max(0f, end - (Time.time - Time.deltaTime)));
                currentHp = Mathf.Min(data.maxHp + maxHpBonus,
                    currentHp + data.maxHp * buffRegenPercent * .01f * elapsed);
                UpdateHealthUI();
            }
        }
        ResetBuff();
        buffActive = false;
        buffRoutine = null;
    }

    private void ApplyEffect(BossBuffEffectData effect)
    {
        float factor = effect.valueMode == BossBuffValueMode.Multiply ? effect.value
            : effect.valueMode == BossBuffValueMode.Percent ? 1f + effect.value / 100f : 1f;
        switch (effect.stat)
        {
            // 이 두 항목의 value는 배율 모드와 관계없이 백분율로 입력한다.
            case BossBuffStat.DamageReduction:
                buffDamageReduction = Mathf.Clamp01(buffDamageReduction + effect.value * .01f);
                break;
            case BossBuffStat.HealthRegeneration:
                buffRegenPercent += Mathf.Max(0f, effect.value);
                break;
            case BossBuffStat.MoveSpeed:
                if (effect.valueMode == BossBuffValueMode.Add) moveAdd += effect.value; else moveMultiplier *= factor;
                break;
            case BossBuffStat.Damage:
                if (effect.valueMode == BossBuffValueMode.Add) damageAdd += effect.value; else damageMultiplier *= factor;
                break;
            case BossBuffStat.AttackSpeed:
                if (effect.valueMode == BossBuffValueMode.Add) attackSpeedAdd += effect.value; else attackSpeedMultiplier *= factor;
                break;
            case BossBuffStat.Cooldown:
                if (effect.valueMode == BossBuffValueMode.Add) cooldownAdd += effect.value; else cooldownMultiplier *= factor;
                break;
            case BossBuffStat.BasicAttackCooldown:
                if (effect.valueMode == BossBuffValueMode.Add) basicCooldownAdd += effect.value; else basicCooldownMultiplier *= factor;
                break;
            case BossBuffStat.Defense: defenseBonus += effect.value; break;
            case BossBuffStat.MaxHp:
                float maxHpFactor = effect.valueMode == BossBuffValueMode.Add ? 1f : factor;
                float bonus = effect.valueMode == BossBuffValueMode.Add ? effect.value : data.maxHp * (maxHpFactor - 1f);
                maxHpBonus += bonus;
                currentHp += Mathf.Max(0f, bonus);
                UpdateHealthUI();
                break;
        }
    }

    private void ResetBuff()
    {
        if (maxHpBonus != 0f)
        {
            currentHp = Mathf.Min(currentHp, data.maxHp);
            maxHpBonus = 0f;
            UpdateHealthUI();
        }
        moveMultiplier = damageMultiplier = attackSpeedMultiplier = cooldownMultiplier = 1f;
        basicCooldownMultiplier = 1f;
        defenseBonus = 0f;
        buffDamageReduction = buffRegenPercent = 0f;
        moveAdd = damageAdd = attackSpeedAdd = cooldownAdd = basicCooldownAdd = 0f;
    }

    protected virtual void OnDrawGizmos()
    {
        if (!showGizmos || data == null) return;
        if (showDetectionGizmos)
        {
            Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(transform.position, data.detectRange);
            Gizmos.color = Color.red; Gizmos.DrawWireSphere(transform.position, data.chaseRange);
            if (wallCheck != null) { Gizmos.color = Color.white; Gizmos.DrawRay(wallCheck.position, Vector2.right * lookDirection * data.wallCheckDistance); }
        }

        // 기본공격과 모든 스킬의 각 타격 단계는 서로 독립된 Size/Offset으로 표시한다.
        if (attackGizmoSelection == AttackGizmoSelection.All
            || attackGizmoSelection == AttackGizmoSelection.BasicAttack)
            DrawSkillHitboxes(data.basicAttack, Color.cyan);

        if (data.skills == null) return;
        Color[] skillColors =
        {
            new Color(1f, 0.35f, 1f),
            new Color(0.2f, 1f, 0.35f),
            new Color(1f, 0.55f, 0.1f),
            new Color(0.3f, 0.65f, 1f),
            new Color(1f, 0.2f, 0.2f)
        };

        if (attackGizmoSelection == AttackGizmoSelection.All)
        {
            for (int i = 0; i < data.skills.Count; i++)
                DrawSkillHitboxes(data.skills[i], skillColors[i % skillColors.Length]);
            return;
        }

        int selectedSkillIndex = (int)attackGizmoSelection - (int)AttackGizmoSelection.Skill1;
        if (selectedSkillIndex >= 0 && selectedSkillIndex < data.skills.Count)
            DrawSkillHitboxes(data.skills[selectedSkillIndex], skillColors[selectedSkillIndex % skillColors.Length]);
    }

    private void DrawSkillHitboxes(BossSkillData skill, Color baseColor)
    {
        if (skill == null || !skill.HasActive || skill.active?.attackSteps == null) return;

        int direction = lookDirection == 0 ? 1 : lookDirection;
        int visibleHitIndex = 0;

        foreach (BossAttackStepData step in skill.active.attackSteps)
        {
            if (!HasAttackHitbox(step)) continue;

            // 같은 스킬의 연타는 밝기를 달리해 각 공격 범위를 구분한다.
            float brightness = Mathf.Lerp(0.55f, 1f, (visibleHitIndex % 3) / 2f);
            Gizmos.color = new Color(
                baseColor.r * brightness,
                baseColor.g * brightness,
                baseColor.b * brightness,
                1f
            );

            Vector3 center = transform.position + new Vector3(
                direction * step.hitboxOffset.x,
                step.hitboxOffset.y,
                0f
            );
            if (Effects != null && Effects.TryWeaponImpact(step, out var weaponPoint))
                center = weaponPoint + Vector3.up * (step.hitboxSize.y * .5f);
            Vector3 size = step.hitboxSize;
            if (Effects != null && Effects.TryPunchGeometry(skill == data.basicAttack ? -1 : data.skills.IndexOf(skill),
                skill.active.attackSteps.IndexOf(step), out _, out var fist)) { center = fist.center; size = fist.size; }
            Gizmos.DrawWireCube(center, size);
            visibleHitIndex++;
        }
    }

    private static bool HasAttackHitbox(BossAttackStepData step)
    {
        if (step == null) return false;
        if (step.hitboxSize.x <= 0f || step.hitboxSize.y <= 0f) return false;

        if (step.actionType == BossActionType.PullPlayer) return true;
        if (step.attackCount <= 0) return false;

        return step.actionType == BossActionType.MeleeAttack
            || step.actionType == BossActionType.DashAttack
            || step.actionType == BossActionType.Slam
            || step.actionType == BossActionType.PersistentHitbox;
    }
}
