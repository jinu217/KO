using UnityEngine;

// A thrust stays behind the striking end, including recovery and animated scale.
[DefaultExecutionOrder(1300)]
public sealed class BossWeaponThrustAttachment : MonoBehaviour
{
    SpriteRenderer effect, blade;
    bool broadThrust;
    public void Configure(SpriteRenderer target, Transform weapon, bool broad=false)
    {
        effect=target;blade=weapon!=null?weapon.GetComponent<SpriteRenderer>():null;broadThrust=broad;Align();
    }
    public void Align()=>Apply(effect,blade,broadThrust);
    void LateUpdate()=>Align();
    public static void Apply(SpriteRenderer effect,SpriteRenderer blade,bool broadThrust=false,bool bladeRay=false)
    {
        if(effect==null || blade==null || effect.sprite==null || blade.sprite==null)return;
        Vector3 tip=BossWeaponSlashAttachment.WorldTip(blade);
        if(broadThrust)
        {
            // Mid4 pushes the shaft horizontally. The hooked scythe tip points down,
            // so using grip-to-tip as the thrust axis makes Sting dive below the attack.
            var animator=blade.GetComponentInParent<Animator>();
            float facing=animator!=null?Mathf.Sign(animator.transform.lossyScale.x):1;
            var bounds=BossEffects.VisibleBounds(blade);
            tip=new Vector3(facing>0?bounds.max.x:bounds.min.x,blade.transform.position.y,blade.transform.position.z);
        }
        if(broadThrust)
        {
            var animator=blade.GetComponentInParent<Animator>();float facing=animator!=null?Mathf.Sign(animator.transform.lossyScale.x):1;
            float radius=Mathf.Abs(tip.x-blade.transform.position.x);
            Vector3 rimOffset=Vector3.right*facing*radius*.045f;
            effect.sortingLayerID=blade.sortingLayerID;effect.sortingOrder=blade.sortingOrder-1;
            BossSlashSweepVisual.Draw(effect,blade,BossSlashSweepVisual.Plane.Down,facing,.95f,
                pose:new BossSlashSweepVisual.SweepPose{center=blade.transform.position+rimOffset,radius=radius,aspect=.65f,start=50,end=-50},
                horizontalSheet:true,nativeSilhouette:false,limitingTip:tip+rimOffset,fitStingHead:true);
            return;
        }
        Vector3 axis=tip-blade.transform.position;
        float length=axis.magnitude;if(length<.001f){effect.enabled=false;return;}
        axis/=length;
        // Use the whole source cell so shrinking ink never enlarges the effect.
        float width=effect.sprite.rect.width/effect.sprite.pixelsPerUnit;
        float height=effect.sprite.rect.height/effect.sprite.pixelsPerUnit;
        var source=blade.GetComponentInParent<BossEffects>();
        if(bladeRay)
        {
            float rayScale=length/Mathf.Max(.001f,width);
            effect.transform.SetPositionAndRotation(blade.transform.position+axis*length*.5f,Quaternion.Euler(0,0,Mathf.Atan2(axis.y,axis.x)*Mathf.Rad2Deg));
            effect.transform.localScale=new Vector3(rayScale,rayScale*.42f,1);
            effect.flipX=false;effect.flipY=false;
            effect.sortingLayerID=blade.sortingLayerID;effect.sortingOrder=blade.sortingOrder+1;
            return;
        }
        bool spear=source!=null && (source.stage==2 && !source.mainBoss || source.stage==3 && source.mainBoss);
        float scale=Mathf.Min(length*(broadThrust?1.15f:spear?1.05f:.90f)/Mathf.Max(.001f,width),length*(broadThrust?.64f:spear?.80f:.50f)/Mathf.Max(.001f,height));
        // Expose the original sting beside the rear edge of the blade, still behind its tip.
        Vector3 normal=new Vector3(axis.y,-axis.x,0);if(normal.y>0)normal=-normal;
        float bladeWidth=blade.transform.TransformVector(Vector3.right*blade.sprite.bounds.size.x).magnitude;
        bool sideClearance=source!=null && source.stage==2 && !source.mainBoss;
        float separation=Mathf.Min(length*(sideClearance?.26f:.14f),Mathf.Max(bladeWidth*.42f,height*scale*(sideClearance?.40f:.18f)));
        effect.transform.SetPositionAndRotation(tip-axis*(width*scale*.5f+length*(broadThrust?.015f:.06f))+normal*separation,Quaternion.Euler(0,0,Mathf.Atan2(axis.y,axis.x)*Mathf.Rad2Deg));
        effect.transform.localScale=Vector3.one*scale;
        effect.flipX=false;effect.flipY=false;
        effect.sortingLayerID=blade.sortingLayerID;effect.sortingOrder=blade.sortingOrder-1;
    }
}
