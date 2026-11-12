using UnityEngine;

// The clip stores small flags, never a SortingLayer ID rounded to a float.
[ExecuteAlways, DisallowMultipleComponent, DefaultExecutionOrder(1100)]
public sealed class BossRearWeaponSorting : MonoBehaviour
{
    [HideInInspector] public float active, front, armFront, attack;
    SpriteRenderer[] rearArm;
    bool wasArmFront;
    int[] rearLayers, rearOrders;
    void ApplyRearArm()
    {
        if(armFront<=.5f && !wasArmFront)return;
        if(rearArm==null)
        {
            var parts=new System.Collections.Generic.List<SpriteRenderer>();
            foreach(var r in GetComponentsInChildren<SpriteRenderer>(true))
                if(r.name=="Shoulder_B" || r.name=="Forearm_B")parts.Add(r);
            rearArm=parts.ToArray();rearLayers=new int[rearArm.Length];rearOrders=new int[rearArm.Length];
            for(int i=0;i<rearArm.Length;i++){rearLayers[i]=rearArm[i].sortingLayerID;rearOrders[i]=rearArm[i].sortingOrder;}
        }
        for(int i=0;i<rearArm.Length;i++)Set(rearArm[i],armFront>.5f?SortingLayer.NameToID("Front"):rearLayers[i],armFront>.5f?handOrder-2+i:rearOrders[i]);
        wasArmFront=armFront>.5f;
    }
    [SerializeField] SpriteRenderer hand, weapon;
    [SerializeField] bool followExistingWeapon;
    [SerializeField] SpriteRenderer frontHand;
    [SerializeField] bool alwaysBack, attackFrontOnly, actionFront, behindBothHands;
    public void ConfigureRules(int stage, bool main)
    {
        alwaysBack=stage==3 && !main; attackFrontOnly=stage==3 && main;
        actionFront=stage==2 && !main; behindBothHands=stage==1 && main;
        foreach(var r in GetComponentsInChildren<SpriteRenderer>(true))if(r.name=="Hand_F")frontHand=r;
    }
    static int Depth(SpriteRenderer a,SpriteRenderer b)
    {
        int value=SortingLayer.GetLayerValueFromID(a.sortingLayerID).CompareTo(SortingLayer.GetLayerValueFromID(b.sortingLayerID));
        return value!=0?value:a.sortingOrder.CompareTo(b.sortingOrder);
    }
    [SerializeField, HideInInspector] int handLayer, weaponLayer, handOrder, weaponOrder;
#if UNITY_EDITOR
    bool previewing;
#endif
    public void Configure(SpriteRenderer rearHand, SpriteRenderer blade, bool follow)
    {
        hand=rearHand; weapon=blade; followExistingWeapon=follow;
        handLayer=hand.sortingLayerID; handOrder=hand.sortingOrder;
        if(weapon!=null) { weaponLayer=weapon.sortingLayerID; weaponOrder=weapon.sortingOrder; }
    }
    void OnEnable()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update -= Preview;
        UnityEditor.EditorApplication.update += Preview;
#endif
    }
    void OnDidApplyAnimationProperties() { Apply(); }
    void LateUpdate() { Apply(); }
    void OnDisable()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update -= Preview;
#endif
        active=front=armFront=attack=0; Apply();
    }
    public void Apply()
    {
        ApplyRearArm();
        bool action=attackFrontOnly?attack>.5f:active>.5f;
        int layer=followExistingWeapon && weapon!=null ? weapon.sortingLayerID : SortingLayer.NameToID(front>.5f?"Front":"Back");
        int bladeOrder=followExistingWeapon && weapon!=null ? weapon.sortingOrder : Mathf.Min(weaponOrder,handOrder-1);
        if(alwaysBack)Set(weapon,weaponLayer,weaponOrder);
        else if(attackFrontOnly || actionFront)Set(weapon,action?SortingLayer.NameToID("Front"):weaponLayer,weaponOrder);
        else if(!followExistingWeapon)Set(weapon,action?layer:weaponLayer,action?bladeOrder:weaponOrder);
        if(weapon!=null && behindBothHands && frontHand!=null && Depth(weapon,frontHand)>=0)
            Set(weapon,frontHand.sortingLayerID,frontHand.sortingOrder-1);
        if(weapon!=null){layer=weapon.sortingLayerID;bladeOrder=weapon.sortingOrder;}
        Set(hand,action?layer:handLayer,action && weapon!=null?Mathf.Max(handOrder,bladeOrder+1):handOrder);
        // A grip must stay over the blade even when a separate helper changes blade depth.
        if(hand!=null && weapon!=null && Depth(hand,weapon)<=0)
            Set(hand,weapon.sortingLayerID,Mathf.Max(handOrder,weapon.sortingOrder+1));
    }
    void Set(SpriteRenderer renderer,int layer,int order)
    {
        if(renderer==null) return;
#if UNITY_EDITOR
        if(!Application.isPlaying && UnityEditor.AnimationMode.InAnimationMode())
        {
            Record(renderer,"m_SortingLayerID",renderer.sortingLayerID.ToString());
            Record(renderer,"m_SortingOrder",renderer.sortingOrder.ToString());
        }
#endif
        renderer.sortingLayerID=layer; renderer.sortingOrder=order;
    }
#if UNITY_EDITOR
    void Record(SpriteRenderer renderer,string property,string value)
    {
        UnityEditor.AnimationMode.AddPropertyModification(
            UnityEditor.EditorCurveBinding.DiscreteCurve(UnityEditor.AnimationUtility.CalculateTransformPath(renderer.transform,transform),typeof(SpriteRenderer),property),
            new UnityEditor.PropertyModification { target=renderer,propertyPath=property,value=value },true);
    }
    void Preview()
    {
        if(this==null || !isActiveAndEnabled || Application.isPlaying) return;
        if(UnityEditor.AnimationMode.InAnimationMode()) { previewing=true; Apply(); }
        else if(previewing) { previewing=false; active=front=armFront=attack=0; Apply(); }
    }
#endif
}
