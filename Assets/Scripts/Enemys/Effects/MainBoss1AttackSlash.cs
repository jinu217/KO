using UnityEngine;

// MainBoss1's 3/4-view basic swings: one clip clock for preview and gameplay.
[DefaultExecutionOrder(1250)]
public sealed class MainBoss1AttackSlash : MonoBehaviour
{
    MobEffectInstance effect;
    SpriteRenderer sprite, blade;
    int hit;
    float facing, swingAge;
    Transform motionSpace;

    public static bool Applies(BossEffects source, AnimationClip clip)
    {
        if(source == null || !source.mainBoss || source.stage != 1 || clip == null) return false;
        return clip.name == "MainBoss1_Attack" || clip.name == "MainBoss1_Prepared_Attack" || clip.name == "MainBoss1_Prepared_Attack_Phase3";
    }
    public static void Clear(ref MainBoss1AttackSlash current)
    {
        if(current != null)
        {
            current.gameObject.SetActive(false);
            if(Application.isPlaying) Destroy(current.gameObject); else DestroyImmediate(current.gameObject);
        }
        current = null;
    }
    public static MobEffectInstance Sample(BossEffects source, AnimationClip clip, float time, float direction, ref MainBoss1AttackSlash current)
    {
        float frame = time * 12f;
        int ordinal = frame > 6f + .0001f && frame < 8.5f - .0001f ? 0 : frame > 18f + .0001f && frame < 20.5f - .0001f ? 1 : -1;
        if(!Applies(source,clip) || ordinal < 0 || source.weaponAnchor == null) { Clear(ref current); return null; }
        var weapon = source.weaponAnchor.GetComponent<SpriteRenderer>();
        if(weapon == null || weapon.sprite == null) { Clear(ref current); return null; }
        if(current != null && current.hit != ordinal) Clear(ref current);
        if(current == null)
        {
            var kind = ordinal == 0 ? BossEffects.Kind.Horizontal : BossEffects.Kind.Down;
            var sheet = ordinal == 0 ? source.spin : source.attack;
            if(MainBoss1SlashComparison.UseOriginal(source)) sheet = MainBoss1SlashComparison.Settings.SelectEffect(kind,sheet);
            else if(BossMotionFXSettings.Settings != null) sheet = BossMotionFXSettings.Settings.Effect(kind,sheet);
            var instance = MobEffectInstance.Spawn(sheet,weapon.transform.position,direction,source.pixelsPerUnit,
                weapon.sortingLayerID,weapon.sortingOrder-1,source.gameObject.scene);
            if(instance == null) return null;
            current = instance.gameObject.AddComponent<MainBoss1AttackSlash>();
            current.effect=instance; current.sprite=instance.GetComponent<SpriteRenderer>(); current.blade=weapon; current.hit=ordinal;
        }
        current.facing=direction;current.motionSpace=source.motionAnimator!=null?source.motionAnimator.transform:source.transform;
        // f6/f18 are the windup boundary; the leading arc reaches its full shape
        // at f8/f20; the last flecks clear half a frame later.
        float age = frame - (ordinal == 0 ? 6f : 18f);
        current.swingAge=age;
        // Sting reaches its broad frame at contact, then clears within half a motion frame.
        float sheetFrame=ordinal==0?(age<=2?age*1.5f:3+(age-2)*12):(age<=2?age*3f:6+(age-2)*8);
        current.effect.SetManualFrame(Mathf.Clamp(Mathf.FloorToInt(sheetFrame),0,9));
        current.Align();
        return current.effect;
    }
    public static void UpdateRuntime(BossEffects source, ref MainBoss1AttackSlash current)
    {
        if(!source.mainBoss || source.stage != 1) { Clear(ref current); return; }
        var animator=source.motionAnimator;
        if(!Application.isPlaying || animator==null || !animator.isActiveAndEnabled) { Clear(ref current); return; }
        var clips=animator.GetCurrentAnimatorClipInfo(0);
        AnimationClip clip=null; float weight=0;
        foreach(var item in clips) if(item.weight>weight) { weight=item.weight;clip=item.clip; }
        if(!Applies(source,clip)) { Clear(ref current); return; }
        float time=animator.GetCurrentAnimatorStateInfo(0).normalizedTime*clip.length;
        Sample(source,clip,time,Mathf.Sign(animator.transform.lossyScale.x),ref current);
    }
    void LateUpdate() { Align(); }
    public void Align()
    {
        if(sprite==null || sprite.sprite==null || blade==null || blade.sprite==null)return;
        sprite.sortingLayerID=blade.sortingLayerID;sprite.sortingOrder=blade.sortingOrder-1;
        sprite.transform.position=blade.transform.position;sprite.transform.rotation=Quaternion.identity;sprite.transform.localScale=Vector3.one;
        sprite.color=Color.white;
        // Keep the approved contact pose; only shorten the post-contact tail.
        float fade=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(2,2.5f,swingAge));
        float alpha=.85f*Mathf.SmoothStep(0,1,Mathf.Clamp01(swingAge/.45f))*fade;
        BossSlashSweepVisual.SweepPose? pose=null;
        if(MainBoss1SlashComparison.Settings!=null && MainBoss1SlashComparison.Settings.TryBasicSweep(hit==0,swingAge,motionSpace,out var authored))pose=authored;
        // The flattened blade is a 3/4-view turn, not a shorter weapon.
        // Bound the horizontal cut by the loaded/contact poses, never its edge-on scale.
        Vector3? limit=null;
        if(hit==0 && pose.HasValue)
        {
            var arc=pose.Value;float end=arc.end*Mathf.Deg2Rad;
            limit=arc.center+new Vector3(Mathf.Cos(end)*Mathf.Sign(facing),Mathf.Sin(end)*arc.aspect,0)*arc.radius;
        }
        BossSlashSweepVisual.Draw(sprite,blade,hit==0?BossSlashSweepVisual.Plane.Horizontal:BossSlashSweepVisual.Plane.Down,
            facing,alpha,pose:pose,reveal:hit==0?Mathf.Clamp01(swingAge/2):(float?)null,alignSourceHead:true,nativeSilhouette:hit==0,limitingTip:limit,fitStingHead:hit==0,horizontalDepth:.30f,horizontalForward:.05f);
    }
    public static Vector3 WorldTip(SpriteRenderer renderer) => BossWeaponSlashAttachment.WorldTip(renderer);
}
