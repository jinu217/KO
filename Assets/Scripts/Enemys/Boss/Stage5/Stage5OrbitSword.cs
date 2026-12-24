using UnityEngine;

[DefaultExecutionOrder(500), DisallowMultipleComponent]
public sealed class Stage5OrbitSword : MonoBehaviour
{
    [Header("Combat tuning")]
    [SerializeField, Min(0f)] private float firstAttackDelay = 1.7f;
    [SerializeField, Min(0f)] private float burstRecovery = 0.65f;

    [Min(.5f)] public float triggerDistance = 7.5f;
    [Min(.5f)] public float orbitRadius = 3.2f;
    [Min(0)] public float damage = 20.0f;
    // Assigned from the same native Sting sheet used by BossEffects.
    public MobEffects.Effect thrustEffect = new MobEffects.Effect();
    MobEffectInstance thrustVisual;
    SpriteRenderer thrustRenderer;
    float geometryScale = 1;
    [System.NonSerialized] public bool effectsEnabled = true;
    public bool EffectVisible => thrustRenderer != null && thrustRenderer.enabled;
    public int CurrentStrike { get; private set; } = -1;
    public bool Active { get; private set; }
    const float Pause = .30f, Reposition = .17f, Thrust = .13f, Hold = .24f, Return = .44f;
    const float Beat = Reposition + Thrust, EndStrikes = Pause + 4 * Beat;
    const float EndHold = EndStrikes + Hold, EndSequence = EndHold + Return;
    static readonly float[] Angles = { 0, 100, 210, 300 };
    Stage5_MainBoss owner;
    Transform target, blade;
    SpriteRenderer art;
    Animator animator;
    Stage5BossAnimationRelay relay;
    bool launchInFront;
    Vector3 localPosition, launch, aim;
    Quaternion localRotation;
    bool posed, hit, entryCaptured;
    Vector3 entryCenter;
    Quaternion entryRotation;
    float attackStart = -100, nextAttack, baseAngle, frozenAngle;
    int lastStrike = -1;
    Bounds previous;
    BossAttackStepData strike;

    public void Begin(Stage5_MainBoss boss, Transform player)
    {
        Cancel(); owner = boss; target = player;
        var fx = GetComponent<BossEffects>();
        if (fx != null) thrustEffect = fx.horizontal;
        geometryScale = 1;
        blade = fx != null ? fx.weaponAnchor : null;
        art = blade != null ? blade.GetComponent<SpriteRenderer>() : null;
        animator = fx != null ? fx.motionAnimator : null;
        relay = animator != null ? animator.GetComponent<Stage5BossAnimationRelay>() : null;
        Active = art != null && animator != null;
        nextAttack = firstAttackDelay; attackStart = -100; lastStrike = -1; hit = false; entryCaptured = false;
        strike = new BossAttackStepData { actionType = BossActionType.MeleeAttack, damage = damage, attackCount = 1, hitboxSize = Vector2.one };
    }
    public void Cancel()
    {
        if (posed && blade != null) { blade.localPosition = localPosition; blade.localRotation = localRotation; }
        if (relay != null) relay.SetOrbitBladeDepth(null);
        ClearEffect();
        CurrentStrike = -1;
        Active = posed = entryCaptured = false;
#if UNITY_EDITOR
        previewTime = -1;
#endif
    }
    void OnDisable() { Cancel(); }
    Vector2 Axis(int index)
    {
        float angle = (baseAngle + Angles[index]) * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    }
    Vector3 StartPoint(int index) => aim - (Vector3)Axis(index) * (3f * geometryScale);
    Vector3 EndPoint(int index) => aim + (Vector3)Axis(index) * (.65f * geometryScale);

