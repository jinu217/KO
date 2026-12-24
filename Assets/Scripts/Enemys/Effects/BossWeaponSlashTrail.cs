using System;
using UnityEngine;

// Legacy clip-window driver for one continuous sweep. No sampled pose echoes.
// Both preview and gameplay use the same authored attack windows.
[ExecuteAlways, DefaultExecutionOrder(1200)]
public sealed class BossWeaponSlashTrail : MonoBehaviour
{
    [Serializable] public class Track
    {
        public AnimationClip clip;
        public Vector3[] centers, tips;
        public Vector2[] windows;
        public bool reviewedWindows;
    }
    public BossEffects source;
    public Animator animator;
    public Transform weapon;
    public Track[] tracks = Array.Empty<Track>();
    Sprite[] frames;
    readonly System.Collections.Generic.Dictionary<Track,float[]> travel=new System.Collections.Generic.Dictionary<Track,float[]>();
    public bool TrySweepDegrees(AnimationClip clip,float from,float to,float time,out float degrees)
    {
        degrees=0;var track=Array.Find(tracks,t=>t.clip==clip);
        if(track==null || track.centers==null || track.tips==null || track.centers.Length<2 || track.tips.Length!=track.centers.Length)return false;
        if(!travel.TryGetValue(track,out var angles))
        {
            angles=new float[track.centers.Length];float last=0;
            for(int i=0;i<angles.Length;i++)
            {
                Vector3 axis=track.tips[i]-track.centers[i];float a=Mathf.Atan2(axis.y,axis.x)*Mathf.Rad2Deg;
                angles[i]=i==0?a:angles[i-1]+Mathf.DeltaAngle(last,a);last=a;
            }
            travel[track]=angles;
        }
        degrees=Mathf.Clamp(TravelAt(angles,Mathf.Clamp(time,from,to))-TravelAt(angles,from),-240,240);
        return true;
    }
    static float TravelAt(float[] values,float time)
    {
        float frame=Mathf.Clamp(time*48,0,values.Length-1);int a=Mathf.FloorToInt(frame);
        return Mathf.Lerp(values[a],values[Mathf.Min(a+1,values.Length-1)],frame-a);
    }
    sealed class FixedPath
    {
        public BossSlashSweepVisual.SweepPose pose;
        public float from,to;
        public float[] reveal;
    }
    readonly System.Collections.Generic.Dictionary<(Track,float,float,BossSlashSweepVisual.Plane,Sprite),FixedPath> fixedPaths=
        new System.Collections.Generic.Dictionary<(Track,float,float,BossSlashSweepVisual.Plane,Sprite),FixedPath>();
    static Vector3 PointAt(Vector3[] values,float time)
    {
        float frame=Mathf.Clamp(time*48,0,values.Length-1);int a=Mathf.FloorToInt(frame);
        return Vector3.Lerp(values[a],values[Mathf.Min(a+1,values.Length-1)],frame-a);
    }
    public bool TryStationarySweep(AnimationClip clip,float from,float to,float time,BossSlashSweepVisual.Plane plane,
        out BossSlashSweepVisual.SweepPose pose,out float reveal)
    {
        pose=default;reveal=0;
        var track=Array.Find(tracks,t=>t.clip==clip);var blade=weapon!=null?weapon.GetComponent<SpriteRenderer>():null;
        if(track==null || blade==null || blade.sprite==null || track.centers==null || track.tips==null ||
            track.centers.Length<2 || track.centers.Length!=track.tips.Length || to<=from)return false;
        var key=(track,from,to,plane,blade.sprite);
        if(!fixedPaths.TryGetValue(key,out var path))
        {
            int count=Mathf.Max(2,Mathf.CeilToInt((to-from)*48)+1);
            var grips=new Vector3[count];var axes=new Vector3[count];var angles=new float[count];var radii=new float[count];
            Vector3 tipOffset=blade.transform.InverseTransformPoint(BossWeaponSlashAttachment.WorldTip(blade));
            Vector3 centerOffset=blade.sprite.bounds.center;
            if(blade.flipX)centerOffset.x=-centerOffset.x;if(blade.flipY)centerOffset.y=-centerOffset.y;
            float aspect=plane==BossSlashSweepVisual.Plane.Horizontal?.28f:1;
            for(int i=0;i<count;i++)
            {
                float t=Mathf.Lerp(from,to,i/(float)(count-1));
                // Stored tracks contain bounds centers and one transformed unit of +Y,
                // not grip/tip positions. Reconstruct reach from the source sprite.
                Vector3 center=PointAt(track.centers,t),up=PointAt(track.tips,t)-center;
                Vector3 right=new Vector3(up.y,-up.x,0);
                grips[i]=center-up*centerOffset.y-right*centerOffset.x;
                axes[i]=up*tipOffset.y+right*tipOffset.x;
                if(plane==BossSlashSweepVisual.Plane.Horizontal)
                    aspect=Mathf.Max(aspect,Mathf.Abs(axes[i].y)/Mathf.Max(.001f,axes[i].magnitude));
            }
            Vector3 pathCenter=plane==BossSlashSweepVisual.Plane.Spin?grips[0]:Vector3.Lerp(grips[0],grips[count-1],.5f);
            // Front-facing vertical strikes must travel through the front hemisphere.
            // Use the absolute blade envelope so arm movement contributes to reach.
            if(plane!=BossSlashSweepVisual.Plane.Spin)for(int i=0;i<count;i++)axes[i]=grips[i]+axes[i]-pathCenter;
            float last=0,peak=0;int peakIndex=count-1;
            for(int i=0;i<count;i++)
            {
                var axis=new Vector2(axes[i].x,axes[i].y/aspect);radii[i]=axis.magnitude;
                float angle=Mathf.Atan2(axis.y,axis.x)*Mathf.Rad2Deg;
                angles[i]=i==0?angle:angles[i-1]+Mathf.DeltaAngle(last,angle);last=angle;
                float travel=angles[i]-angles[0];
                if(Mathf.Abs(travel)>Mathf.Abs(peak)){peak=travel;peakIndex=i;}
            }
            float limit=plane==BossSlashSweepVisual.Plane.Spin?360:240;
            float start=angles[0],span=Mathf.Clamp(peak,-limit,limit);
            if(plane==BossSlashSweepVisual.Plane.Down || plane==BossSlashSweepVisual.Plane.Up)
            {
                // The authored attack direction wins over Euler wrapping and recovery.
                float end=angles[count-1];
                if(plane==BossSlashSweepVisual.Plane.Down){while(start<30)start+=360;start=Mathf.Clamp(start,55,140);while(end>start)end-=360;end=Mathf.Clamp(end,-100,25);}
                else {start=Mathf.Clamp(start,-140,-25);while(end<start)end+=360;end=Mathf.Clamp(end,35,140);}
                span=end-start;peakIndex=count-1;
            }
            bool inferred=Mathf.Abs(span)<25;
            if(inferred){span=plane==BossSlashSweepVisual.Plane.Down?-165:plane==BossSlashSweepVisual.Plane.Up?150:160;start-=span;}
            var reach=new float[Mathf.Max(1,peakIndex+1)];Array.Copy(radii,reach,reach.Length);Array.Sort(reach);
            float radius=reach[Mathf.Clamp(Mathf.FloorToInt((reach.Length-1)*.75f),0,reach.Length-1)];
            var growth=new float[count];float furthest=0;
            for(int i=0;i<count;i++)
            {
                float middle=start+span*.5f;
                float angle=middle+Mathf.DeltaAngle(middle,angles[i]);
                furthest=inferred?i/(float)(count-1):
                    Mathf.Max(furthest,Mathf.Clamp01((angle-start)/span));
                growth[i]=furthest;
            }
            path=new FixedPath{from=from,to=to,reveal=growth,pose=new BossSlashSweepVisual.SweepPose{
                center=pathCenter,radius=Mathf.Max(.01f,radius),aspect=aspect,start=start,end=start+span}};
            fixedPaths.Add(key,path);
        }
        pose=path.pose;float sx=Mathf.Max(.001f,Mathf.Abs(transform.lossyScale.x));
        var authoredCue=CutCue(clip,new Vector2(from,to));
        if(authoredCue!=null){
            if(authoredCue.customSweep){pose.start=authoredCue.sweepStart;pose.end=authoredCue.sweepEnd;}
            if(authoredCue.sweepAspect>0)pose.aspect=authoredCue.sweepAspect;
            pose.radius*=authoredCue.sweepScale>0?authoredCue.sweepScale:1;
            if(authoredCue.sweepBodyCenter){var torso=GetComponent<BossClipEffects>().body;pose.center=transform.InverseTransformPoint(BossEffects.VisibleBounds(torso.GetComponent<SpriteRenderer>()).center);}
            pose.center+=(Vector3)authoredCue.sweepOffset;
        }
        bool horizontalOrbit=source!=null && source.stage==4 && !source.mainBoss && clip.name=="MidBoss4_Skill1" && from<1.1f;
        if(horizontalOrbit)
        {
            var torso=GetComponent<BossClipEffects>().body;
            pose.center=transform.InverseTransformPoint(torso.position)+Vector3.up*.4f;
            pose.aspect=authoredCue!=null&&authoredCue.sweepAspect>0?authoredCue.sweepAspect:.18f;pose.start=0;pose.end=360;
        }
        pose.center=transform.TransformPoint(pose.center);pose.radius*=sx;pose.aspect*=Mathf.Abs(transform.lossyScale.y)/sx;
        float sample=Mathf.InverseLerp(path.from,path.to,time)*(path.reveal.Length-1);int a=Mathf.FloorToInt(sample);
        reveal=Mathf.Lerp(path.reveal[a],path.reveal[Mathf.Min(a+1,path.reveal.Length-1)],sample-a);
        if(horizontalOrbit || authoredCue!=null && authoredCue.customSweep)reveal=Mathf.InverseLerp(from,to,time);
        return true;
    }

