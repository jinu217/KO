using UnityEngine;

// Lock the strike center and angles. Only authored weapon scale may resize the sweep.
public sealed class BossSlashSweepAnchor : MonoBehaviour
{
    object eventKey;
    int eventPart;
    float lastAge, facing, scaleAtCapture;
    Vector3 sourceTip;
    bool captured;
    BossSlashSweepVisual.SweepPose pose;

    public static void Reset(SpriteRenderer renderer)
    {
        var anchor=renderer!=null?renderer.GetComponent<BossSlashSweepAnchor>():null;
        if(anchor!=null){anchor.captured=false;anchor.eventKey=null;}
    }
    public static BossSlashSweepVisual.SweepPose FromWeapon(SpriteRenderer blade,
        BossSlashSweepVisual.Plane plane,float facing,Transform sampled=null)
    {
        var space=sampled!=null?sampled:blade.transform;
        Vector3 localTip=blade.transform.InverseTransformPoint(BossWeaponSlashAttachment.WorldTip(blade));
        Vector3 center=space.position,delta=space.TransformPoint(localTip)-center;
        float aspect=plane==BossSlashSweepVisual.Plane.Horizontal?
            Mathf.Max(.28f,Mathf.Abs(delta.y)/Mathf.Max(.001f,delta.magnitude)):1;
        var projected=new Vector2(delta.x*(facing<0?-1:1),delta.y/aspect);
        float end=Mathf.Atan2(projected.y,projected.x)*Mathf.Rad2Deg;
        float span=plane==BossSlashSweepVisual.Plane.Down?-165:plane==BossSlashSweepVisual.Plane.Up?150:160;
        return new BossSlashSweepVisual.SweepPose{center=center,radius=projected.magnitude,aspect=aspect,start=end-span,end=end};
    }
    // Ignore rotation/position and facing flips when measuring animated size.
    // This prevents squash/stretch correction from reintroducing weapon-angle wobble.
    public static float ScaleReach(Transform space,Vector3 localTip)
    {
        Vector3 size=localTip;
        for(var t=space;t!=null;t=t.parent)size=Vector3.Scale(size,t.localScale);
        return size.magnitude;
    }
    public static void Apply(SpriteRenderer renderer,SpriteRenderer blade,BossSlashSweepVisual.Plane plane,
        object key,int part,float age,float reveal,BossSlashSweepVisual.SweepPose? proposed=null,
        float opacity=.85f,float overlap=.04f,bool? horizontalSheet=null,bool nativeSilhouette=true,MobEffects.Effect sheetOverride=null,float? sheetProgress=null,float bandThickness=1)
    {
        if(renderer==null || blade==null || renderer.sprite==null || blade.sprite==null)return;
        var anchor=renderer.GetComponent<BossSlashSweepAnchor>()??renderer.gameObject.AddComponent<BossSlashSweepAnchor>();
        if(!anchor.captured || !ReferenceEquals(anchor.eventKey,key) || anchor.eventPart!=part || age<anchor.lastAge-.0001f)
        {
            var animator=blade.GetComponentInParent<Animator>();
            anchor.facing=animator!=null?Mathf.Sign(animator.transform.TransformVector(Vector3.right).x):1;
            anchor.pose=proposed??FromWeapon(blade,plane,anchor.facing);
            var boss=blade.GetComponentInParent<BossEffects>();
            if(boss!=null && boss.stage==1 && !boss.mainBoss && plane==BossSlashSweepVisual.Plane.Horizontal)
                anchor.pose.center+=Vector3.right*.2f*anchor.facing;
            anchor.sourceTip=blade.transform.InverseTransformPoint(BossWeaponSlashAttachment.WorldTip(blade));
            anchor.scaleAtCapture=Mathf.Max(.0001f,ScaleReach(blade.transform,anchor.sourceTip));
            float end=anchor.pose.end*Mathf.Deg2Rad;
            float ellipseReach=new Vector2(Mathf.Cos(end),Mathf.Sin(end)*anchor.pose.aspect).magnitude;
            // Match the blade's current length, including nonuniform animation scale.
            if(!proposed.HasValue)anchor.pose.radius=anchor.scaleAtCapture
                /Mathf.Max(.001f,ellipseReach)*(1-Mathf.Clamp01(overlap));
            anchor.eventKey=key;anchor.eventPart=part;anchor.captured=true;
        }
        anchor.lastAge=age;
        renderer.sortingLayerID=blade.sortingLayerID;renderer.sortingOrder=blade.sortingOrder-1;
        var scaledPose=anchor.pose;
        if(key is BossWeaponSlashTrail.Track && proposed.HasValue)scaledPose.center=proposed.Value.center;
        // A sampled attack already contains animated reach. Recovery must not pull its completed arc backwards.
        if(!(key is BossWeaponSlashTrail.Track))scaledPose.radius*=ScaleReach(blade.transform,anchor.sourceTip)/anchor.scaleAtCapture;
        BossSlashSweepVisual.Draw(renderer,blade,plane,anchor.facing,opacity,pose:scaledPose,reveal:Mathf.Clamp01(reveal),horizontalSheet:horizontalSheet,nativeSilhouette:nativeSilhouette,sheetOverride:sheetOverride,constrainToBlade:!(key is BossWeaponSlashTrail.Track),progress:sheetProgress,bandThickness:bandThickness);
    }
    void OnDisable(){captured=false;eventKey=null;}
}
