using UnityEngine;

// A thrust stays behind the striking end, including recovery and animated scale.
[DefaultExecutionOrder(1300)]
public sealed class BossWeaponThrustAttachment : MonoBehaviour
{
    SpriteRenderer effect, blade;
    public void Configure(SpriteRenderer target, Transform weapon)
    {
        effect=target;blade=weapon!=null?weapon.GetComponent<SpriteRenderer>():null;Align();
    }
    public void Align()=>Apply(effect,blade);
    void LateUpdate()=>Align();
    public static void Apply(SpriteRenderer effect,SpriteRenderer blade)
    {
        if(effect==null || blade==null || effect.sprite==null || blade.sprite==null)return;
        Vector3 tip=BossWeaponSlashAttachment.WorldTip(blade),axis=tip-blade.transform.position;
        float length=axis.magnitude;if(length<.001f){effect.enabled=false;return;}
        axis/=length;
        // Use the whole source cell so shrinking ink never enlarges the effect.
        float width=effect.sprite.rect.width/effect.sprite.pixelsPerUnit;
        float height=effect.sprite.rect.height/effect.sprite.pixelsPerUnit;
        float scale=Mathf.Min(length*.85f/Mathf.Max(.001f,width),length*.45f/Mathf.Max(.001f,height));
        effect.transform.SetPositionAndRotation(tip-axis*(width*scale*.5f+.02f),Quaternion.Euler(0,0,Mathf.Atan2(axis.y,axis.x)*Mathf.Rad2Deg));
        effect.transform.localScale=Vector3.one*scale;
        effect.flipX=false;effect.flipY=false;
        effect.sortingLayerID=blade.sortingLayerID;effect.sortingOrder=blade.sortingOrder-1;
    }
}