    static readonly Vector2[] main2Attack={new Vector2(14/12f,20/12f)},main2Skill1={new Vector2(6/12f,9/12f),new Vector2(20/12f,23/12f)},main2Skill2={new Vector2(13/12f,17/12f),new Vector2(21/12f,24/12f)},main2Skill3={new Vector2(12/12f,19/12f)};
    static readonly Vector2[] main3Attack={new Vector2(.15f,.70f),new Vector2(47/48f,53/48f)};
    public Vector2[] AttackWindows(AnimationClip clip)
    {
        var reviewed=Array.Find(tracks,t=>t.clip==clip && t.reviewedWindows);
        if(reviewed!=null)return reviewed.windows;
        if(source!=null && source.mainBoss && source.stage==3 && clip.name=="MainBoss3_Attack")return main3Attack;
        if(source!=null && source.mainBoss && source.stage==2)
        {
            switch(clip.name)
            {
                case "MainBoss2_Attack": return main2Attack;
                case "MainBoss2_Skill1": return main2Skill1;
                case "MainBoss2_Skill2": return main2Skill2;
                case "MainBoss2_Skill3": return main2Skill3;
            }
        }
        return null;
    }
    public BossSlashSweepVisual.Plane AttackPlane(AnimationClip clip,Vector2 window)
    {
        var reviewedCue=CutCue(clip,window);
        if(reviewedCue!=null && reviewedCue.overridePlane)return reviewedCue.plane;
        if(source!=null && source.mainBoss && source.stage==3 && clip.name=="MainBoss3_Attack")
            return window.x<.8f?BossSlashSweepVisual.Plane.Spin:BossSlashSweepVisual.Plane.Down;
        if(source!=null && source.stage==5 && source.mainBoss && clip.name.Contains("skill3_Follow"))return BossSlashSweepVisual.Plane.Spin;
        if(source!=null && source.stage==2 && source.mainBoss && AttackWindows(clip)!=null)
            return clip.name=="MainBoss2_Attack" || clip.name=="MainBoss2_Skill2" && window.x<1.5f ? BossSlashSweepVisual.Plane.Up:BossSlashSweepVisual.Plane.Down;
        var cue=CutCue(clip,window);
        if(cue==null)return BossSlashSweepVisual.Plane.Down;
        return cue.style==BossClipEffects.Style.Up?BossSlashSweepVisual.Plane.Up:cue.style==BossClipEffects.Style.Spin?
            (BossClipEffects.IsHorizontalCut(source,clip,cue)?BossSlashSweepVisual.Plane.Horizontal:BossSlashSweepVisual.Plane.Spin):BossSlashSweepVisual.Plane.Down;
    }
    BossClipEffects.Cue CutCue(AnimationClip clip,Vector2 window)
    {
        var track=GetComponent<BossClipEffects>()?.Find(clip);if(track==null)return null;
        BossClipEffects.Cue closest=null;float distance=float.PositiveInfinity;
        foreach(var cue in track.cues)
        {
            if(cue.style!=BossClipEffects.Style.Spin && cue.style!=BossClipEffects.Style.Down && cue.style!=BossClipEffects.Style.Up)continue;
            if(cue.time<window.x-.08f || cue.time>window.y+.25f)continue;
            float d=cue.time>=window.x-.001f && cue.time<=window.y+.001f ? Mathf.Abs(cue.time-window.x)*.01f : 1+Mathf.Min(Mathf.Abs(cue.time-window.x),Mathf.Abs(cue.time-window.y));if(d<distance){distance=d;closest=cue;}
        }
        return closest;
    }
    // Rotation alone also detects windup/recovery. Require an authored cutting cue,
    // and limit its lead-in to the final three 12-fps action frames.
    public bool TryAttackWindow(AnimationClip clip,Vector2 rotation,out Vector2 attack)
    {
        var authored=AttackWindows(clip);if(authored!=null){attack=rotation;return true;}
        attack=default;var driver=GetComponent<BossClipEffects>();var track=driver!=null?driver.Find(clip):null;
        if(track==null)return false;
        // This is an authored damaging flight spin, not a rotation-detected windup.
        if(source!=null && source.mainBoss && source.stage==5 && clip.name.Contains("skill3_Follow"))
        {attack=rotation;return true;}
        float first=float.PositiveInfinity,last=float.NegativeInfinity;
        foreach(var cue in track.cues)
        {
            bool cut=cue.style==BossClipEffects.Style.Down || cue.style==BossClipEffects.Style.Up || cue.style==BossClipEffects.Style.Spin;
            // Heavy landing dust records contact for legacy slam clips with stale cue times.
            bool landing=cue.style==BossClipEffects.Style.Sand && cue.groundContact;
            if(!cut && !landing)continue;
            float onset=cue.time;
            bool sustained=cue.style==BossClipEffects.Style.Spin && cue.duration>.35f;
            float end=sustained?onset+cue.duration:onset+.08f;
            if(onset>rotation.y+.08f || end<rotation.x)continue;
            first=Mathf.Min(first,Mathf.Max(rotation.x,onset-.25f));
            last=Mathf.Max(last,Mathf.Min(rotation.y,sustained?end:Mathf.Max(onset+.08f,rotation.x)));
        }
        // MidBoss1's second combo cut uses a sand-only cue; its damage timing is
        // still authored in comboTimings, so keep that actual downswing.
        if(source!=null && source.stage==1 && !source.mainBoss)
            for(int i=0;i<16 && source.TryMotionImpact(clip,i,out float impact);i++)
                if(impact>=rotation.x-.08f && impact<=rotation.y+.08f)
                {first=Mathf.Min(first,Mathf.Max(rotation.x,impact-.25f));last=Mathf.Max(last,Mathf.Min(rotation.y,impact+.08f));}
        if(last<=first)return false;
        attack=new Vector2(first,last);return true;
    }
    // Geometry remains the approved fixed path. Choose the sheet from the authored
    // cutting cue, since legacy rotation tracks also use a horizontal projection for slams.
    readonly SpriteRenderer[] echoes = new SpriteRenderer[4];
    readonly System.Collections.Generic.Dictionary<Texture2D,Sprite[]> nativeFrames=new System.Collections.Generic.Dictionary<Texture2D,Sprite[]>();
    public bool Covers(AnimationClip clip, float time)
    {
        if (MainBoss1SlashComparison.UseOriginal(source)) return false;
        foreach(var track in tracks)if(track.clip==clip)
            foreach(var raw in AttackWindows(clip)??track.windows)if(TryAttackWindow(clip,raw,out var window) && time>=window.x && time<=window.y)return true;
        return false;
    }
    // A sheet started just before a rotation would otherwise overlap its first echoes.
    public bool CoversImpact(AnimationClip clip, float time)
    {
        if (MainBoss1SlashComparison.UseOriginal(source)) return false;
        if(AttackWindows(clip)!=null)return true;
        foreach(var track in tracks)if(track.clip==clip)
            foreach(var raw in AttackWindows(clip)??track.windows)if(TryAttackWindow(clip,raw,out var window) && time<=window.y && time+.16f>=window.x)return true;
        return false;
    }
    void LateUpdate()
    {
        if(!Application.isPlaying)
        {
#if UNITY_EDITOR
            if(!UnityEditor.AnimationMode.InAnimationMode())Clear();
#endif
            return;
        }
        if(animator==null || !animator.isActiveAndEnabled){Clear();return;}
        var clips=animator.GetCurrentAnimatorClipInfo(0);
        if(clips.Length==0){Clear();return;}
        Sample(clips[0].clip,animator.GetCurrentAnimatorStateInfo(0).normalizedTime*clips[0].clip.length);
    }
    public void Sample(AnimationClip clip,float time)
    {
        Clear(false);
        if (MainBoss1SlashComparison.UseOriginal(source)) {Clear();return;}
        if(source==null || weapon==null || source.GetComponent<Stage5_MainBoss>()?.OrbitSwordActive==true){Clear();return;}
        Track track=Array.Find(tracks,t=>t.clip==clip);
        if(track==null || !Covers(clip,time)){Clear();return;}
        // Editor domain reload can restore a null sprite cache as an empty array.
        if(frames==null || frames.Length==0)BuildFrames();
        if(frames==null || frames.Length==0){Clear();return;}
        var blade=weapon.GetComponent<SpriteRenderer>();
        if(blade==null || blade.sprite==null || track.centers.Length==0 || track.tips.Length!=track.centers.Length){Clear();return;}
        Vector2 window=default;int windowIndex=-1;
        var windows=AttackWindows(clip)??track.windows;
        for(int i=0;i<windows.Length;i++)
            if(TryAttackWindow(clip,windows[i],out var candidate) && time>=candidate.x && time<=candidate.y)
            {window=candidate;windowIndex=i;break;}
        if(windowIndex<0 || source.UsesHeavyWeapon() && AttackPlane(clip,window)==BossSlashSweepVisual.Plane.Down){Clear();return;}
        if(echoes[0]==null)
        {
            var go=new GameObject("Weapon Slash Arc"){hideFlags=HideFlags.HideAndDontSave};
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,gameObject.scene);
            echoes[0]=go.AddComponent<SpriteRenderer>();
        }
        var sr=echoes[0];sr.enabled=true;
        float visualDuration=window.y-window.x;
        float visualAge=time-window.x;
        if(visualAge>=visualDuration){Clear();return;}
        float phase=Mathf.Clamp01(visualAge/Mathf.Max(.001f,visualDuration));
        var cue=CutCue(clip,window);
        // Complete the substantial source cells over the authored strike window.
        // Do not spend the last half of the swing on invisible detached tail cells.
        bool reviewed=track.reviewedWindows;
        int frameCount=reviewed?Mathf.Min(6,frames.Length):frames.Length;
        sr.sprite=frames[Mathf.Min(frames.Length-1,Mathf.FloorToInt(phase*frameCount))];
        sr.transform.position=transform.position;sr.transform.rotation=Quaternion.identity;sr.transform.localScale=Vector3.one;
        float fade=Mathf.Clamp01((visualDuration-visualAge)/Mathf.Min(.035f,visualDuration*.18f));sr.color=new Color(1,1,1,fade);
        var plane=AttackPlane(clip,window);
        if(cue!=null && cue.pairedSheet && cue.sheetOverride?.sheet!=null){NativePair(sr,blade,cue,phase);return;}
        BossSlashSweepVisual.SweepPose? pose=null;float reveal=Mathf.Clamp01(phase*3);
        if(TryStationarySweep(clip,window.x,window.y,time,plane,out var fixedPose,out float growth)){pose=fixedPose;reveal=growth;}
        if(cue!=null && cue.loop)reveal=1;
        if(cue!=null && cue.nativeSheet && pose.HasValue){BossSlashSweepVisual.DrawOriginal(sr,blade,plane,Mathf.Sign(animator.transform.TransformVector(Vector3.right).x),pose.Value,phase,cue.sheetOverride);return;}
        BossSlashSweepAnchor.Apply(sr,blade,plane,track,windowIndex,time-window.x,reveal,pose,nativeSilhouette:!reviewed && clip.name!="MainBoss5_Attack" && clip.name!="MainBoss2_Attack",sheetOverride:cue?.sheetOverride,sheetProgress:phase,bandThickness:cue!=null&&cue.sweepThickness>0?cue.sweepThickness:1);
        if(cue!=null && cue.frontArc && pose.HasValue)sr.GetComponent<BossSlashSweepVisual>()?.SetFrontArc(blade,pose.Value.center.y);
    }

    void NativePair(SpriteRenderer first,SpriteRenderer blade,BossClipEffects.Cue cue,float phase)
    {
        var e=cue.sheetOverride;if(!nativeFrames.TryGetValue(e.sheet,out var cells)){
            cells=new Sprite[e.columns];float w=e.sheet.width/(float)e.columns;
            for(int i=0;i<cells.Length;i++)cells[i]=Sprite.Create(e.sheet,new Rect(i*w,0,w,e.sheet.height),new Vector2(.5f,.5f),source.pixelsPerUnit);
            nativeFrames.Add(e.sheet,cells);
        }
        float radius=Vector3.Distance(blade.transform.position,BossWeaponSlashAttachment.WorldTip(blade));
        for(int i=0;i<(cue.fourSheets?4:2);i++){
            if(echoes[i]==null){var g=new GameObject("Native hand slash"){hideFlags=HideFlags.HideAndDontSave};UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(g,gameObject.scene);echoes[i]=g.AddComponent<SpriteRenderer>();}
            var sr=echoes[i];BossSlashSweepVisual.Hide(sr);sr.enabled=true;sr.forceRenderingOff=false;
            sr.sprite=cells[Mathf.Clamp(Mathf.FloorToInt(Mathf.Lerp(1,11.99f,phase)),0,cells.Length-1)];
            float scale=radius*.90f/Mathf.Max(.001f,sr.sprite.rect.height/sr.sprite.pixelsPerUnit);
            sr.transform.SetPositionAndRotation(blade.transform.position+(i<2?Vector3.up*(i==0?1:-1):Vector3.right*(i==2?1:-1))*radius*.46f,Quaternion.Euler(0,0,i==0?0:i==1?180:i==2?-90:90));sr.transform.localScale=Vector3.one*scale;
            sr.flipX=false;sr.flipY=false;sr.color=Color.white;sr.sortingLayerID=blade.sortingLayerID;sr.sortingOrder=blade.sortingOrder-1;
        }
    }
    void BuildFrames()
    {
        var effect=source.attack;
        if(effect.frames!=null && effect.frames.Length>0){frames=effect.frames;return;}
        if(effect.sheet==null || effect.columns<=0)return;
        frames=new Sprite[effect.columns];int width=effect.sheet.width/effect.columns;
        for(int i=0;i<frames.Length;i++)frames[i]=Sprite.Create(effect.sheet,new Rect(i*width,0,width,effect.sheet.height),new Vector2(.5f,.5f),source.pixelsPerUnit);
    }
#if UNITY_EDITOR
    // Explicit ownership: hidden preview objects need not appear among scene roots.
    public System.Collections.Generic.IEnumerable<Transform> PreviewVisuals
    {
        get { foreach(var sr in echoes)if(sr!=null)yield return sr.transform; }
    }
#endif
    public void Clear(bool releaseAnchor=true){foreach(var sr in echoes)if(sr!=null){sr.enabled=false;BossSlashSweepVisual.Hide(sr,releaseAnchor);}}
    void OnDisable(){Clear();}
    void OnDestroy()
    {
        foreach(var cells in nativeFrames.Values)foreach(var cell in cells)if(cell!=null){if(Application.isPlaying)Destroy(cell);else DestroyImmediate(cell);}
        foreach(var sr in echoes)if(sr!=null){if(Application.isPlaying)Destroy(sr.gameObject);else DestroyImmediate(sr.gameObject);}
        if(frames!=null && source!=null && (source.attack.frames==null || source.attack.frames.Length==0))
            foreach(var sprite in frames)if(sprite!=null){if(Application.isPlaying)Destroy(sprite);else DestroyImmediate(sprite);}
    }
}
