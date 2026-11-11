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
    const int Columns=48,Rows=56;
    MobEffectInstance effect;
    SpriteRenderer sprite,blade;
    SpriteRenderer[] characterParts;
    Mesh mesh;
    Material material;
    MeshRenderer view;
    Vector2[] cellUV,uv;
    float frame;
    Transform motionSpace;
    Vector3[] authoredVertices,limitedVertices;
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
        var source=sprite.sprite;
        var animator=blade.GetComponentInParent<Animator>();characterParts=animator!=null?animator.GetComponentsInChildren<SpriteRenderer>():new[]{blade};
        cellUV=new Vector2[(Columns+1)*(Rows+1)];uv=new Vector2[cellUV.Length];var vertices=new Vector3[cellUV.Length];
        var colors=new Color[cellUV.Length];var triangles=new int[Columns*Rows*6];
        // Source slash_medium pivot: its ink travels from lower-left to upper-right.
        // Map that travel to the sword's 23f starting edge, underneath the body, and
        // the established visual exit. These are spatial shape anchors, not hit times.
        // The cut ends at 25f; recovery poses never resize or extend this envelope.
        const float aspect=.70f;Vector2 a=Tip23-Grip23,b=SweepExit-Grip23;
        float start=Mathf.Atan2(a.y/aspect,a.x),end=Mathf.Atan2(b.y/aspect,b.x);
        while(end<start)end+=Mathf.PI*2;
        float r0=new Vector2(a.x,a.y/aspect).magnitude,r1=new Vector2(b.x,b.y/aspect).magnitude;
        Vector2 stretched=SweepReach-Grip23;float r26=new Vector2(stretched.x,stretched.y/aspect).magnitude;
        Vector2 peak=SweepOuter-Grip23;float rPeak=new Vector2(peak.x,peak.y/aspect).magnitude;
        Vector2 center=new Vector2(20.5f/55,34.5f/79);
        // Radii are expressed in source-cell width units so source pixels keep
        // their shape, gaps and the detached flecks in the later sheet frames.
        float sourceAspect=source.rect.height/source.rect.width;
        bool linear=source.texture.name.Equals("sting",System.StringComparison.OrdinalIgnoreCase);
        int k=0;
        for(int y=0;y<=Rows;y++)for(int x=0;x<=Columns;x++)
        {
            Vector2 v=new Vector2(x/(float)Columns,y/(float)Rows);cellUV[k]=v;
            Vector2 d=new Vector2(v.x-center.x,(v.y-center.y)*sourceAspect);
            float angle=Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg;
            float u=linear?v.x:(angle+139.604224f)/234.104224f;
            float t=Mathf.Clamp01(u),r=t<.62f?Mathf.Lerp(r0,r26,Mathf.SmoothStep(0,1,t/.62f)):
                t<.76f?Mathf.Lerp(r26,rPeak,Mathf.SmoothStep(0,1,(t-.62f)/.14f)):
                Mathf.Lerp(rPeak,r1,Mathf.SmoothStep(0,1,(t-.76f)/.24f));
            float theta=Mathf.LerpUnclamped(start,end,u);
            float radial=linear?Mathf.Lerp(.68f,1.04f,v.y):d.magnitude/Mathf.Lerp(.48940925f,.67f,Mathf.SmoothStep(0,1,t));
            Vector2 local=Grip23+new Vector2(Mathf.Cos(theta),Mathf.Sin(theta)*aspect)*r*radial;
            vertices[k]=space.TransformPoint(local);colors[k++]=Color.white;
        }
        k=0;for(int y=0;y<Rows;y++)for(int x=0;x<Columns;x++)
        {int i=y*(Columns+1)+x;triangles[k++]=i;triangles[k++]=i+Columns+1;triangles[k++]=i+1;triangles[k++]=i+1;triangles[k++]=i+Columns+1;triangles[k++]=i+Columns+2;}
        transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);transform.localScale=Vector3.one;
        StartTip=space.TransformPoint(Tip23);
        authoredVertices=new Vector3[vertices.Length];limitedVertices=new Vector3[vertices.Length];
        for(int i=0;i<vertices.Length;i++)authoredVertices[i]=space.InverseTransformPoint(vertices[i]);
        mesh=new Mesh{name="MainBoss1 finisher animated slash",hideFlags=HideFlags.DontSave};mesh.vertices=vertices;mesh.colors=colors;mesh.uv=uv;mesh.triangles=triangles;mesh.RecalculateBounds();
        var child=new GameObject("Native slash sheet"){hideFlags=HideFlags.DontSave};child.transform.SetParent(transform,false); child.AddComponent<MeshFilter>().sharedMesh=mesh;view=child.AddComponent<MeshRenderer>();
        material=new Material(Shader.Find("KO/BossPixelSlash")){mainTexture=source.texture,hideFlags=HideFlags.DontSave};view.sharedMaterial=material;
        sprite.forceRenderingOff=true;
    }
    void LateUpdate(){Align();}
    void Align()
    {
        if(effect==null || sprite==null || mesh==null)return;
        float age=frame-24;
        // 25f ends this cut. Recovery's 26f weapon stretch must not enlarge its trail.
        Vector2 tip=frame<=25?(Vector2)motionSpace.InverseTransformPoint(BossWeaponSlashAttachment.WorldTip(blade)):new Vector2(1.2616f,.2458f);
        const float aspect=.70f;
        Vector2 axis=tip-Grip23;axis.y/=aspect;
        float limit=axis.magnitude,end=Mathf.Atan2(axis.y,axis.x)*Mathf.Rad2Deg;
        while(end<180)end+=360;
        for(int i=0;i<authoredVertices.Length;i++){
            Vector2 d=(Vector2)authoredVertices[i]-Grip23;d.y/=aspect;
            float angle=Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg;while(angle<170)angle+=360;
            angle=Mathf.Min(angle,end)*Mathf.Deg2Rad;
            Vector2 point=Grip23+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)*aspect)*Mathf.Min(d.magnitude,limit);
            limitedVertices[i]=motionSpace.TransformPoint(point);
        }
        mesh.vertices=limitedVertices;mesh.RecalculateBounds();
        SheetFrame=Mathf.Clamp(Mathf.FloorToInt(age<=.8f?age*7.5f:6+(age-.8f)*(4/1.2f)),0,9);
        effect.SetManualFrame(SheetFrame);sprite.forceRenderingOff=true;
        var s=sprite.sprite;Rect rect=s.textureRect;var texture=s.texture;
        for(int i=0;i<uv.Length;i++)uv[i]=new Vector2((rect.x+.5f+cellUV[i].x*(rect.width-1))/texture.width,(rect.y+.5f+cellUV[i].y*(rect.height-1))/texture.height);
        mesh.uv=uv;
        material.SetVector("_CellRect",new Vector4(rect.x/texture.width,rect.y/texture.height,rect.width/texture.width,rect.height/texture.height));
        material.color=new Color(1,1,1,.9f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(25.5f,26,frame))));
        view.enabled=sprite.enabled;
        int layer=blade.sortingLayerID,order=blade.sortingOrder-1;
        foreach(var part in characterParts)
        {if(part==null || !part.enabled || part.sprite==null)continue;int v=SortingLayer.GetLayerValueFromID(part.sortingLayerID),current=SortingLayer.GetLayerValueFromID(layer);if(v<current){layer=part.sortingLayerID;order=part.sortingOrder-1;}else if(v==current)order=Mathf.Min(order,part.sortingOrder-1);}
        view.sortingLayerID=layer;view.sortingOrder=order;
    }
    void OnDestroy(){if(Application.isPlaying){if(mesh!=null)Destroy(mesh);if(material!=null)Destroy(material);}else{if(mesh!=null)DestroyImmediate(mesh);if(material!=null)DestroyImmediate(material);}}
}
