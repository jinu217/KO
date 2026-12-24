using UnityEngine;

// The established sweep pose supplies the path; the actual slash sheet supplies
// every frame's silhouette, holes and dissolving flecks. No solid-texel ribbon.
public sealed class BossSlashSweepVisual : MonoBehaviour
{
    public struct SweepPose { public Vector3 center;public float radius,aspect,start,end; }
    public enum Plane { Down, Up, Horizontal, Spin }
    // Visual clock only: attack events and authored world paths stay unchanged.
    public const float PlaybackSpeed=1.25f;
    const int Columns=64,Rows=48;
    Mesh mesh;
    MeshRenderer view;
    Material material;
    SpriteRenderer owner;
    bool rendering;Mesh frontMesh;MeshRenderer frontView;bool frontRendering;
    readonly System.Collections.Generic.List<int> frontTriangles=new System.Collections.Generic.List<int>();
    Animator character;
    SpriteRenderer[] characterParts;
    Vector2[] cells=new Vector2[(Columns+1)*(Rows+1)],uv=new Vector2[(Columns+1)*(Rows+1)];
    Vector3[] vertices=new Vector3[(Columns+1)*(Rows+1)];
    Color[] colors=new Color[(Columns+1)*(Rows+1)];
    public Vector3 LeadingTip {get;private set;}
    public Bounds WorldBounds=>view!=null?view.bounds:default;
    public Renderer View=>view;
    public int SheetFrame {get;private set;}
    public static BossSlashSweepVisual Draw(SpriteRenderer owner,SpriteRenderer blade,
        Plane plane,float facing,float opacity=1,float? progress=null,float overlap=0,SweepPose? pose=null,float? sweepDegrees=null,float? reveal=null,bool alignSourceHead=false,bool? horizontalSheet=null,bool nativeSilhouette=true,Vector3? limitingTip=null,bool fitStingHead=false,float horizontalDepth=1,float horizontalForward=0,MobEffects.Effect sheetOverride=null,bool constrainToBlade=true,float bandThickness=1)
    {
        if(owner==null || owner.sprite==null || blade==null || blade.sprite==null)return null;
        var visual=owner.GetComponent<BossSlashSweepVisual>()??owner.gameObject.AddComponent<BossSlashSweepVisual>();
        visual.Render(owner,blade,plane,facing,opacity,progress,overlap,pose,sweepDegrees,reveal,alignSourceHead,horizontalSheet,nativeSilhouette,limitingTip,fitStingHead,horizontalDepth,horizontalForward,sheetOverride,constrainToBlade,bandThickness);return visual;
    }
    void Render(SpriteRenderer target,SpriteRenderer blade,Plane plane,float facing,float opacity,float? progress,float overlap,SweepPose? pose,float? sweepDegrees,float? reveal,bool alignSourceHead,bool? horizontalSheet,bool nativeSilhouette,Vector3? limitingTip,bool fitStingHead,float horizontalDepth,float horizontalForward,MobEffects.Effect sheetOverride,bool constrainToBlade,float bandThickness)
    {
        owner=target;rendering=true;
        var settings=MainBoss1SlashComparison.Settings;
        var sheet=settings!=null?((horizontalSheet??(plane==Plane.Horizontal))?settings.horizontalSlash:settings.verticalSlash):null;
        if((horizontalSheet==false || plane==Plane.Spin) && settings!=null && settings.rotationVerticalSlash.sheet!=null)sheet=settings.rotationVerticalSlash;
        if(sheetOverride!=null && sheetOverride.sheet!=null)sheet=sheetOverride;
        Texture2D texture=sheet!=null?sheet.sheet:null;if(texture==null)return;
        if(mesh==null)Build(texture);
        owner.forceRenderingOff=true;view.enabled=owner.enabled && owner.gameObject.activeInHierarchy;SortBehindCharacter(blade);
        Vector3 grip=blade.transform.position,delta=BossWeaponSlashAttachment.WorldTip(blade)-grip;
        float sign=facing<0?-1:1,aspect=plane==Plane.Horizontal?.28f:1;
        if(plane==Plane.Horizontal && !pose.HasValue)aspect=Mathf.Max(aspect,Mathf.Abs(delta.y)/Mathf.Max(.001f,delta.magnitude));
        Vector2 projected=new Vector2(delta.x*sign,delta.y/aspect);
        float radius=projected.magnitude,end=Mathf.Atan2(projected.y,projected.x)*Mathf.Rad2Deg,start;
        if(pose.HasValue){var authored=pose.Value;grip=authored.center;radius=authored.radius;aspect=authored.aspect;start=authored.start;end=authored.end;}
        else{
            float span=sweepDegrees??(plane==Plane.Down?-165:plane==Plane.Up?150:160);
            if(progress.HasValue){if(!sweepDegrees.HasValue)span*=Mathf.Clamp01(progress.Value*3);opacity*=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.65f,1,progress.Value));}
            start=end-Mathf.Clamp(span,-240,240);
        }
        if(radius<.001f){view.enabled=false;return;}
        float inset=blade.transform.TransformVector(Vector3.up*blade.sprite.bounds.size.y).magnitude*Mathf.Clamp01(overlap);
        radius*=Mathf.Max(0,1-inset/Mathf.Max(.001f,delta.magnitude));
        // Keep the authored arc stationary; reveal only the part reached by the blade.
        // The sheet's own animation must never expose future angles or overshoot its reach.
        float visible=Mathf.Clamp01(reveal??1),radialLimit=float.PositiveInfinity;
        if(pose.HasValue && constrainToBlade){
            Vector3 tip=(limitingTip??BossWeaponSlashAttachment.WorldTip(blade))-grip;
            var bladeAxis=new Vector2(tip.x*sign,tip.y/Mathf.Max(.001f,aspect));
            float middle=(start+end)*.5f;
            float bladeAngle=middle+Mathf.DeltaAngle(middle,Mathf.Atan2(bladeAxis.y,bladeAxis.x)*Mathf.Rad2Deg);
            if(reveal.HasValue)visible=Mathf.Min(visible,Mathf.InverseLerp(start,end,bladeAngle));
            radialLimit=bladeAxis.magnitude;
        }
        float leadingAngle=Mathf.Lerp(start,end,visible)*Mathf.Deg2Rad;
        LeadingTip=grip+new Vector3(Mathf.Cos(leadingAngle)*sign,Mathf.Sin(leadingAngle)*aspect,0)*Mathf.Min(radius,radialLimit);
        if(plane==Plane.Horizontal && horizontalDepth<1)
        {
            float chord=Mathf.Lerp(Mathf.Sin(start*Mathf.Deg2Rad),Mathf.Sin(end*Mathf.Deg2Rad),visible);
            LeadingTip+=Vector3.up*(chord-Mathf.Sin(leadingAngle))*aspect*Mathf.Min(radius,radialLimit)*(1-Mathf.Clamp01(horizontalDepth));
        }
        if(plane==Plane.Horizontal)LeadingTip+=Vector3.right*sign*radius*horizontalForward*visible;
        var source=target.sprite;float sourceCount=Mathf.Max(1,source.texture.width/source.rect.width);
        float phase=progress??(sourceCount>1?source.rect.x/source.rect.width/(sourceCount-1):0);
        int count=Mathf.Max(1,sheet.columns);SheetFrame=Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(phase)*(count-1)+.0001f),0,count-1);
        var profile=SourceProfile.For(texture,count);
        if(progress.HasValue && pose.HasValue && !constrainToBlade)
            SheetFrame=Mathf.Clamp(Mathf.FloorToInt(Mathf.Lerp(profile.bodyStart,profile.tailStart-.001f,Mathf.Clamp01(phase))),0,count-1);
        float cellWidth=texture.width/(float)count,cellHeight=texture.height;
        // Sting is a linear sheet: map its width along the existing arc, not through
        // the polar sampling calibrated for slash_medium. Keep its alpha and flecks.
        bool linear=texture.name.Equals("sting",System.StringComparison.OrdinalIgnoreCase);
        // Retire the sheet once only small detached remnants remain after its full cut.
        // Keep the original attack frames/timing; do not stretch the tail back into a slash.
        if(SheetFrame>=profile.tailStart || profile.ink[SheetFrame]<profile.peakInk*.12f){rendering=false;view.enabled=false;return;}
        float sourceEnd=linear?0:(alignSourceHead || reveal.HasValue)?profile.heads[SheetFrame]:profile.end;
        Color color=owner.color;color.a*=Mathf.Clamp01(opacity);
        for(int i=0;i<cells.Length;i++){
            var v=cells[i];float angle=Mathf.Lerp(start,end,v.x*visible)*Mathf.Deg2Rad;
            float radial=linear?Mathf.Lerp(1.04f-.36f*Mathf.Max(.1f,bandThickness),1.04f,v.y):v.y*1.04f;
            // Resize the whole sheet uniformly instead of crushing its outer pixels against the blade tip.
            // At Sting's broad frame (3), its painted tip is (43,23) in the
            // 44x42 cell. Fit that ink tip, rather than the transparent cell edge.
            // Use one fixed calibration for every frame so the source keeps animating.
            float reachScale=linear && fitStingHead
                ? Mathf.Min(radius,radialLimit)*radial/Mathf.Lerp(.68f,1.04f,23f/41f)
                : nativeSilhouette?Mathf.Min(radius,radialLimit/1.04f)*radial:Mathf.Min(radius*radial,radialLimit);
            Vector3 point=grip+new Vector3(Mathf.Cos(angle)*sign,Mathf.Sin(angle)*aspect,0)*reachScale;
            if(linear && !fitStingHead)
            {
                // Leave a visible band below the blade without moving the sheet in front of its reach.
                point+=Vector3.down*radius*.07f;
                Vector3 offset=point-grip;
                var projectedOffset=new Vector2(offset.x,offset.y/Mathf.Max(.001f,aspect));
                float limit=Mathf.Min(radius,radialLimit);
                if(projectedOffset.magnitude>limit)point=grip+offset*(limit/projectedOffset.magnitude);
            }
            if(plane==Plane.Horizontal && horizontalDepth<1)
            {
                // Flatten only the bow relative to the line between its endpoints.
                // Keep X reach, the painted tip, and each cross-section's thickness.
                float arcReach=Mathf.Min(radius,radialLimit);
                float arcY=Mathf.Sin(angle)*aspect*arcReach;
                float chordY=Mathf.Lerp(Mathf.Sin(start*Mathf.Deg2Rad),Mathf.Sin(end*Mathf.Deg2Rad),v.x*visible)*aspect*arcReach;
                point.y+=(chordY-arcY)*(1-Mathf.Clamp01(horizontalDepth));
            }
            // A small finish-only reach adjustment: keep start, height and bow unchanged.
            if(plane==Plane.Horizontal)point.x+=sign*radius*horizontalForward*v.x*visible;
            vertices[i]=transform.InverseTransformPoint(point);colors[i]=color;
            if(linear){uv[i]=new Vector2((SheetFrame*cellWidth+.5f+v.x*(cellWidth-1))/texture.width,(.5f+v.y*(cellHeight-1))/texture.height);continue;}
            float sourceAngle=Mathf.Lerp(profile.start,sourceEnd,v.x);
            float reach=(nativeSilhouette?Mathf.Lerp(profile.Radius(sourceAngle),profile.referenceRadius,.65f):profile.Radius(sourceAngle))*radial;
            Vector2 sourcePoint=profile.center+new Vector2(Mathf.Cos(sourceAngle),Mathf.Sin(sourceAngle))*reach;
            uv[i]=new Vector2((SheetFrame*cellWidth+sourcePoint.x)/texture.width,sourcePoint.y/texture.height);
        }
        material.mainTexture=texture;material.SetVector("_CellRect",new Vector4(SheetFrame/(float)count,0,1f/count,1));
        mesh.vertices=vertices;mesh.colors=colors;mesh.uv=uv;mesh.RecalculateBounds();
    }
    // Read the original ink envelope once. A polar UV grid retains the existing
    // world arc; changing the source cell never drags or rotates that geometry.
    sealed class SourceProfile
    {
        static readonly System.Collections.Generic.Dictionary<Texture2D,SourceProfile> cache=new System.Collections.Generic.Dictionary<Texture2D,SourceProfile>();
        public Vector2 center;public float start,end,referenceRadius,nativeAngle;public float[] heads,outer;public int tailStart,peakInk,bodyStart;public int[] ink;
        public float Radius(float angle){float f=Mathf.InverseLerp(start,end,angle)*(outer.Length-1);int a=Mathf.FloorToInt(f);return Mathf.Lerp(outer[a],outer[Mathf.Min(a+1,outer.Length-1)],f-a);}
        public static SourceProfile For(Texture2D texture,int count)
        {
            if(cache.TryGetValue(texture,out var found))return found;
            int width=texture.width/count,height=texture.height;
            var old=RenderTexture.active;var rt=RenderTexture.GetTemporary(texture.width,height,0,RenderTextureFormat.ARGB32);
            var read=new Texture2D(texture.width,height,TextureFormat.RGBA32,false);Color32[] pixels;
            try{Graphics.Blit(texture,rt);RenderTexture.active=rt;read.ReadPixels(new Rect(0,0,texture.width,height),0,0);read.Apply();pixels=read.GetPixels32();}
            finally{RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);if(Application.isPlaying)Destroy(read);else DestroyImmediate(read);}
            var p=new SourceProfile{center=new Vector2(width*(20.5f/55),height*(34.5f/79)),start=10,end=-10,heads=new float[count],outer=new float[129]};
            var samples=new System.Collections.Generic.List<Vector2>();var ink=new int[count];
            for(int frame=0;frame<count;frame++){
                p.heads[frame]=-10;
                for(int y=0;y<height;y++)for(int x=0;x<width;x++){
                    if(pixels[y*texture.width+frame*width+x].a<32)continue;
                    ink[frame]++;
                    Vector2 d=new Vector2(x+.5f,y+.5f)-p.center;float r=d.magnitude,angle=Mathf.Atan2(d.y,d.x);
                    if(r<width*.15f)continue;
                    p.start=Mathf.Min(p.start,angle);p.end=Mathf.Max(p.end,angle);p.heads[frame]=Mathf.Max(p.heads[frame],angle);samples.Add(new Vector2(angle,r));
                }
            }
            int peak=0;for(int frame=1;frame<count;frame++)if(ink[frame]>ink[peak])peak=frame;
            p.ink=ink;p.peakInk=ink[peak];p.tailStart=count;
            for(int frame=peak+1;frame<count;frame++)if(ink[frame]<ink[peak]*(texture.name=="sting"?.30f:.55f)){p.tailStart=frame;break;}
            p.bodyStart=0;while(p.bodyStart<peak && ink[p.bodyStart]<ink[peak]*.25f)p.bodyStart++;
            // Use the core frames' ink direction, not min/max angles polluted by tail flecks.
            float InkAngle(int frame){Vector2 sum=Vector2.zero;for(int y=0;y<height;y++)for(int x=0;x<width;x++){if(pixels[y*texture.width+frame*width+x].a>=32)sum+=new Vector2(x+.5f,y+.5f)-p.center;}return Mathf.Atan2(sum.y,sum.x)*Mathf.Rad2Deg;}
            float firstAngle=InkAngle(p.bodyStart),lastAngle=InkAngle(Mathf.Max(p.bodyStart,p.tailStart-1));
            p.nativeAngle=firstAngle+Mathf.DeltaAngle(firstAngle,lastAngle)*.5f;
            for(int i=0;i<p.outer.Length;i++){
                float angle=Mathf.Lerp(p.start,p.end,i/(float)(p.outer.Length-1)),nearest=100,radius=width*.5f;
                foreach(var v in samples){float distance=Mathf.Abs(v.x-angle);if(distance<nearest){nearest=distance;radius=v.y;}}
                foreach(var v in samples)if(Mathf.Abs(v.x-angle)<Mathf.Max(.045f,nearest+.001f))radius=Mathf.Max(radius,v.y);
                p.outer[i]=radius+.35f;
            }
            var envelope=(float[])p.outer.Clone();System.Array.Sort(envelope);p.referenceRadius=envelope[Mathf.FloorToInt((envelope.Length-1)*.85f)];
            cache.Add(texture,p);return p;
        }
    }
    Sprite[] originals;Texture2D originalTexture;
    public static void DrawOriginal(SpriteRenderer sr,SpriteRenderer blade,Plane plane,float facing,SweepPose pose,float phase,MobEffects.Effect sheetOverride)
    {
        var settings=MainBoss1SlashComparison.Settings;var sheet=sheetOverride?.sheet!=null?sheetOverride:settings.verticalSlash;
        var texture=sheet.sheet;int count=sheet.columns;var p=SourceProfile.For(texture,count);
        var v=sr.GetComponent<BossSlashSweepVisual>()??sr.gameObject.AddComponent<BossSlashSweepVisual>();
        if(v.originalTexture!=texture){if(v.originals!=null)foreach(var old in v.originals)if(old!=null){if(Application.isPlaying)Destroy(old);else DestroyImmediate(old);}v.originalTexture=texture;v.originals=new Sprite[count];float cw=texture.width/(float)count;for(int i=0;i<count;i++)v.originals[i]=Sprite.Create(texture,new Rect(i*cw,0,cw,texture.height),new Vector2(.5f,.5f),64);}
        Hide(sr);sr.enabled=true;v.owner=sr;v.SheetFrame=Mathf.Clamp(Mathf.FloorToInt(Mathf.Lerp(p.bodyStart,p.tailStart-.001f,Mathf.Clamp01(phase))),0,count-1);sr.sprite=v.originals[v.SheetFrame];
        float scale=pose.radius/Mathf.Max(.001f,p.referenceRadius/64);bool flipY=plane==Plane.Down;float rotation=(pose.start+pose.end)*.5f-(flipY?-1:1)*p.nativeAngle;
        var offset=(new Vector2(texture.width/(float)count*.5f,texture.height*.5f)-p.center)*(scale/64);
        var q=Quaternion.Euler(0,0,rotation*facing);var center=q*new Vector3(offset.x*facing,offset.y*(flipY?-1:1),0);
        sr.transform.SetPositionAndRotation(pose.center+center,q);sr.transform.localScale=Vector3.one*scale;sr.flipX=facing<0;sr.flipY=flipY;
        sr.sortingLayerID=blade.sortingLayerID;sr.sortingOrder=blade.sortingOrder-1;
    }
    void Build(Texture2D texture)
    {
        var child=new GameObject("Animated pixel slash"){hideFlags=HideFlags.DontSave};child.transform.SetParent(transform,false);
        mesh=new Mesh{name="Native slash sheet on authored sweep",hideFlags=HideFlags.DontSave};mesh.MarkDynamic();
        child.AddComponent<MeshFilter>().sharedMesh=mesh;view=child.AddComponent<MeshRenderer>();
        material=new Material(Shader.Find("KO/BossPixelSlash")){mainTexture=texture,hideFlags=HideFlags.DontSave};view.sharedMaterial=material;
        int i=0;for(int y=0;y<=Rows;y++)for(int x=0;x<=Columns;x++)cells[i++]=new Vector2(x/(float)Columns,y/(float)Rows);
        mesh.vertices=vertices;mesh.colors=colors;mesh.uv=uv;
        var triangles=new int[Columns*Rows*6];int k=0;
        for(int y=0;y<Rows;y++)for(int x=0;x<Columns;x++){int a=y*(Columns+1)+x;triangles[k++]=a;triangles[k++]=a+Columns+1;triangles[k++]=a+1;triangles[k++]=a+1;triangles[k++]=a+Columns+1;triangles[k++]=a+Columns+2;}
        mesh.triangles=triangles;
    }
    public void SetFrontArc(SpriteRenderer blade,float splitY)
    {
        if(view==null || mesh==null || !rendering)return;
        if(frontView==null){var go=new GameObject("Front half of orbit"){hideFlags=HideFlags.DontSave};go.transform.SetParent(view.transform,false);frontMesh=new Mesh{name="Front orbit slice"};go.AddComponent<MeshFilter>().sharedMesh=frontMesh;frontView=go.AddComponent<MeshRenderer>();frontView.sharedMaterial=material;}
        frontTriangles.Clear();var tris=mesh.triangles;
        for(int i=0;i<tris.Length;i+=3){float y=(view.transform.TransformPoint(vertices[tris[i]]).y+view.transform.TransformPoint(vertices[tris[i+1]]).y+view.transform.TransformPoint(vertices[tris[i+2]]).y)/3;if(y>=splitY)continue;frontTriangles.Add(tris[i]);frontTriangles.Add(tris[i+1]);frontTriangles.Add(tris[i+2]);}
        frontMesh.Clear();frontMesh.vertices=vertices;frontMesh.uv=uv;frontMesh.colors=colors;frontMesh.SetTriangles(frontTriangles,0);frontMesh.RecalculateBounds();
        int layer=blade.sortingLayerID,order=blade.sortingOrder+1;
        foreach(var part in characterParts){if(part==null || !part.enabled || part.sprite==null)continue;int a=SortingLayer.GetLayerValueFromID(part.sortingLayerID),v=SortingLayer.GetLayerValueFromID(layer);if(a>v){layer=part.sortingLayerID;order=part.sortingOrder+1;}else if(a==v)order=Mathf.Max(order,part.sortingOrder+1);}
        frontView.sortingLayerID=layer;frontView.sortingOrder=order;frontRendering=true;frontView.enabled=true;
    }
    void SortBehindCharacter(SpriteRenderer blade)
    {
        int layer=blade.sortingLayerID,order=blade.sortingOrder-1;var animator=blade.GetComponentInParent<Animator>();
        if(animator!=character || characterParts==null){character=animator;characterParts=animator!=null?animator.GetComponentsInChildren<SpriteRenderer>():new SpriteRenderer[0];}
        foreach(var part in characterParts){if(part==null || !part.enabled || part.sprite==null)continue;int value=SortingLayer.GetLayerValueFromID(part.sortingLayerID),current=SortingLayer.GetLayerValueFromID(layer);if(value<current){layer=part.sortingLayerID;order=part.sortingOrder-1;}else if(value==current)order=Mathf.Min(order,part.sortingOrder-1);}
        view.sortingLayerID=layer;view.sortingOrder=order;
    }
    public static void Hide(SpriteRenderer renderer,bool releaseAnchor=false)
    {
        if(renderer==null)return;if(releaseAnchor)BossSlashSweepAnchor.Reset(renderer);renderer.forceRenderingOff=false;
        var visual=renderer.GetComponent<BossSlashSweepVisual>();if(visual==null)return;visual.rendering=false;visual.frontRendering=false;if(visual.frontView!=null)visual.frontView.enabled=false;if(visual.view!=null)visual.view.enabled=false;
    }
    void LateUpdate(){if(view!=null && owner!=null)view.enabled=rendering && owner.enabled && owner.sprite!=null;if(frontView!=null)frontView.enabled=frontRendering && rendering && owner!=null && owner.enabled;}
    void OnDisable(){if(view!=null)view.enabled=false;if(frontView!=null)frontView.enabled=false;}
    void OnDestroy(){if(frontMesh!=null){if(Application.isPlaying)Destroy(frontMesh);else DestroyImmediate(frontMesh);}if(originals!=null)foreach(var s in originals)if(s!=null){if(Application.isPlaying)Destroy(s);else DestroyImmediate(s);}if(owner!=null)owner.forceRenderingOff=false;if(Application.isPlaying){if(mesh!=null)Destroy(mesh);if(material!=null)Destroy(material);}else{if(mesh!=null)DestroyImmediate(mesh);if(material!=null)DestroyImmediate(material);}}
}