    void LateUpdate()
    {
        if (!Active) return;
        if (owner == null || owner.IsDead || target == null) { Cancel(); return; }
        var clips = animator.GetCurrentAnimatorClipInfo(0);
        if (clips.Length == 0 || !clips[0].clip.name.StartsWith("MainBoss5_skill1")) { Cancel(); return; }
        float t = animator.GetCurrentAnimatorStateInfo(0).normalizedTime * clips[0].clip.length;
        SamplePose(t,true);
    }
#if UNITY_EDITOR
    float previewTime=-1;
    // Manual gallery capture uses the same orbit/attack pose evaluator as gameplay.
    // No AI or damage is evaluated in edit mode.
    public void SamplePreview(Animator motion,Transform weapon,Transform player,float time, MobEffects.Effect effect = null, float scale = 1, bool allowAttacks = true)
    {
        if(Application.isPlaying)return;
        if(previewTime<0 || time<previewTime){entryCaptured=false;nextAttack=firstAttackDelay;attackStart=-100;lastStrike=-1;}
        geometryScale=Mathf.Max(.01f,scale); if(effect!=null)thrustEffect=effect;
        if(!allowAttacks){nextAttack=float.PositiveInfinity;attackStart=-100;}
        previewTime=time;animator=motion;blade=weapon;target=player;art=weapon.GetComponent<SpriteRenderer>();
        relay=motion.GetComponent<Stage5BossAnimationRelay>();SamplePose(time,false);
    }
#endif
    void SamplePose(float t,bool applyDamage)
    {
        localPosition = blade.localPosition; localRotation = blade.localRotation; posed = true;
        CurrentStrike=-1;
        if (t < .75f || t >= 7.5f) { ShowEffect(-1,0); if (relay != null) relay.SetOrbitBladeDepth(null); return; }
        Vector3 authored = art.bounds.center;
        Quaternion authoredRotation = blade.rotation;
        // Take over before the authored flying-sword attack starts at frame 12.
        // Blend from one captured release pose, not the moving original attack poses.
        if (!entryCaptured)
        {
            entryCenter = transform.InverseTransformPoint(authored);
            entryRotation = authoredRotation;
            entryCaptured = true;
        }
        float orbitAngle = (t - 1) * 1.7f;
        // Upper half of the ellipse passes behind the body, lower half in front.
        // The boundary lies at its left/right extremes, outside the torso silhouette.
        bool inFront = Mathf.Sin(orbitAngle) < 0;
        Vector3 orbit = transform.position + new Vector3(Mathf.Cos(orbitAngle) * orbitRadius,
            .5f + Mathf.Sin(orbitAngle) * 1.1f + Mathf.Sin(t * 4) * .18f, 0) * geometryScale;
        // A full turn during each floating cycle, with a quiet interval between turns.
        float spin = 360 * Mathf.SmoothStep(0, 1, Mathf.Clamp01((Mathf.Repeat(t - 1, 2.8f) - .65f) / .8f));
        float floatingAngle = Mathf.Atan2(.65f, -Mathf.Sin(orbitAngle)) * Mathf.Rad2Deg + spin;
        Vector3 point = orbit;
        float desiredAngle = floatingAngle;
        int damagingStrike = -1; float thrustProgress = 0;
        // Finish all four strokes, hold and return before the authored hand catch begins.
        if (t <= 7 - EndSequence && t >= nextAttack && Vector2.Distance(target.position, transform.position) <= triggerDistance * geometryScale)
        {
            attackStart = t; launch = orbit; frozenAngle = floatingAngle;
            launchInFront = inFront;
            var col = target.GetComponent<Collider2D>(); aim = col != null ? col.bounds.center : target.position;
            Vector2 direction = aim - launch;
            baseAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            nextAttack = t + EndSequence + burstRecovery; lastStrike = -1;
        }
        float age = t - attackStart;
        if (age >= 0 && age < EndSequence)
        {
            inFront = age < Pause ? launchInFront : age < EndHold + Return * .8f || inFront;
            if (age < Pause) { point = launch; desiredAngle = frozenAngle; }
            else if (age < EndStrikes)
            {
                int index = Mathf.Clamp(Mathf.FloorToInt((age - Pause) / Beat), 0, 3);
                float phase = age - Pause - index * Beat;
                desiredAngle = baseAngle + Angles[index];
                if (phase < Reposition)
                {
                    float u = Mathf.SmoothStep(0, 1, phase / Reposition);
                    point = Vector3.Lerp(index == 0 ? launch : EndPoint(index - 1), StartPoint(index), u);
                    desiredAngle = Mathf.LerpAngle(index == 0 ? frozenAngle : baseAngle + Angles[index - 1], desiredAngle, u);
                }
                else
                {
                    point = Vector3.Lerp(StartPoint(index), EndPoint(index), (phase - Reposition) / Thrust);
                    damagingStrike = index; thrustProgress = (phase - Reposition) / Thrust;
                }
            }
            else if (age < EndHold) { point = EndPoint(3); desiredAngle = baseAngle + Angles[3]; }
            else
            {
                float u = Mathf.SmoothStep(0, 1, (age - EndHold) / Return);
                point = Vector3.Lerp(EndPoint(3), orbit, u);
                desiredAngle = Mathf.LerpAngle(baseAngle + Angles[3], floatingAngle, u);
            }
        }
        float enter = Mathf.SmoothStep(0, 1, (t - .75f) / .65f);
        float leave = Mathf.SmoothStep(0, 1, (t - 7) / .5f);
        Vector2 currentAxis = blade.TransformVector(Vector3.up);
        float currentAngle = Mathf.Atan2(currentAxis.y, currentAxis.x) * Mathf.Rad2Deg;
        Quaternion orbitRotation = Quaternion.AngleAxis(Mathf.DeltaAngle(currentAngle, desiredAngle), Vector3.forward) * blade.rotation;
        blade.rotation = Quaternion.Slerp(Quaternion.Slerp(entryRotation, orbitRotation, enter), authoredRotation, leave);
        Vector3 center = Vector3.Lerp(Vector3.Lerp(transform.TransformPoint(entryCenter), point, enter), authored, leave);
        blade.position += center - art.bounds.center;
        if (relay != null) relay.SetOrbitBladeDepth(t >= 7.35f ? (bool?)null : inFront, age >= Pause && age < EndHold);
        CurrentStrike=damagingStrike; ShowEffect(damagingStrike,thrustProgress);
        Bounds contact = BossEffects.VisibleBounds(art); contact.Expand(.12f);
        if (applyDamage && damagingStrike >= 0)
        {
            if (lastStrike != damagingStrike)
            {
                owner.GetComponent<BossAudio>()?.Play("Thrust");
                lastStrike = damagingStrike; hit = false;
                strike.stepName = "부유 이기어검 " + (damagingStrike + 1) + "번째 찌르기";
                // Start the sweep at this stroke's launch, never at the previous angle.
                previous = contact; previous.center += StartPoint(damagingStrike) - point;
            }
            if (!hit) hit = Stage5PatternMotion.SweepAttack(strike, owner, previous, contact, includeBody: false);
        }
        previous = contact;
    }
    void ShowEffect(int index, float progress)
    {
        if(index < 0 || !effectsEnabled) { if(thrustRenderer!=null)thrustRenderer.enabled=false; return; }
        if(thrustVisual==null)
        {
            if(thrustEffect==null || thrustEffect.sheet==null && (thrustEffect.frames==null || thrustEffect.frames.Length==0))return;
            thrustVisual=MobEffectInstance.Spawn(thrustEffect,blade.position,1,64,art.sortingLayerID,art.sortingOrder-1,gameObject.scene);
            if(thrustVisual==null)return;
            thrustVisual.name="Orbit Sword Sting";
            thrustRenderer=thrustVisual.GetComponent<SpriteRenderer>();
        }
        int count=thrustEffect.frames!=null && thrustEffect.frames.Length>0 ? thrustEffect.frames.Length : thrustEffect.columns;
        // Use the intact native Sting core (cells 2..5), excluding detached opening/end specks.
        // Four discrete pixel cells fit the actual 0.10-second thrust; no recovery tail.
        int first=Mathf.Min(2,count-1),last=Mathf.Min(5,count-1);
        thrustVisual.SetManualFrame(Mathf.Min(last,first+Mathf.FloorToInt(Mathf.Clamp01(progress)*(last-first+1))));
        BossWeaponThrustAttachment.Apply(thrustRenderer,art,asting:true);
    }
    void ClearEffect()
    {
        if(thrustVisual!=null)
        {
            if(Application.isPlaying)Destroy(thrustVisual.gameObject);
            else DestroyImmediate(thrustVisual.gameObject);
        }
        thrustVisual=null;thrustRenderer=null;
    }

}
