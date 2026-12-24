using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
public sealed class BossEffects : MonoBehaviour
{
    public const float Main4AttackFXScale = 1.15f;
    public MobEffects.Effect attack = new MobEffects.Effect { flipY = true };
    public MobEffects.Effect shot = new MobEffects.Effect();
    public MobEffects.Effect hit = new MobEffects.Effect();
    public MobEffects.Effect death = new MobEffects.Effect { columns = 24, scale = 1.3f };
    public MobEffects.Effect notice = new MobEffects.Effect { columns = 1, fps = 20, scale = 1.5f, artFacesRight = false };
    public MobEffects.Effect chase = new MobEffects.Effect { columns = 8, fps = 16, scale = 2.5f, offset = new Vector2(-.3f, .05f), artFacesRight = false };
    [Min(1)] public float pixelsPerUnit = 64;
    [Min(.05f)] public float chaseInterval = .18f;
    public string sortingLayerOverride = "";
    public int sortingOrderOffset = 5;
    public int stage;
    public bool mainBoss;
    public MobEffects.Effect upward = new MobEffects.Effect();
    public MobEffects.Effect horizontal = new MobEffects.Effect();
    public MobEffects.Effect spin = new MobEffects.Effect();
    public MobEffects.Effect punch = new MobEffects.Effect();
    public MobEffects.Effect dash = new MobEffects.Effect { fps = 20, scale = 3.5f, artFacesRight = false };
    [Header("둔기 / 도끼 보스 가로베기 이펙트")]
    [Min(.01f)] public float midBoss1HorizontalScale = 1.35f;
    public float midBoss1HorizontalHeight = .25f;
    public float additionalHeavyHorizontalHeight = .15f;
    public Transform weaponAnchor;
    public Animator motionAnimator;
    [System.Serializable]
    public class ImpactTiming
    {
        public AnimationClip clip;
        public float horizontalImpact;
        public float[] impacts;
    }
    public ImpactTiming[] comboTimings;
    public enum Kind { None, Down, Up, Horizontal, Thrust, Spin, Punch, Uppercut }
    [System.Serializable]
    public class StepOverride
    {
        public int skillIndex = -1, stepIndex, pulse;
        public Kind kind;
        public float angle;
        public Vector2 offset;
    }
    public StepOverride[] overrides;
    BossSkillData executing;
    int skillIndex;
    public bool UsesExtendedThrust => stage == 3 && mainBoss && skillIndex == 1 && executing != null;
    BossAttackStepData currentStep;
    readonly Dictionary<BossAttackStepData, int> pulses = new Dictionary<BossAttackStepData, int>();
    MobEffectInstance dashInstance;
    Vector3 previousPosition;
    float lastDashMotion;
    MidBossController enemy;
    bool noticed;
    float movingTime;
    [Min(0)] public float chaseStartDelay = .3f;
    Collider2D body;
    float nextDust;
    MobEffectInstance dust;

    void Awake() { enemy = GetComponent<MidBossController>(); body = GetComponent<Collider2D>(); if (motionAnimator == null) motionAnimator = GetComponentInChildren<Animator>(true); }
    void OnEnable() { nextDust = 0; movingTime = 0; noticed = false; previousPosition = transform.position; }
    MainBoss1AttackSlash basicSlash;
    MainBoss1Skill1Slash skill1Slash;
    void OnDisable() { MainBoss1AttackSlash.Clear(ref basicSlash); MainBoss1Skill1Slash.Clear(ref skill1Slash); EndSkill(); if (dust != null) Destroy(dust.gameObject); dust = null; }
    Vector3 Center() { return body != null ? body.bounds.center : transform.position; }
    Vector3 Feet() { Vector3 p = Center(); if (body != null) p.y = body.bounds.min.y; return p; }
    void Update()
    {
        if (enemy == null || !enemy.FXChasing || !Grounded() || (stage == 1 && !mainBoss && !MidOneRunning()))
        { movingTime = 0; if (dust != null) dust.StopAndFade(); dust = null; return; }
        movingTime += Time.deltaTime;
        if (movingTime < chaseStartDelay) return;
        if (dust != null)
        {
            dust.transform.position = ChaseOrigin() + new Vector3(chase.offset.x * enemy.FXDirection, chase.offset.y, 0);
            dust.SetFacing(enemy.FXDirection, chase.artFacesRight);
            return;
        }
        if (Time.time < nextDust) return;
        nextDust = Time.time + chaseInterval;
        dust = Play(chase, ChaseOrigin(), enemy.FXDirection);
    }
    public void BeginSkill(BossSkillData skill, int index)
    { EndSkill(); executing = skill; skillIndex = index; pulses.Clear(); }
    public void BeginStep(BossAttackStepData step) { currentStep = step; }
    public void EndStep() { currentStep = null; ClearDash(); GetComponent<BossAudio>()?.StopMovement(); }
    public void EndSkill() { executing = null; EndStep(); }
    void ClearDash() { if (dashInstance != null) Destroy(dashInstance.gameObject); dashInstance = null; }
    BossClipEffects clipEffects;
    bool ClipOwnsAttack
    {
        get
        {

            if(stage==1 || stage==4 && mainBoss)return false;
            if (clipEffects == null) clipEffects = GetComponentInChildren<BossClipEffects>(true);
            return clipEffects != null && clipEffects.OwnsCurrentAttack;
        }
    }
    void LateUpdate()
    {
        MainBoss1AttackSlash.UpdateRuntime(this, ref basicSlash);
        MainBoss1Skill1Slash.UpdateRuntime(this, ref skill1Slash);
        if (enemy != null && dust != null)
            AlignTrail(dust.GetComponent<SpriteRenderer>(), MovementContact(enemy.FXDirection), enemy.FXDirection);
        if (ClipOwnsAttack) { ClearDash(); previousPosition = transform.position; return; }
        Vector3 delta = transform.position - previousPosition;
        previousPosition = transform.position;
        // Boxing footwork needs horizontal travel, not gravity/contact jitter.
        bool translated = mainBoss && stage == 4 ? Mathf.Abs(delta.x) > .001f : delta.sqrMagnitude > .000001f;
        if (translated) lastDashMotion = Time.time;
        bool moving = Time.time - lastDashMotion < .08f;
        bool retreat = IsRetreatStep(currentStep);
        bool dashStep = currentStep != null && (currentStep.actionType == BossActionType.DashAttack || retreat ||
            (mainBoss && stage == 4 && skillIndex == 3 && currentStep.actionType == BossActionType.MoveForward));
        if (!dashStep || !moving || enemy == null || enemy.IsDead) { ClearDash(); return; }
        float travelDirection = enemy.FXDirection * (retreat ? -1 : 1);
        Vector3 contact = MovementContact(travelDirection, retreat);
        if (dashInstance == null) dashInstance = Play(dash, contact, travelDirection, true);
        if (dashInstance != null)
        {
            dashInstance.transform.localScale=Vector3.one*dash.scale*1.5f*(mainBoss&&stage==4&&skillIndex==3?2.5f/3.5f:1);
            dashInstance.SetFacing(travelDirection, dash.artFacesRight);
            dashInstance.transform.rotation = Quaternion.identity;
            AlignTrail(dashInstance.GetComponent<SpriteRenderer>(), contact, travelDirection);
        }
    }
    public static bool IsRetreatStep(BossAttackStepData step)
        => step != null && ((step.actionType == BossActionType.Jump && step.jumpForce.x < 0)
            || ((step.actionType == BossActionType.MoveForward || step.actionType == BossActionType.DashAttack) && step.moveSpeed < 0));
    public bool UsesHeavyWeapon()
    {
        if ((stage == 1 && !mainBoss) || (stage == 2 && mainBoss)) return true;
        if (weaponAnchor == null) return false;
        string name = weaponAnchor.name.ToLowerInvariant();
        return name == "axe" || name == "club" || name == "mace" || name == "hammer";
    }
    float HeavyHorizontalHeight => midBoss1HorizontalHeight + additionalHeavyHorizontalHeight;
    bool MidOneRunning()
    {
        if (motionAnimator == null || !motionAnimator.isActiveAndEnabled) return false;
        foreach (var clip in motionAnimator.GetCurrentAnimatorClipInfo(0))
            if (clip.weight > .5f && clip.clip.name.ToLowerInvariant().Contains("run")) return true;
        return false;
    }
    Vector3 ChaseOrigin() => MovementContact(enemy.FXDirection) - new Vector3(chase.offset.x * enemy.FXDirection, chase.offset.y, 0);
    public Vector3 MovementContact(float direction, bool rear = false)
    {
        var root = motionAnimator != null ? motionAnimator.transform : transform;
        if(mainBoss && stage==3)rear=false;
        foreach (var foot in root.GetComponentsInChildren<SpriteRenderer>(true))
            if (foot.name == (rear ? "Foot_B" : "Foot_F") && foot.sprite != null)
            {
                var b = VisibleBounds(foot);
                float x = !rear && stage == 1 && !mainBoss ? RearFeet(root, direction).x : (direction > 0 ? b.min.x : b.max.x) - direction * .08f;
                return new Vector3(x, b.min.y, foot.transform.position.z);
            }
        return Feet();
    }
    // Authored front leg is Foot_F, independent of facing or stride.
    public static Vector3 RearFeet(Transform root, float direction)
    {
        foreach (var foot in root.GetComponentsInChildren<Transform>(true))
            if (foot.name == "Foot_F")
                return foot.TransformPoint(new Vector3(-.4f, -.65f, 0));
        return root.position;
    }

