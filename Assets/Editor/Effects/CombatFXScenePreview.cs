#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// This window supplies clip time and spawn conditions. Runtime components create the visuals.
[InitializeOnLoad]
static class CombatFXScenePreview
{
    const BindingFlags Methods = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static Component movement;
    static PlayerCombatEffects player;
    static MobEffectInstance transient;
    static readonly List<MobEffectInstance> attacks = new List<MobEffectInstance>();
    static Animator owner;
    static AnimationClip activeClip;
    static GameObject pose;
    static string message;
    static double nextUpdate;
    static float previousTime, loopTime;
    static CombatFXScenePreview()
    {
        EditorApplication.update += Update;
        AssemblyReloadEvents.beforeAssemblyReload += Clear;
        EditorApplication.playModeStateChanged += _ => Clear();
        Selection.selectionChanged += Clear;
        EditorApplication.quitting += Clear;
        SceneView.duringSceneGui += DrawStatus;
        EditorApplication.delayCall += RemoveOldPreviews;
    }
    static void RemoveOldPreviews()
    {
        if (Application.isPlaying) return;
        foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
            if (go != null && go.name == "Combat FX Scene Preview" && go.scene.IsValid() && !EditorUtility.IsPersistent(go))
                UnityEngine.Object.DestroyImmediate(go);
    }
    public static bool ExternalClockActive { get; set; }
    static bool galleryClipOwnsAttack;
    static MidBossController galleryTemplate;
    static void Update()
    {
        if(ExternalClockActive)return;
        if (EditorApplication.isPlayingOrWillChangePlaymode || !AnimationMode.InAnimationMode()) { Clear(); return; }
        if (EditorApplication.timeSinceStartup < nextUpdate) return;
        nextUpdate = EditorApplication.timeSinceStartup + 1.0 / 60;
        var window = Resources.FindObjectsOfTypeAll<AnimationWindow>().FirstOrDefault(w => w.animationClip != null);
        var selected = Selection.activeGameObject;
        var animator = selected != null ? selected.GetComponentInParent<Animator>() ?? selected.GetComponentInChildren<Animator>(true) : null;
        if (window == null || animator == null) { Clear(); return; }
        if (owner != animator || activeClip != window.animationClip)
        {
            Clear(); owner = animator; activeClip = window.animationClip;
            player = animator.GetComponentInParent<PlayerCombatEffects>();
            movement = animator.GetComponentsInParent<Component>(true).FirstOrDefault(c => c != null &&
                c.GetType().FullName == "PlayerMovementEffects" && c.GetType().Assembly == typeof(PlayerController).Assembly);
        }
        DestroyTransient();
        string name = activeClip.name.ToLowerInvariant();
        float time = window.time;
        if (window.playing && time < previousTime - 0.05f) loopTime += activeClip.length;
        if (!window.playing) loopTime = 0;
        previousTime = time;
        float movementTime = time + loopTime;
        var controller = animator.GetComponentInParent<PlayerController>();
        float direction = controller != null ? -Mathf.Sign(controller.transform.localScale.x) : Mathf.Sign(animator.transform.lossyScale.x);
        if (direction == 0) direction = 1;
        message = null;
        try
        {
            var boss = RuntimeFXPreviewSource.Boss(animator);
            if (boss != null)
            {
                bool run = name.Contains("run") || (name.Contains("walk") && !(boss.stage == 1 && !boss.mainBoss));
                bool dash = name.Contains("dash") && !name.Contains("prepare") && !name.Contains("end");
                if (run || dash)
                {
                    transient = boss.PreviewMovement(dash, direction, (run ? movementTime : time) - (run ? boss.chaseStartDelay : 0));
                    message = "인게임 이동 FX · 접지/이동 중 조건 · 현재 씬 위치 기준";
                }
                else PreviewBossAttacks(boss, name, time, direction);
                SceneView.RepaintAll(); return;
            }
            if (movement != null && (name.Contains("run") || name.Contains("walk") || name.Contains("dash") || name == "jump"))
            {
                if (player != null) player.PreviewAttack(WeaponType.Sword, Vector2.zero, 1, -1);
                string kind = name.Contains("dash") ? "dash" : name == "jump" ? "jump" : "run";
                var data = new SerializedObject(movement);
                var anchor = data.FindProperty("groundAnchor").objectReferenceValue as Transform;
                if (anchor == null && controller != null) anchor = controller.groundCheck;
                float delay = kind == "run" ? data.FindProperty("walkStartDelay").floatValue + data.FindProperty("additionalWalkStartDelay").floatValue : 0;
                Vector3 origin = anchor != null ? SamplePosition(anchor, kind == "run" ? time : 0) : Feet(animator.transform);
                movement.GetType().GetMethod("PreviewMovement").Invoke(movement, new object[] { kind, origin, direction, (kind == "run" ? movementTime : time) - delay });
                message = "인게임 이동 FX · 접지/이동 중 조건 · 실제 생성 위치와 프레임 사용";
            }
            else if (player != null && controller != null && name.Contains("attack"))
            {
                ClearMovement();
                var weapon = PlayerController.WeaponForAttackClip(activeClip.name, controller.currentWeapon);
                var events = AnimationUtility.GetAnimationEvents(activeClip).Where(e => e.functionName == "Attack" && e.time <= time).ToArray();
                player.PreviewAttack(weapon, Vector2.zero, direction, -1);
                if (events.Length == 0)
                    message = AnimationUtility.GetAnimationEvents(activeClip).Any(e => e.functionName == "Attack") ? "Attack 이벤트 대기" : "이 클립에는 Attack 이벤트가 없어 인게임 공격 FX가 발생하지 않습니다.";
                else
                {
                    float onset = events.Last().time;
                    float offset;
                    var savedWeapon = controller.currentWeapon;
                    try
                    {
                        controller.currentWeapon = weapon;
                        offset = (float)typeof(PlayerController).GetMethod("GetWeaponOffset", Methods).Invoke(controller, null);
                    }
                    finally { controller.currentWeapon = savedWeapon; }
                    Vector3 origin = SamplePosition(controller.transform, onset) + Vector3.right * direction * offset;
                    float? weaponHeight = weapon == WeaponType.Dagger && player.DaggerEffectAnchor != null
                        ? (float?)SamplePosition(player.DaggerEffectAnchor, onset).y : null;
                    player.PreviewAttack(weapon, origin, direction, time - onset, weaponHeight);
                    message = "인게임 공격 FX · 무기: " + weapon + " · 이벤트 " + onset.ToString("0.###") + "초";
                }
            }
            else
            {
                ClearMovement();
                if (player != null) player.PreviewAttack(WeaponType.Sword, Vector2.zero, 1, -1);
                PreviewMob(animator, name, time, direction);
            }
        }
        catch (Exception ex) { Clear(); Debug.LogException(ex); }
        SceneView.RepaintAll();
    }
    public static bool IsMovementClip(BossEffects boss, string name, out bool dash)
    {
        name=name.ToLowerInvariant();
        dash=name.Contains("dash") && !name.Contains("prepare") && !name.Contains("end");
        return dash || name.Contains("run") || name.Contains("chase")
            || name.Contains("walk") && !(boss.stage==1 && !boss.mainBoss);
    }
    public static void SampleForReview(Animator animator,AnimationClip clip,float time)
    {
        Clear();owner=animator;activeClip=clip;
        var boss=RuntimeFXPreviewSource.Boss(animator);if(boss==null)return;
        string name=clip.name.ToLowerInvariant();float direction=Mathf.Sign(animator.transform.lossyScale.x);
        if(IsMovementClip(boss,name,out bool dash))
            transient=boss.PreviewMovement(dash,direction,time-(dash?0:boss.chaseStartDelay));
        else PreviewBossAttacks(boss,name,time,direction);
    }
    // A gallery entry owns its generated objects, independent of the selected
    // Animation window and of the other nine actors' preview frames.
    public sealed class GalleryFrame : IDisposable
    {
        internal MobEffectInstance transient;internal MobEffectInstance[] attacks;internal GameObject pose;
        public void Dispose()
        {
            if(transient!=null)UnityEngine.Object.DestroyImmediate(transient.gameObject);
            if(attacks!=null)foreach(var fx in attacks)if(fx!=null)UnityEngine.Object.DestroyImmediate(fx.gameObject);
            if(pose!=null)UnityEngine.Object.DestroyImmediate(pose);
            transient=null;attacks=null;pose=null;
        }
    }
    public static GalleryFrame SampleForGallery(Animator animator,AnimationClip clip,float time,bool clipOwnsAttack=false,MidBossController template=null)
    {
        galleryClipOwnsAttack=clipOwnsAttack;galleryTemplate=template;
        try
        {
            SampleForReview(animator,clip,time);
            var frame=new GalleryFrame{transient=transient,attacks=attacks.ToArray(),pose=pose};
            transient=null;attacks.Clear();pose=null;Clear();return frame;
        }
        catch {Clear();throw;}
        finally{galleryClipOwnsAttack=false;galleryTemplate=null;}
    }
    public static void EndReview(){Clear();}
    static void PreviewBossAttacks(BossEffects boss, string name, float time, float direction)
    {
        if(MainBoss1AttackSlash.Applies(boss,activeClip))
        {
            MainBoss1AttackSlash slash = null;
            var instance = MainBoss1AttackSlash.Sample(boss,activeClip,time,direction,ref slash);
            if(instance != null) attacks.Add(instance);
            return;
        }
        bool skill1Finisher=MainBoss1Skill1Slash.Applies(boss,activeClip);
        if(skill1Finisher)
        {
            MainBoss1Skill1Slash slash=null;
            var instance=MainBoss1Skill1Slash.Sample(boss,activeClip,time,ref slash);
            if(instance!=null)attacks.Add(instance);
        }
        if(galleryClipOwnsAttack)return;
        var driver = owner.GetComponentInChildren<BossClipEffects>(true);
        if (boss.mainBoss && boss.stage == 5 && driver != null && driver.runtimeEnabled && driver.Find(activeClip)?.runtime == true) return;
        if (!name.Contains("attack") && !name.Contains("combo") && !name.Contains("skill")) return;
        var controller = galleryTemplate ?? RuntimeFXPreviewSource.BossTemplate ?? boss.GetComponent<MidBossController>();
        if (controller == null || controller.data == null) return;
        int index = -1;
        var match = System.Text.RegularExpressions.Regex.Match(name, @"skill([1-9])");
        if (name.Contains("dskill")) { message = "욕망 스킬은 전용 실행 상태가 필요합니다."; return; }
        if (match.Success) index = int.Parse(match.Groups[1].Value) - 1;
        else if (name.Contains("combo3")) index = 1;
        index = BossEffects.ClipSkillIndex(boss.stage, boss.mainBoss, activeClip.name, index);
        BossSkillData skill = index < 0 ? controller.data.basicAttack : index < controller.data.skills.Count ? controller.data.skills[index] : null;
        if (skill?.active?.attackSteps == null) return;
        bool main4 = boss.stage == 4 && boss.mainBoss;
        if(main4 && name.Contains("desire"))
        {
            // The enhanced clips include extra punches that are absent from base data.
            skill=JsonUtility.FromJson<BossSkillData>(JsonUtility.ToJson(skill));
            if(index<0)skill.active.attackSteps.Add(Stage4BossPatterns.Punch("4th straight",20,.16f,true));
            else if(index==1)
            {
                skill.active.attackSteps.Add(new BossAttackStepData{actionType=BossActionType.Jump,duration=.18f});
                var air=Stage4BossPatterns.Punch("Air straight",22,.18f);air.postDelay=.50f;
                skill.active.attackSteps.Add(air);
            }
            else if(index==3)
            {
                skill.active.attackSteps[4].postDelay=.10f;
                var finish=Stage4BossPatterns.Punch("Final straight",25,.08f,true);finish.postDelay=.28f;
                skill.active.attackSteps.Add(finish);
            }
        }
        bool uppercut = main4 && name.Contains("uppercut");
        float onset = uppercut ? 0 : skill.preDelay; int ordinal = 0;
        foreach (var step in skill.active.attackSteps)
        {
            if (step == null) continue;
            int stepIndex = skill.active.attackSteps.IndexOf(step);
            if (uppercut && stepIndex < 2) continue;
            if (main4 && index == 1 && !uppercut && stepIndex >= 2) continue;
            onset += step.preDelay;
            bool motionWindow = BossEffects.TryMovementWindow(activeClip, step.actionType, out float windowStart, out float windowEnd);
            if (motionWindow) onset = windowStart;
            bool retreat = BossEffects.IsRetreatStep(step);
            bool movementTrail = step.actionType == BossActionType.DashAttack || retreat
                || (main4 && index == 3 && step.actionType == BossActionType.MoveForward);
            if (movementTrail && time >= onset && time < (motionWindow ? windowEnd : onset + step.duration))
            {
                var trail = boss.PreviewMovement(true, direction * (retreat ? -1 : 1), time - onset, retreat);
                if (trail != null){if(main4&&index==3){trail.transform.localScale*=2.5f/3.5f;BossEffects.AlignTrail(trail.GetComponent<SpriteRenderer>(),boss.MovementContact(direction,false),direction);}attacks.Add(trail);}
            }
            int count = step.damage > 0 && step.actionType != BossActionType.SpawnPrefab ? step.attackCount : 0;
            if(main4 && (step.actionType==BossActionType.MeleeAttack || step.actionType==BossActionType.DashAttack))count=Mathf.Min(1,count);
            for (int pulse = 0; pulse < count; pulse++)
            {
                int hitOrdinal = ordinal + pulse;
                if(skill1Finisher && hitOrdinal==2)continue;
                float impact = onset + pulse * step.interval;
                if ((step.actionType == BossActionType.MeleeAttack || step.actionType == BossActionType.Slam)
                    && boss.TryMotionImpact(activeClip, hitOrdinal, out float authoredImpact)) impact = authoredImpact;
                if (main4 && step.damage > 0 && (step.actionType == BossActionType.MeleeAttack || step.actionType == BossActionType.DashAttack))
                    impact += Mathf.Max(.04f, step.preDelay) - step.preDelay;
                if (time < impact) continue;
                float reach = controller is Stage1_MidBoss mid && (step.actionType == BossActionType.MeleeAttack || step.actionType == BossActionType.Slam) ? mid.MeleeReachBonus : 0;
                Vector3 center = SamplePosition(owner.transform, impact) + new Vector3(direction * (step.hitboxOffset.x + reach), step.hitboxOffset.y, 0);
                if (step.hitboxSize.x <= 0 || step.hitboxSize.y <= 0) continue;
                var arc=owner.GetComponent<BossWeaponSlashTrail>();
                var kind=boss.ResolveForPreview(skill,index,step,pulse,out _);
                if(!(boss.stage==3 && !boss.mainBoss && step.actionType==BossActionType.Slam) && arc!=null && arc.CoversImpact(activeClip,impact) && (kind==BossEffects.Kind.Spin || kind==BossEffects.Kind.Horizontal || kind==BossEffects.Kind.Down || kind==BossEffects.Kind.Up))continue;
                var instance = boss.PreviewStep(skill, index, step, pulse, center, direction, time - impact);
                if (instance != null)
                {
                    if(main4 && boss.TryPunchGeometry(index,stepIndex,out var fist,out _))
                    {
                        var sampled=SampleTransform(fist.transform,impact).GetComponent<SpriteRenderer>();
                        if(sampled!=null)instance.CaptureFistImpact(sampled);
                    }
                    var slash=instance.GetComponent<BossWeaponSlashAttachment>();
                    if(slash!=null && boss.weaponAnchor!=null)slash.CaptureFrom(SampleTransform(boss.weaponAnchor,impact));
                    attacks.Add(instance);
                }
            }
            if (step.actionType == BossActionType.MeleeAttack || step.actionType == BossActionType.Slam
                || (boss.stage == 4 && boss.mainBoss && step.actionType == BossActionType.DashAttack)) ordinal += Mathf.Max(1, step.attackCount);
            if (motionWindow) { onset = windowEnd + step.postDelay; continue; }
            onset += (step.actionType == BossActionType.MeleeAttack ? Mathf.Max(0, step.attackCount - 1) * step.interval :
                step.actionType == BossActionType.SpawnPrefab ? Mathf.Max(0, step.spawnCount - 1) * step.spawnInterval : step.duration) + step.postDelay;
        }
        message = "인게임 공격 생성 코드 · 등록된 모션 시각 우선 / 현재 씬 배치 (추적·충돌 조건 제외)";
    }
    static void PreviewMob(Animator animator, string name, float time, float direction)
    {
        var mob = RuntimeFXPreviewSource.Mob(animator);
        if (mob == null) { message = RuntimeFXPreviewSource.Error; return; }
        MobEffects.Effect effect; Vector3 position; float start = 0, speed = 1;
        if (name.Contains("run") || name.Contains("walk")) { effect = mob.chase; position = Feet(mob.transform); }
        else if (name.Contains("death")) { effect = mob.death; position = Center(mob.transform); }
        else if (name.Contains("hit")) { effect = mob.hit; position = Center(mob.transform); }
        else if (name.Contains("attack"))
        {
            var events = AnimationUtility.GetAnimationEvents(activeClip).Where(e => e.functionName == "CheckHit" && e.time <= time).ToArray();
            if (events.Length == 0) { message = "공격 이벤트 대기 / AI·코루틴 타이밍은 게임 상태가 필요합니다."; return; }
            start = events.Last().time; effect = mob.attack; speed = 1.5f;
            var enemy = RuntimeFXPreviewSource.MobTemplate ?? mob.GetComponent<EnemyController>();
            var data = enemy != null ? new SerializedObject(enemy).FindProperty("data") : null;
            if (data == null || data.objectReferenceValue == null) { message = "적 공격 데이터가 없습니다."; return; }
            var config = new SerializedObject(data.objectReferenceValue);
            position = SamplePosition(owner.transform, start) + new Vector3(config.FindProperty("attackOffset").floatValue * direction, config.FindProperty("attackHeightOffset").floatValue, 0);
        }
        else return;
        // Invoke the runtime factory, including its sorting, offset and scale rules.
        transient = (MobEffectInstance)typeof(MobEffects).GetMethod("Play", Methods).Invoke(mob, new object[] { effect, position, direction, speed });
        if (transient != null) transient.PreviewSample(time - start);
    }
    static Vector3 Center(Transform root) { var c = root.GetComponent<Collider2D>(); return c != null ? c.bounds.center : root.position; }
    static Vector3 Feet(Transform root) { var c = root.GetComponent<Collider2D>(); return c != null ? new Vector3(c.bounds.center.x, c.bounds.min.y, root.position.z) : root.position; }
    static Vector3 SamplePosition(Transform target,float time) => SampleTransform(target,time).position;
    static Transform SampleTransform(Transform target, float time)
    {
        if (target != owner.transform && !target.IsChildOf(owner.transform)) return target;
        if (pose == null) pose = CopyTransforms(owner.transform, null).gameObject;
        pose.transform.position = owner.transform.position;
        pose.transform.rotation = owner.transform.rotation;
        pose.transform.localScale = owner.transform.lossyScale;
        activeClip.SampleAnimation(pose, time);
        string path = AnimationUtility.CalculateTransformPath(target, owner.transform);
        var sampled = string.IsNullOrEmpty(path) ? pose.transform : pose.transform.Find(path);
        return sampled != null ? sampled : target;
    }
    static Transform CopyTransforms(Transform source, Transform parent)
    {
        var go = new GameObject(source.name) { hideFlags = HideFlags.HideAndDontSave };
        go.SetActive(false);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = source.localPosition;
        go.transform.localRotation = source.localRotation;
        go.transform.localScale = source.localScale;
        var sprite=source.GetComponent<SpriteRenderer>();
        if(sprite!=null)
        {
            var copy=go.AddComponent<SpriteRenderer>();copy.sprite=sprite.sprite;
            copy.flipX=sprite.flipX;copy.flipY=sprite.flipY;copy.enabled=false;
            copy.sortingLayerID=sprite.sortingLayerID;copy.sortingOrder=sprite.sortingOrder;
        }
        foreach (Transform child in source) CopyTransforms(child, go.transform);
        return go.transform;
    }
    static void ClearMovement() { if (movement != null) movement.GetType().GetMethod("ClearPreview")?.Invoke(movement, null); }
    static void DestroyTransient()
    {
        if (transient != null) UnityEngine.Object.DestroyImmediate(transient.gameObject); transient = null;
        foreach (var instance in attacks) if (instance != null) UnityEngine.Object.DestroyImmediate(instance.gameObject);
        attacks.Clear();
    }
    static void Clear()
    {
        DestroyTransient(); ClearMovement();
        if (player != null) player.ClearPreview();
        if (pose != null) UnityEngine.Object.DestroyImmediate(pose);
        RuntimeFXPreviewSource.Clear();
        previousTime = 0; loopTime = 0;
        pose = null; owner = null; activeClip = null; movement = null; player = null; message = null;
    }
    static void DrawStatus(SceneView view)
    {
        if (string.IsNullOrEmpty(message)) return;
        Handles.BeginGUI(); GUI.Label(new Rect(50, 36, view.position.width - 62, 42), message, EditorStyles.helpBox); Handles.EndGUI();
    }
}
#endif
