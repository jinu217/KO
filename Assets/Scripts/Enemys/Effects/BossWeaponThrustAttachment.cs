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
    public static void ApplyBodySting(SpriteRenderer effect,SpriteRenderer blade,Transform body)
    {
        if(effect==null || effect.sprite==null || blade==null || body==null)return;
        var torso=body.GetComponent<SpriteRenderer>();if(torso==null)return;
        var b=BossEffects.VisibleBounds(torso);var anim=blade.GetComponentInParent<Animator>();if(anim==null)return;
        var silhouette=b;
        foreach(var part in anim.GetComponentsInChildren<SpriteRenderer>(true))if(part.sprite!=null && (part.name=="Head" || part.name=="Foot_F" || part.name=="Foot_B"))silhouette.Encapsulate(BossEffects.VisibleBounds(part));
        b.center=new Vector3(b.center.x,silhouette.center.y,b.center.z);
        float facing=anim!=null?Mathf.Sign(anim.transform.TransformVector(Vector3.right).x):1;
        Vector3 axis=Vector3.right*facing,tip=BossWeaponSlashAttachment.WorldTip(blade);
        Vector3 back=b.center-axis*(b.extents.x+b.size.y*.35f);
        float length=Mathf.Max(silhouette.size.y*1.4f,Vector3.Dot(tip-back,axis)+b.size.y*.30f);
        float width=effect.sprite.rect.width/effect.sprite.pixelsPerUnit,height=effect.sprite.rect.height/effect.sprite.pixelsPerUnit;
        float sx=length/(width*43f/44),sy=silhouette.size.y*.55f/(height*17f/42);
        var rotation=Quaternion.Euler(0,0,facing>0?0:180);
        effect.transform.SetPositionAndRotation(back+axis*length*.5f+rotation*new Vector3(-width*sx*.5f/44,-height*sy*1.5f/42,0),rotation);
        effect.transform.localScale=new Vector3(sx,sy,1);effect.flipX=effect.flipY=false;
        int layer=torso.sortingLayerID,order=torso.sortingOrder-1;
        foreach(var part in anim.GetComponentsInChildren<SpriteRenderer>(true)){int a=SortingLayer.GetLayerValueFromID(part.sortingLayerID),v=SortingLayer.GetLayerValueFromID(layer);if(a<v){layer=part.sortingLayerID;order=part.sortingOrder-1;}else if(a==v)order=Mathf.Min(order,part.sortingOrder-1);}
        effect.sortingLayerID=layer;effect.sortingOrder=order;
    }
    public void Align()=>Apply(effect,blade,broadThrust);
    void LateUpdate()=>Align();
    public const float Main3Skill2ExtraLength = 1.24f * .25f;
    public static Vector3 Main3Skill2LeadingTip(SpriteRenderer blade)
    {
        Vector3 tip = BossWeaponSlashAttachment.WorldTip(blade);
        return tip + (tip - blade.transform.position) * (.07f + Main3Skill2ExtraLength);
    }
    public static void Apply(SpriteRenderer effect,SpriteRenderer blade,bool broadThrust=false,bool bladeRay=false,bool asting=false,bool extendedThrust=false)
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
            Vector3 rimOffset=Vector3.right*facing*radius*.10f;
            effect.sortingLayerID=blade.sortingLayerID;effect.sortingOrder=blade.sortingOrder-1;
            BossSlashSweepVisual.Draw(effect,blade,BossSlashSweepVisual.Plane.Down,facing,.95f,
                pose:new BossSlashSweepVisual.SweepPose{center=blade.transform.position+rimOffset,radius=radius*1.08f,aspect=.82f,start=55,end=-55},
                horizontalSheet:true,nativeSilhouette:false,limitingTip:tip+rimOffset+Vector3.right*facing*radius*.08f,fitStingHead:true,bandThickness:1.4f);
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
        bool enveloping=asting || source!=null && (source.stage==2 && !source.mainBoss || source.stage==3 && source.mainBoss || source.stage==5);
        if(enveloping){
            // Asting fits the peak ink (43 x 17), rather than the transparent 44 x 42 cell.
            float weaponWidth=blade.transform.TransformVector(Vector3.right*blade.sprite.bounds.size.x).magnitude;
            float extra=extendedThrust || source!=null && source.UsesExtendedThrust ? length*Main3Skill2ExtraLength : 0;
            float visibleLength=length*1.24f+extra,visibleHeight=Mathf.Max(length*.32f,Mathf.Min(length*.70f,weaponWidth*1.6f));
            float sx=visibleLength/Mathf.Max(.001f,width*43f/44),sy=visibleHeight/Mathf.Max(.001f,height*17f/42);
            var rotation=Quaternion.Euler(0,0,Mathf.Atan2(axis.y,axis.x)*Mathf.Rad2Deg);
            Vector3 inkCenter=tip-axis*(visibleLength*.5f-length*.07f-extra);
            Vector3 cellOffset=new Vector3(-.5f/44*width*sx,-1.5f/42*height*sy,0);
            effect.transform.SetPositionAndRotation(inkCenter+rotation*cellOffset,rotation);
            effect.transform.localScale=new Vector3(sx,sy,1);effect.flipX=false;effect.flipY=false;
            effect.sortingLayerID=blade.sortingLayerID;effect.sortingOrder=blade.sortingOrder-1;return;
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