    // The contact point is the leading bottom edge, not the sheet centre.
    public static void AlignTrail(SpriteRenderer sr, Vector3 contact, float facing)
    {
        if (sr == null || sr.sprite == null) return;
        Bounds bounds = VisibleBounds(sr);
        Vector3 edge = new Vector3(facing > 0 ? bounds.max.x : bounds.min.x, bounds.min.y, sr.transform.position.z);
        sr.transform.position += contact - edge;
    }

    // Cache alpha silhouettes by texture rectangle, including dynamically created FX frames.
    // Row endpoints retain exact extrema even when the foot is rotated or mirrored.
    static readonly Dictionary<(Texture2D, Rect), Vector2[]> silhouettes = new Dictionary<(Texture2D, Rect), Vector2[]>();
    public static Bounds VisibleBounds(SpriteRenderer renderer) => VisibleBounds(renderer, out _);
    static Bounds VisibleBounds(SpriteRenderer renderer, out Vector3 bottom)
    {
        bottom = renderer != null ? renderer.transform.position : Vector3.zero;
        if (renderer == null || renderer.sprite == null) return new Bounds();
        var sprite = renderer.sprite;
        Rect rect = sprite.rect;
        var key = (sprite.texture, rect);
        if (!silhouettes.TryGetValue(key, out var points))
        {
            var previous = RenderTexture.active;
            RenderTexture rt = null; Texture2D readable = null;
            try
            {
                rt = RenderTexture.GetTemporary(sprite.texture.width, sprite.texture.height, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(sprite.texture, rt); RenderTexture.active = rt;
                int w = Mathf.RoundToInt(rect.width), h = Mathf.RoundToInt(rect.height);
                readable = new Texture2D(w, h, TextureFormat.RGBA32, false);
                readable.ReadPixels(rect, 0, 0); readable.Apply();
                var pixels = readable.GetPixels32(); var edge = new List<Vector2>();
                for (int y = 0; y < h; y++)
                {
                    int min = w, max = -1;
                    for (int x = 0; x < w; x++) if (pixels[y * w + x].a > 0) { min = Mathf.Min(min, x); max = x; }
                    if (max < 0) continue;
                    edge.Add(new Vector2(min, y)); edge.Add(new Vector2(max + 1, y));
                    edge.Add(new Vector2(min, y + 1)); edge.Add(new Vector2(max + 1, y + 1));
                }
                points = edge.ToArray(); silhouettes[key] = points;
            }
            finally
            {
                RenderTexture.active = previous;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (readable != null) { if (Application.isPlaying) Destroy(readable); else DestroyImmediate(readable); }
            }
        }
        if (points.Length == 0) return new Bounds(renderer.transform.position, Vector3.zero);
        Bounds bounds = new Bounds(); bool first = true;
        float lowest = float.PositiveInfinity, left = 0, right = 0;
        foreach (var pixel in points)
        {
            Vector2 p = (pixel - sprite.pivot) / sprite.pixelsPerUnit;
            if (renderer.flipX) p.x = -p.x;
            if (renderer.flipY) p.y = -p.y;
            Vector3 world = renderer.transform.TransformPoint(p);
            if (world.y < lowest - .00001f) { lowest = world.y; left = right = world.x; }
            else if (Mathf.Abs(world.y - lowest) <= .00001f) { left = Mathf.Min(left, world.x); right = Mathf.Max(right, world.x); }
            if (first) { bounds = new Bounds(world, Vector3.zero); first = false; } else bounds.Encapsulate(world);
        }
        bottom = new Vector3((left + right) * .5f, lowest, renderer.transform.position.z);
        return bounds;
    }
    public static Vector3 VisibleBottom(SpriteRenderer renderer, Matrix4x4? sampled=null)
    {
        VisibleBounds(renderer,out var bottom);
        if(!sampled.HasValue)return bottom;
        var sprite=renderer.sprite;float lowest=float.PositiveInfinity,left=0,right=0;
        foreach(var pixel in silhouettes[(sprite.texture,sprite.rect)])
        {
            Vector2 p=(pixel-sprite.pivot)/sprite.pixelsPerUnit;
            if(renderer.flipX)p.x=-p.x;if(renderer.flipY)p.y=-p.y;
            Vector3 world=sampled.Value.MultiplyPoint3x4(p);
            if(world.y<lowest-.00001f){lowest=world.y;left=right=world.x;}
            else if(Mathf.Abs(world.y-lowest)<=.00001f){left=Mathf.Min(left,world.x);right=Mathf.Max(right,world.x);}
        }
        return new Vector3((left+right)*.5f,lowest,renderer.transform.position.z);
    }
    public bool TryWeaponImpact(BossAttackStepData step, out Vector3 point)
    {
        point = default;
        if (stage != 3 || mainBoss || step.actionType != BossActionType.Slam || weaponAnchor == null) return false;
        var blade = weaponAnchor.GetComponent<SpriteRenderer>();
        if (blade == null || blade.sprite == null) return false;
        VisibleBounds(blade, out point);
        return true;
    }

    Vector3 DashOrigin() => MovementContact(enemy.FXDirection) - new Vector3(dash.offset.x * enemy.FXDirection, dash.offset.y, 0);
    int StepIndex(BossAttackStepData step) => executing?.active?.attackSteps?.IndexOf(step) ?? -1;
    int Ordinal(BossAttackStepData step, int pulse)
    {
        int n = pulse;
        if (executing?.active?.attackSteps == null) return n;
        foreach (var s in executing.active.attackSteps)
        {
            if (ReferenceEquals(s, step)) break;
            if (s != null && (s.actionType == BossActionType.MeleeAttack || s.actionType == BossActionType.Slam ||
                (stage == 4 && mainBoss && s.actionType == BossActionType.DashAttack))) n += Mathf.Max(1, s.attackCount);
        }
        return n;
    }
    int TotalHits()
    {
        int n = 0;
        if (executing?.active?.attackSteps != null)
            foreach (var s in executing.active.attackSteps)
                if (s != null && (s.actionType == BossActionType.MeleeAttack || s.actionType == BossActionType.Slam)) n += Mathf.Max(1, s.attackCount);
        return n;
    }
    // Clip seconds shared by gameplay and scene sampling. Values come from the
    // authored attack poses; movement/landing-only actions keep their own clocks.
    static readonly Dictionary<string, float[]> MotionImpacts = new Dictionary<string, float[]>
    {
        { "MainBoss1_Attack", new[] { 8f / 12f, 19f / 12f } },
        { "MainBoss1_Prepared_Attack", new[] { 8f / 12f, 19f / 12f } },
        { "MainBoss1_Prepared_Attack_Phase3", new[] { 8f / 12f, 19f / 12f } },
        { "MainBoss1_skill1", new[] { 3f / 12f, 12f / 12f, 24f / 12f } },
        { "MainBoss1_Prepared_skill1", new[] { 3f / 12f, 12f / 12f, 24f / 12f } },
        { "MainBoss1_Prepared_skill1_Phase3", new[] { 3f / 12f, 12f / 12f, 24f / 12f } },
        { "MidBoss4_Skill1", new[] { .85f, 1.94f } },
        { "MidBoss5_Attack", new[] { 32f / 12f } },
        { "MidBoss2_Attack", new[] { 6f / 12f, 13f / 12f } },
        { "MidBoss2_Skill2", new[] { 5f / 12f, 10f / 12f, 15f / 12f, 20f / 12f, 25f / 12f } },
        { "MidBoss2_Skill2-2", new[] { 5f / 12f, 11f / 12f, 17f / 12f, 23f / 12f, 29f / 12f } },
        { "MidBoss2_Skill2-3", new[] { 5f / 12f, 11f / 12f, 17f / 12f, 23f / 12f, 29f / 12f } },
        { "MidBoss2_Skill3", new[] { 14f / 12f } },
        { "MidBoss2_Skill3-2", new[] { 14f / 12f } },
        { "MidBoss2_Skill3-3", new[] { 14f / 12f } },
        { "MainBoss2_Attack", new[] { 16f / 12f } },
        { "MainBoss2_Skill1", new[] { 9f / 12f, 23f / 12f } },
        { "MainBoss2_Skill2", new[] { 14f / 12f, 24f / 12f } },
        { "MidBoss3_Attack", new[] { .70f, 1.42f } },
        { "MainBoss3_Attack", new[] { .50f, 1.10f } },
        { "MainBoss3_Skill1", new[] { .60f } },
        { "MainBoss3_Skill2", new[] { .34f, .59f, .84f, 1.09f } },
        { "MidBoss4_Attack", new[] { .60f, 1.30f, 2.25f } }
    };
    public static int ClipSkillIndex(int stageNumber, bool main, string clipName, int fallback)
    {
        string name = clipName.ToLowerInvariant();
        if (stageNumber == 3 && !main)
        {
            if (name == "midboss3_skill1") return 2; // buff
            if (name == "midboss3_skill2") return 0; // rush
            if (name == "midboss3_skill3") return 1; // leap
        }
        if (stageNumber == 3 && main && name == "mainboss3_skill3") return 3;
        if (stageNumber == 2 && main && name == "mainboss2_skill3") return 3;
        return fallback;
    }
    public bool TryMotionImpact(AnimationClip clip, int ordinal, out float impact)
    {
        impact = 0;
        if (clip == null || ordinal < 0) return false;
        if (clip.name.StartsWith("MainBoss5_"))
        {
            int n = 0;
            foreach (var cue in clip.events)
                if (cue.stringParameter == "Attack.Slam" || cue.stringParameter.StartsWith("Skill1.Hit."))
                {
                    if (n++ == ordinal) { impact = cue.time; return true; }
                }
        }
        if (MotionImpacts.TryGetValue(clip.name, out var authored) && ordinal < authored.Length)
        { impact = authored[ordinal]; return true; }
        if (comboTimings != null)
            foreach (var timing in comboTimings)
                if (timing.clip == clip && timing.impacts != null && ordinal < timing.impacts.Length)
                { impact = timing.impacts[ordinal]; return true; }
        return false;
    }
    public static bool TryMovementWindow(AnimationClip clip, BossActionType action, out float start, out float end)
    {
        start = end = 0;
        if (clip == null) return false;
        if (clip.name == "MidBoss3_Skill2" && action == BossActionType.DashAttack)
        { start = 1.08f; end = 2.08f; return true; }
        if (clip.name == "MidBoss3_Skill3")
        {
            if (action == BossActionType.Jump) { start = .85f; end = 1.60f; return true; }
            if (action == BossActionType.Slam) { start = end = 1.60f; return true; }
        }
        if (clip.name == "MainBoss3_Skill2" && action == BossActionType.DashAttack)
        { start = 1.38f; end = 1.88f; return true; }
        return false;
    }
    AnimationClip TimedClip(BossAttackStepData step, int pulse)
    {
        if ((stage == 1 && !mainBoss) || step == null || step.actionType != BossActionType.MeleeAttack || motionAnimator == null
            || motionAnimator.runtimeAnimatorController == null) return null;
        int ordinal = Ordinal(step, pulse);
        var current = motionAnimator.GetCurrentAnimatorClipInfo(0);
        foreach (var info in current)
            if (info.weight > .5f && TryMotionImpact(info.clip, ordinal, out _) &&
                SkillIndexForClip(info.clip) == skillIndex)
                return info.clip;
        foreach (var clip in motionAnimator.runtimeAnimatorController.animationClips)
        {
            int index = SkillIndexForClip(clip);
            if (index == skillIndex && TryMotionImpact(clip, ordinal, out _)) return clip;
        }
        return null;
    }
    int SkillIndexForClip(AnimationClip clip)
    {
        int index = -1;
        var match = System.Text.RegularExpressions.Regex.Match(clip.name.ToLowerInvariant(), @"skill([1-9])");
        if (match.Success) index = int.Parse(match.Groups[1].Value) - 1;
        if (clip.name.Contains("Combo3")) index = 1;
        return ClipSkillIndex(stage, mainBoss, clip.name, index);
    }
    public bool HasMotionTiming(BossAttackStepData step, int pulse = 0) => step != null && !step.useAuthoredHitbox && TimedClip(step, pulse) != null;
    public bool ImpactAllowed { get; private set; } = true;
    public IEnumerator WaitForImpact(BossAttackStepData step, int pulse)
    {
        ImpactAllowed = true;
        // Dedicated landing/finisher steps own their timing, not the interrupted combo clip.
        if (step.useAuthoredHitbox) yield break;
        if (stage == 1 && !mainBoss)
        {
        // MidBoss1: 모든 콤보 타격을 실제 클립 시각까지 판정과 FX 함께 보류한다.
        if (stage != 1 || mainBoss || TotalHits() < 2 ||
            motionAnimator == null || comboTimings == null) yield break;
        float waited = 0;
        while (motionAnimator.isActiveAndEnabled && enemy != null && !enemy.IsDead && waited < 8f)
        {
            bool matched = false, pending = false;
            var state = motionAnimator.GetCurrentAnimatorStateInfo(0);
            foreach (var clip in motionAnimator.GetCurrentAnimatorClipInfo(0))
                foreach (var timing in comboTimings)
                    if (timing.clip == clip.clip)
                    {
                        int ordinal = Ordinal(step, pulse);
                        float impact = timing.impacts != null && ordinal < timing.impacts.Length
                            ? timing.impacts[ordinal] : ordinal == TotalHits() - 1 ? timing.horizontalImpact : -1f;
                        matched = true;
                        pending |= state.normalizedTime * clip.clip.length + .001f < impact;
                    }
            if (matched && !pending) yield break;
            if (!matched && waited > .4f) yield break;
            waited += Time.deltaTime;
            yield return null;
        }
            yield break;
        }
        var targetClip = TimedClip(step, pulse);
        if (targetClip == null) yield break;
        TryMotionImpact(targetClip, Ordinal(step, pulse), out float targetImpact);
        ImpactAllowed = false;
        bool entered = false;
        float missing = 0, stalled = 0, previous = -1;
        while (motionAnimator != null && motionAnimator.isActiveAndEnabled && enemy != null && !enemy.IsDead)
        {
            bool matched = false;
            var state = motionAnimator.GetCurrentAnimatorStateInfo(0);
            foreach (var info in motionAnimator.GetCurrentAnimatorClipInfo(0))
                if (info.clip == targetClip && info.weight > .5f)
                {
                    matched = entered = true;
                    float now = state.normalizedTime * targetClip.length;
                    if (now + .001f >= targetImpact) { ImpactAllowed = true; yield break; }
                    stalled = now > previous + .00001f ? 0 : stalled + Time.deltaTime;
                    previous = now;
                }
            // Interrupted/missing/frozen motion must never produce a delayed ghost hit.
            if (!matched) { missing += Time.deltaTime; if (entered || missing > .5f) yield break; }
            if (stalled > 1f) yield break;
            yield return null;
        }
    }
    Kind Resolve(BossAttackStepData step, int pulse, out float angle)
    {
        Kind kind = ResolveExisting(step, pulse, out angle);
        if (!BossMotionFXSettings.Applies(this)) return kind;
        kind = BossMotionFXSettings.Resolve(this, step, skillIndex, Ordinal(step, pulse), kind);
        if (kind == Kind.Horizontal) angle = -90;
        return kind;
    }
    internal bool SweepsPastBody(BossAttackStepData step)
    {
        int pulse = pulses.TryGetValue(step, out int played) ? Mathf.Max(0, played - 1) : 0;
        var kind = Resolve(step, pulse, out _);
        if (kind == Kind.Punch) return step.stepName != null && step.stepName.Contains("훅");
        return kind == Kind.Down || kind == Kind.Up || kind == Kind.Horizontal || kind == Kind.Spin;
    }
    Kind ResolveExisting(BossAttackStepData step, int pulse, out float angle)
    {
        angle = 0;
        int ordinal = Ordinal(step, pulse), index = StepIndex(step);
        if (step.actionType == BossActionType.SpawnPrefab) return Kind.None;
        if (stage == 1 && mainBoss && step.actionType == BossActionType.DashAttack) return Kind.None;
        if (MainBoss1SlashComparison.UseOriginal(this))
            return MainBoss1SlashComparison.Settings.Resolve(step, skillIndex, ordinal, TotalHits(), out angle);
        if (stage == 4 && mainBoss)
        {
            if (skillIndex == 1 && ordinal == 1) return Kind.Uppercut;
            if (skillIndex == 0 && ordinal == 3) { angle = 20; return Kind.Punch; }
            if (skillIndex == 3) { angle = ordinal % 2 == 0 ? -25 : 25; return Kind.Punch; }
            return Kind.Punch;
        }
        if (stage == 4 && !mainBoss && skillIndex < 0 && StepIndex(step) == 2) return Kind.Thrust;
        if (step.actionType == BossActionType.DashAttack)
            return mainBoss && stage == 5 && skillIndex == 2 && index == 2 ? Kind.Spin : Kind.None;
        if (step.actionType == BossActionType.Slam) return Kind.Down;
        if (stage == 1)
        {
            if (mainBoss) return (skillIndex < 0 && ordinal == 0) || (skillIndex == 0 && ordinal == 2) ? Kind.Horizontal : Kind.Down;
            return TotalHits() >= 2 && ordinal == TotalHits() - 1 ? Kind.Horizontal : Kind.Down;
        }
        if (stage == 2)
        {
            if (!mainBoss)
            {
                if (skillIndex == 2) return Kind.Down;
                if (skillIndex == 1) return Kind.Thrust;
                return ordinal % 2 == 0 ? Kind.Thrust : Kind.Up;
            }
            if (skillIndex < 0) return Kind.Up;
            if (skillIndex == 1) return ordinal == 0 ? Kind.Up : Kind.Down;
            return Kind.Down;
        }
        if (stage == 3)
        {
            if (!mainBoss) return skillIndex < 0 && ordinal == 1 ? Kind.Up : Kind.Down;
            if (skillIndex == 1) return Kind.Thrust;
            if (step.actionType == BossActionType.PersistentHitbox || (skillIndex < 0 && ordinal == 0)) return Kind.Spin;
            return Kind.Down;
        }
        if (stage == 4)
        {
            if (skillIndex == 0 || skillIndex == 1) return Kind.Spin;
            return ordinal >= 2 ? Kind.Thrust : Kind.Down;
        }
        if (stage == 5)
        {
            if (skillIndex == 0)
            {
                if (!mainBoss)
                {
                    switch (pulse % 5)
                    {
                        case 0: angle = -45; return Kind.Thrust;
                        case 1: return Kind.Up;
                        case 2: angle = 45; return Kind.Thrust;
                        case 3: return Kind.Down;
                        default: return Kind.Thrust;
                    }
                }
                switch (pulse % 4)
                { case 0: return Kind.Down; case 1: return Kind.Spin; case 2: return Kind.None; default: return Kind.Thrust; }
            }
            if (step.actionType == BossActionType.PersistentHitbox) return Kind.Spin;
        }
        return Kind.Down;
    }
    public Kind ResolveForPreview(BossSkillData skill, int index, BossAttackStepData step, int pulse, out float angle)
    {
        var oldSkill = executing; int oldIndex = skillIndex;
        try
        {
            executing = skill; skillIndex = index;
            Kind kind = Resolve(step, pulse, out angle);
            if (overrides != null) foreach (var rule in overrides)
                if (rule.skillIndex == index && rule.stepIndex == StepIndex(step) && rule.pulse == pulse)
                { kind = rule.kind; angle = rule.angle; break; }
            return kind;
        }
        finally { executing = oldSkill; skillIndex = oldIndex; }
    }
    // The same opaque knuckle edge drives gameplay contact and the rear FX.
    // Project the silhouette along the forearm, respecting sprite flips and rig scale.
    public static Vector3 PunchContactPoint(SpriteRenderer hand,out Vector3 axis)
    {
        var bounds=VisibleBounds(hand);
        var arm=hand.transform.parent!=null?hand.transform.parent.GetComponent<SpriteRenderer>():null;
        Vector3 wrist=arm!=null?VisibleBounds(arm).center:hand.transform.parent!=null?hand.transform.parent.position:bounds.center-Vector3.right;
        axis=bounds.center-wrist;axis=axis.sqrMagnitude>.0001f?axis.normalized:Vector3.right;
        var sprite=hand.sprite;var points=silhouettes[(sprite.texture,sprite.rect)];
        if(points.Length==0)return bounds.center;
        Vector3 World(Vector2 pixel)
        {
            Vector2 p=(pixel-sprite.pivot)/sprite.pixelsPerUnit;
            if(hand.flipX)p.x=-p.x;if(hand.flipY)p.y=-p.y;
            return hand.transform.TransformPoint(p);
        }
        float edge=float.NegativeInfinity;
        foreach(var pixel in points)edge=Mathf.Max(edge,Vector3.Dot(World(pixel),axis));
        var normal=new Vector3(-axis.y,axis.x,0);
        float band=Mathf.Max(hand.transform.TransformVector(Vector3.right/sprite.pixelsPerUnit).magnitude,
            hand.transform.TransformVector(Vector3.up/sprite.pixelsPerUnit).magnitude)*1.5f;
        float lateral=0;int count=0;
        foreach(var pixel in points)
        {
            var point=World(pixel);
            if(Vector3.Dot(point,axis)>=edge-band){lateral+=Vector3.Dot(point,normal);count++;}
        }
        Vector3 contact=axis*edge+normal*(lateral/Mathf.Max(1,count));contact.z=hand.transform.position.z;
        return contact;
    }
    SpriteRenderer punchFront, punchBack, punchTorso;
    // The animation generator uses this same front/rear-hand sequence.
    public bool TryPunchGeometry(int index, int stepIndex, out SpriteRenderer hand, out Bounds bounds)
    {
        hand = null; bounds = default;
        if (stage != 4 || !mainBoss || stepIndex < 0) return false;
        bool front = index < 0 ? stepIndex >= 2 : index == 3 ? (stepIndex == 5 || stepIndex % 2 == 0)
            : index == 1 ? stepIndex != 1 : stepIndex == 2 || stepIndex == 4;
        if (punchFront == null || punchBack == null)
            foreach (var renderer in GetComponentsInChildren<SpriteRenderer>(true))
            { if (renderer.name == "Hand_F") punchFront = renderer; else if (renderer.name == "Hand_B") punchBack = renderer; else if(renderer.name=="Body")punchTorso=renderer; }
        hand = front ? punchFront : punchBack;
        if (hand == null || hand.sprite == null) return false;
        bounds = VisibleBounds(hand);
        bounds.center = PunchContactPoint(hand,out _)+PunchOffset(index,stepIndex,hand);
        // A compact striking face around the visible knuckles, not the whole palm.
        bounds.size=bounds.size*.65f+new Vector3(.20f*Mathf.Abs(hand.transform.lossyScale.x),.20f*Mathf.Abs(hand.transform.lossyScale.y),0);
        return true;
    }
    public Vector3 PunchOffset(int index,int stepIndex,SpriteRenderer hand)
    {
        float scale=Mathf.Abs(motionAnimator.transform.lossyScale.x),facing=Mathf.Sign(motionAnimator.transform.TransformVector(Vector3.right).x);
        if(index==1 && stepIndex>=4)return new Vector3(.35f*facing,0,0)*scale;
        if(index==3 && (stepIndex==1||stepIndex==3))return Vector3.down*.14f*scale;
        return Vector3.zero;
    }
    public bool TryAttackBounds(BossAttackStepData step, out Bounds bounds)
    {
        if (TryPunchGeometry(skillIndex, StepIndex(step), out _, out bounds)) return true;
        if (step == null || step.damage <= 0 || weaponAnchor == null) return false;
        bool weaponContact = UsesWeaponContact(step);
        if (stage != 5 && !weaponContact) return false;
        var blade = weaponAnchor.GetComponent<SpriteRenderer>();
        if (blade == null || blade.sprite == null) return false;
        bounds = VisibleBounds(blade);
        bounds.Expand(new Vector3(.2f, .2f, 0));
        if (UsesExtendedThrust && (step.actionType == BossActionType.MeleeAttack || step.actionType == BossActionType.DashAttack))
            bounds.Encapsulate(BossWeaponThrustAttachment.Main3Skill2LeadingTip(blade));
        if(stage==4 && !mainBoss && skillIndex==0 && StepIndex(step)==0)bounds.Expand(bounds.size*.30f);
        if (stage == 1 && !mainBoss && Resolve(step, 0, out _) == Kind.Horizontal)
            bounds.center += Vector3.right * .2f * (enemy != null ? enemy.FXDirection : Mathf.Sign(motionAnimator.transform.lossyScale.x));
        return true;
    }
    bool UsesWeaponContact(BossAttackStepData step)
        => step != null && !(mainBoss && stage == 4)
            && (step.actionType == BossActionType.MeleeAttack || (mainBoss && step.actionType == BossActionType.Slam)
                || step.actionType == BossActionType.PersistentHitbox
                || (stage == 3 && step.actionType == BossActionType.DashAttack) || UsesMovingWeaponHitbox(step));
    public bool UsesMovingWeaponHitbox(BossAttackStepData step)
        => mainBoss && stage == 3 && skillIndex == 0 && step != null && step.actionType == BossActionType.PersistentHitbox;
    public void PlayStep(BossAttackStepData step, Vector3 center, float direction)
    {
        if (ClipOwnsAttack) return;
        if (step == null || step.damage <= 0) return;
        int pulse = pulses.TryGetValue(step, out int n) ? n : 0;
        pulses[step] = pulse + 1;
        if(Application.isPlaying && mainBoss && stage == 1 && skillIndex < 0 && Ordinal(step,pulse) < 2 && motionAnimator != null)
        {
            foreach(var info in motionAnimator.GetCurrentAnimatorClipInfo(0))
                if(info.weight > .5f && MainBoss1AttackSlash.Applies(this,info.clip)) return;
        }
        if (stage == 1 && !mainBoss && skillIndex == 1 && Ordinal(step, pulse) == 1) return;
        if(Application.isPlaying && mainBoss && stage==1 && skillIndex==0 && Ordinal(step,pulse)==2 && motionAnimator!=null)
            foreach(var info in motionAnimator.GetCurrentAnimatorClipInfo(0))
                if(info.weight>.5f && MainBoss1Skill1Slash.Applies(this,info.clip))return;
        Kind kind = Resolve(step, pulse, out float angle);
        Vector2 extra = Vector2.zero;
        if (overrides != null)
            foreach (var rule in overrides)
                if (rule.skillIndex == skillIndex && rule.stepIndex == StepIndex(step) && rule.pulse == pulse)
                { kind = rule.kind; angle = rule.angle; extra = rule.offset; break; }
        if (kind == Kind.None || kind == Kind.Down && UsesHeavyWeapon()) return;
        // MainBoss3's sustained rotation is rendered once from its motion, not per damage tick.
        if (BossMotionFXSettings.Applies(this) && stage == 3 && step.actionType == BossActionType.PersistentHitbox) return;
        if (BossMotionFXSettings.Applies(this) && stage == 3 && step.actionType == BossActionType.DashAttack) return;
        if(!(stage==3 && !mainBoss && step.actionType==BossActionType.Slam) && (kind==Kind.Spin || kind==Kind.Horizontal || kind==Kind.Down || kind==Kind.Up) && motionAnimator!=null)
        {
            var trail=motionAnimator.GetComponent<BossWeaponSlashTrail>();
            var info=motionAnimator.GetCurrentAnimatorClipInfo(0);
            if(trail!=null && info.Length>0 && trail.CoversImpact(info[0].clip,motionAnimator.GetCurrentAnimatorStateInfo(0).normalizedTime*info[0].clip.length))return;
        }
        // 이기어검은 몸 앞에 고정하지 않고 실제 떠 있는 검 위치를 사용한다.
        if (stage == 5 && skillIndex == 0 && weaponAnchor != null)
        { var sr = weaponAnchor.GetComponent<SpriteRenderer>(); center = sr != null ? sr.bounds.center : weaponAnchor.position; }
        var effect = kind == Kind.Up ? upward : kind == Kind.Thrust ? horizontal :
            kind == Kind.Spin || kind == Kind.Horizontal ? spin : kind == Kind.Punch || kind == Kind.Uppercut ? punch : attack;
        bool mainOneOriginal = MainBoss1SlashComparison.UseOriginal(this);
        if (mainOneOriginal) effect = MainBoss1SlashComparison.Settings.SelectEffect(kind, effect);
        bool motionMatched = BossMotionFXSettings.Applies(this);
        if (motionMatched && BossMotionFXSettings.Settings != null)
            effect = BossMotionFXSettings.Settings.Effect(kind, effect);
        if (TryWeaponImpact(step, out var weaponPoint))
            center = weaponPoint - new Vector3(effect.offset.x * direction, effect.offset.y, 0);
        if (kind == Kind.Uppercut) angle = 65;
        bool fromFist = TryPunchGeometry(skillIndex, StepIndex(step), out var fist, out var fistBounds);
        if (fromFist) center = fistBounds.center - new Vector3((effect.offset.x + extra.x) * direction, effect.offset.y + extra.y, 0);
        Bounds weaponBounds = default;
        bool fromWeapon = UsesWeaponContact(step) && TryAttackBounds(step, out weaponBounds);
        if (fromWeapon) center = weaponBounds.center - new Vector3((effect.offset.x + extra.x) * direction, effect.offset.y + extra.y, 0);
        // The dash slash follows the blade visually without changing the dash hitbox.
        bool originalDash = (mainOneOriginal || motionMatched && stage != 2 && stage != 4) && step.actionType == BossActionType.DashAttack && weaponAnchor != null;
        if (originalDash)
        {
            var blade = weaponAnchor.GetComponent<SpriteRenderer>();
            if (blade != null && blade.sprite != null)
                center = VisibleBounds(blade).center - new Vector3((effect.offset.x + extra.x) * direction, effect.offset.y + extra.y, 0);
        }
        if(mainBoss && stage==2)center.y+=.15f;
        bool heavyHorizontal = !fromWeapon && UsesHeavyWeapon() && kind == Kind.Horizontal;
        if (heavyHorizontal) center.y += HeavyHorizontalHeight;
        var instance = Play(effect, center + new Vector3(extra.x * direction, extra.y, 0), direction, false, 1.5f);
        if (instance != null)
        {
            if (heavyHorizontal) instance.transform.localScale *= Mathf.Max(.01f, midBoss1HorizontalScale);
            float worldAngle = angle * direction;
            if (kind == Kind.Thrust && ((stage == 5 && skillIndex == 0) || fromWeapon) && weaponAnchor != null)
            {
                Vector3 blade = weaponAnchor.TransformVector(Vector3.up);
                if (fromWeapon) blade = weaponBounds.center - weaponAnchor.position;
                worldAngle = Mathf.Atan2(blade.y, blade.x) * Mathf.Rad2Deg - (direction < 0 ? 180f : 0f);
            }
            if (fromWeapon) instance.FollowAnchor(weaponAnchor, weaponBounds.center + (mainBoss && stage==2 ? Vector3.up*.15f : Vector3.zero));
            if (originalDash) instance.FollowAnchor(weaponAnchor, center + new Vector3((effect.offset.x + extra.x) * direction, effect.offset.y + extra.y, 0));
            if (fromFist)
            {
                var arm = fist.transform.parent.GetComponent<SpriteRenderer>();
                Vector3 axis = fistBounds.center - (arm != null ? VisibleBounds(arm).center : fist.transform.parent.position);
                if (axis.sqrMagnitude > .0001f) worldAngle = Mathf.Atan2(axis.y, axis.x) * Mathf.Rad2Deg - (direction < 0 ? 180f : 0f);
            }
            instance.transform.rotation = Quaternion.Euler(0, 0, worldAngle);
            if(fromFist){
                var shift=PunchOffset(skillIndex,StepIndex(step),fist);
                if(skillIndex==1 && StepIndex(step)==2 && punchTorso!=null){
                    var torso=VisibleBounds(punchTorso);float facing=Mathf.Sign(motionAnimator.transform.TransformVector(Vector3.right).x);
                    var target=torso.center+new Vector3(facing*(torso.extents.x+.25f*Mathf.Abs(motionAnimator.transform.lossyScale.x)),torso.size.y*.15f,0);
                    shift=target-PunchContactPoint(fist,out _);
                }
                instance.FistImpact(fist,shift,skillIndex<0?.02f:0,skillIndex==1 && StepIndex(step)==2,Main4AttackFXScale);
            }
            if(!fromFist && weaponAnchor!=null)FitWeaponEffect(instance.GetComponent<SpriteRenderer>(),weaponAnchor);
            if(!fromFist && kind==Kind.Thrust && weaponAnchor!=null)instance.FollowWeaponThrust(weaponAnchor,stage==4 && !mainBoss);
            if(!fromFist && weaponAnchor!=null && (kind==Kind.Down || kind==Kind.Up || kind==Kind.Horizontal || kind==Kind.Spin))
                instance.FollowWeaponSlash(weaponAnchor,kind==Kind.Horizontal ? BossSlashSweepVisual.Plane.Horizontal : kind==Kind.Spin ? BossSlashSweepVisual.Plane.Spin : kind==Kind.Up ? BossSlashSweepVisual.Plane.Up : BossSlashSweepVisual.Plane.Down);
            if(motionMatched && stage == 2 && step.actionType == BossActionType.DashAttack)
            {
                var sr = instance.GetComponent<SpriteRenderer>();
                float height = body != null ? body.bounds.size.y * .45f : 1f;
                instance.transform.localScale = Vector3.one * height / Mathf.Max(.01f, sr.sprite.bounds.size.y);
                instance.FollowAnchor(transform, center);
            }
            if(stage==3 && !mainBoss && step.actionType==BossActionType.Slam)
            {
                // Preserve the weapon-tip X and world-fixed impact, but keep every sheet frame above the floor.
                var collider=GetComponent<Collider2D>();
                float floor=collider!=null?collider.bounds.min.y:center.y;
                var controller=GetComponent<MidBossController>();
                if(Application.isPlaying && controller!=null && collider!=null)
                {
                    var contact=Physics2D.Raycast(new Vector2(collider.bounds.center.x,collider.bounds.min.y+.25f),Vector2.down,.75f,controller.wallLayer);
                    if(contact.collider!=null)floor=contact.point.y;
                }
                instance.AlignBottomToGround(floor);
            }
        }
    }
    // Keep the authored sheet proportions and blend its size halfway toward the blade length.
    // Full-cell sizing avoids pumping as the animated silhouette changes.
    public static void FitWeaponEffect(SpriteRenderer effect,Transform weapon,float multiplier=1.1f)
    {
        var blade=weapon!=null?weapon.GetComponent<SpriteRenderer>():null;
        if(effect==null || effect.sprite==null || blade==null || blade.sprite==null)return;
        Vector3 size=blade.sprite.bounds.size;
        float length=Mathf.Max(weapon.TransformVector(Vector3.right*size.x).magnitude,weapon.TransformVector(Vector3.up*size.y).magnitude);
        float cell=Mathf.Max(effect.sprite.rect.width,effect.sprite.rect.height)/effect.sprite.pixelsPerUnit;
        float fitted=Mathf.Max(.01f,length*multiplier/Mathf.Max(.01f,cell));
        float authored=Mathf.Max(.01f,Mathf.Abs(effect.transform.localScale.x));
        effect.transform.localScale=Vector3.one*Mathf.Lerp(authored,fitted,.5f);
    }
    bool Grounded()
    {
        if (body == null || enemy == null) return false;
        Vector3 feet = Feet();
        return Physics2D.Raycast(feet + Vector3.up * .05f, Vector2.down, .15f, enemy.wallLayer).collider != null;
    }
    public void PlayReturnAttack(Vector3 position, float direction)
    {
        bool heavy = UsesHeavyWeapon();
        if (heavy) position.y += HeavyHorizontalHeight;
        var instance = Play(spin, position, direction, false, 1.5f);
        if (instance != null && weaponAnchor != null)
        {
            FitWeaponEffect(instance.GetComponent<SpriteRenderer>(), weaponAnchor);
            instance.FollowWeaponSlash(weaponAnchor,BossSlashSweepVisual.Plane.Horizontal);
        }
    }
    public void PlayShot(Vector3 position, float direction) { } // 생성물에는 추가 FX를 붙이지 않음
    public void PlayAttack(Vector3 position, float direction, bool ranged = false)
    {
        if(!ranged && UsesHeavyWeapon())return;
        var instance=Play(ranged ? shot : attack, position, direction, false, 1.5f);
        if(!ranged && instance!=null && weaponAnchor!=null) { FitWeaponEffect(instance.GetComponent<SpriteRenderer>(),weaponAnchor); instance.FollowWeaponSlash(weaponAnchor); }
    }
    public void PlayHit(Vector2 source) { Play(hit, Center(), source.x < transform.position.x ? -1 : 1); }
    public void PlayDeath() { Play(death, Center(), enemy != null ? enemy.FXDirection : 1); }
    public void PlayNotice(float direction) { if (noticed) return; noticed = true; Play(notice, Feet(), direction); }
#if UNITY_EDITOR
    public MobEffectInstance PreviewStep(BossSkillData skill, int index, BossAttackStepData step, int pulse, Vector3 center, float direction, float age, bool rear = false)
    {
        if (Application.isPlaying || age < 0) return null;
        var oldSkill = executing; int oldIndex = skillIndex;
        bool existed = pulses.TryGetValue(step, out int oldPulse);
        MobEffectInstance.LastPreviewSpawn = null;
        try
        {
            executing = skill; skillIndex = index; pulses[step] = pulse;
            PlayStep(step, center, direction);
            var result = MobEffectInstance.LastPreviewSpawn;
            if (result != null) result.PreviewSample(age);
            return result;
        }
        finally
        {
            executing = oldSkill; skillIndex = oldIndex;
            if (existed) pulses[step] = oldPulse; else pulses.Remove(step);
            MobEffectInstance.LastPreviewSpawn = null;
        }
    }
    public MobEffectInstance PreviewMovement(bool dashMotion, float direction, float age, bool rear = false)
    {
        if (Application.isPlaying || age < 0) return null;
        var effect = dashMotion ? dash : chase;
        var collider = GetComponent<Collider2D>();
        Vector3 origin = collider != null ? new Vector3(collider.bounds.center.x, collider.bounds.min.y, transform.position.z) : transform.position;
        origin = MovementContact(direction, rear) - new Vector3(effect.offset.x * direction, effect.offset.y, 0);
        var instance = Play(effect, origin, direction, true);
        if (instance != null)
        {
            instance.PreviewSample(age);
            AlignTrail(instance.GetComponent<SpriteRenderer>(), MovementContact(direction, rear), direction);
        }
        return instance;
    }
#endif
    MobEffectInstance Play(MobEffects.Effect effect, Vector3 position, float direction, bool loop = false, float speedMultiplier = 1f)
    {
        if (!isActiveAndEnabled || effect == null) return null;
        if (effect.sheet == null && (effect.frames == null || effect.frames.Length == 0)) return null;
        int layer = 0, order = 0, best = int.MinValue;
        foreach (var renderer in GetComponentsInChildren<SpriteRenderer>(true))
        {
            int value = SortingLayer.GetLayerValueFromID(renderer.sortingLayerID);
            if (value > best || (value == best && renderer.sortingOrder > order))
            { best = value; layer = renderer.sortingLayerID; order = renderer.sortingOrder; }
        }
        // Detached effects must also render above the outer sorting group.
        foreach (var group in GetComponentsInParent<SortingGroup>(true))
        {
            int value = SortingLayer.GetLayerValueFromID(group.sortingLayerID);
            if (value > best || (value == best && group.sortingOrder > order))
            { best = value; layer = group.sortingLayerID; order = group.sortingOrder; }
        }
        if (!string.IsNullOrEmpty(sortingLayerOverride)) layer = SortingLayer.NameToID(sortingLayerOverride);
        position += new Vector3(effect.offset.x * Mathf.Sign(direction), effect.offset.y, 0);
        var instance=MobEffectInstance.Spawn(effect, position, direction, pixelsPerUnit, layer,
            order + sortingOrderOffset, gameObject.scene, loop || ReferenceEquals(effect, chase), ReferenceEquals(effect, death) ? 1f : 1.5f, speedMultiplier);
        if(instance!=null && stage==2 && !mainBoss && weaponAnchor!=null)
            instance.FollowBehindWeapon(weaponAnchor.GetComponent<SpriteRenderer>());
        return instance;
    }
}
