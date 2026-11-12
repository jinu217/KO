using UnityEngine;

// The finisher unfolds the actual slash sheet along a fixed, authored motion envelope.
// Its geometry never follows recovery; each source frame supplies its own alpha/silhouette.
[DefaultExecutionOrder(1255)]
public sealed class MainBoss1Skill1Slash : MonoBehaviour
{
    public static readonly Vector2 Grip23=new Vector2(-1.275304f,-.025833f);
    public static readonly Vector2 Tip23=new Vector2(-5.400930f,.874199f);
    public static readonly Vector2 SweepReach=new Vector2(7.568068f,-2.732339f);
    public static readonly Vector2 SweepOuter=new Vector2(7.584104f,-4.196572f);
    public static readonly Vector2 SweepExit=new Vector2(6.218098f,-.437684f);
    MobEffectInstance effect;
    SpriteRenderer sprite,blade;
    MeshRenderer view;
    float frame;
    Transform motionSpace;
    public int SheetFrame {get;private set;}
    public Renderer View=>view;
    public Vector3 StartTip {get;private set;}
    public static bool Applies(BossEffects source,AnimationClip clip)=>source!=null && source.mainBoss && source.stage==1 && clip!=null &&
        (clip.name=="MainBoss1_skill1" || clip.name=="MainBoss1_Prepared_skill1" || clip.name=="MainBoss1_Prepared_skill1_Phase3");
    public static void Clear(ref MainBoss1Skill1Slash current)
    {
        if(current!=null){current.gameObject.SetActive(false);if(Application.isPlaying)Destroy(current.gameObject);else DestroyImmediate(current.gameObject);}current=null;
    }
    public static MobEffectInstance Sample(BossEffects source,AnimationClip clip,float time,ref MainBoss1Skill1Slash current)
    {
        float f=time*12;
        if(!Applies(source,clip) || f<24 || f>=26 || source.weaponAnchor==null){Clear(ref current);return null;}
        var blade=source.weaponAnchor.GetComponent<SpriteRenderer>();if(blade==null || blade.sprite==null){Clear(ref current);return null;}
        if(current==null)
        {
            var sheet=MainBoss1SlashComparison.Settings!=null?MainBoss1SlashComparison.Settings.horizontalSlash:source.spin;
            var instance=MobEffectInstance.Spawn(sheet,Vector3.zero,1,source.pixelsPerUnit,blade.sortingLayerID,blade.sortingOrder-1,source.gameObject.scene);
            if(instance==null)return null;
            current=instance.gameObject.AddComponent<MainBoss1Skill1Slash>();current.effect=instance;current.sprite=instance.GetComponent<SpriteRenderer>();current.blade=blade;
            current.Build(source.motionAnimator!=null?source.motionAnimator.transform:source.transform);
        }
        current.frame=f;current.Align();return current.effect;
    }
    public static void UpdateRuntime(BossEffects source,ref MainBoss1Skill1Slash current)
    {
        var animator=source.motionAnimator;
        if(!Application.isPlaying || !source.mainBoss || source.stage!=1 || animator==null || !animator.isActiveAndEnabled){Clear(ref current);return;}
        AnimationClip clip=null;float weight=0;
        foreach(var item in animator.GetCurrentAnimatorClipInfo(0))if(item.weight>weight){clip=item.clip;weight=item.weight;}
        if(clip==null){Clear(ref current);return;}
        Sample(source,clip,animator.GetCurrentAnimatorStateInfo(0).normalizedTime*clip.length,ref current);
    }
    void Build(Transform space)
    {
        motionSpace=space;
        StartTip=space.TransformPoint(Tip23);
    }
    void LateUpdate(){Align();}
    void Align()
    {
        if(effect==null || sprite==null || blade==null || motionSpace==null)return;
        float age=frame-24;
        SheetFrame=Mathf.Clamp(Mathf.FloorToInt(age<=1?1+age*2:3+(age-1)*6),0,9);
        effect.SetManualFrame(SheetFrame);
        const float aspect=.70f;
        Vector2 a=Tip23-Grip23,b=SweepExit-Grip23;
        float start=Mathf.Atan2(a.y/aspect,a.x)*Mathf.Rad2Deg,end=Mathf.Atan2(b.y/aspect,b.x)*Mathf.Rad2Deg;
        while(end<start)end+=360;
        float sx=Mathf.Max(.001f,Mathf.Abs(motionSpace.lossyScale.x));
        var pose=new BossSlashSweepVisual.SweepPose{
            center=motionSpace.TransformPoint(Grip23),start=start,end=end,
            radius=new Vector2(b.x,b.y/aspect).magnitude*sx,
            aspect=aspect*Mathf.Abs(motionSpace.lossyScale.y)/sx};
        // 25f is contact. Recovery must not stretch or drag the last sheet cells.
        // The narrow edge-on sprite is foreshortening. Reach the authored finish
        // instead of cutting the entire arc down to the loaded blade's radius.
        float theta=end*Mathf.Deg2Rad;
        Vector3 tip=pose.center+new Vector3(Mathf.Cos(theta)*Mathf.Sign(motionSpace.lossyScale.x),Mathf.Sin(theta)*pose.aspect,0)*pose.radius;
        float reveal=Mathf.Clamp01((frame-23)/2);
        float alpha=.9f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(25.5f,26,frame)));
        sprite.color=Color.white;
        var visual=BossSlashSweepVisual.Draw(sprite,blade,BossSlashSweepVisual.Plane.Horizontal,
            Mathf.Sign(motionSpace.lossyScale.x),alpha,pose:pose,reveal:reveal,horizontalSheet:true,limitingTip:tip,fitStingHead:true,horizontalDepth:.25f,horizontalForward:.05f);
        view=visual!=null?visual.View as MeshRenderer:null;
    }
}
