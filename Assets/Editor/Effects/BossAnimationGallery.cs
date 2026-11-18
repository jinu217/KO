#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;


public sealed class BossAnimationGallery : EditorWindow
{
    public const string ScenePath="Assets/Scenes/Review/Boss_Animation_Gallery.unity";
    const string RootName="Boss Animation Gallery";
    sealed class Entry
    {
        public int stage;public bool main;public Transform actorRoot;public BossAnimationPreviewAssets.EffectsPreview effects;public Animator animator;public AnimationClip[] clips;public string[] names;
        public float orbitTime=-1;public Stage5OrbitSword orbit;public GameObject orbitTarget;public BossEffects orbitSource;
        public int index;public float time;public bool playing;public Vector3 displayScale;public Matrix4x4 fxMatrix;
        public float fxTime=float.NaN;public AnimationClip fxClip;public CombatFXScenePreview.GalleryFrame fxFrame;
        public AnimationClip Clip=>clips[index];
    }
    struct RestPose { public Transform target;public Vector3 position,scale;public Quaternion rotation; }
    readonly List<RestPose> restPoses=new List<RestPose>();
    readonly List<Entry> entries=new List<Entry>();
    bool AnyPlaying=>entries.Any(e=>e.playing);
    Vector2 scroll;bool cycle,ownsPreview,refreshPending,showEffects=true,orbitAttacks=true;float speed=1;double lastUpdate;

    [MenuItem("Tools/Bosses/Animation Gallery")]
    public static void Open()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        if(AnimationMode.InAnimationMode())AnimationMode.StopAnimationMode();
        var scene=SceneManager.GetSceneByPath(ScenePath);
        if(!scene.IsValid() || !scene.isLoaded)
        {
            if(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)==null)CreateScene();
            scene=SceneManager.GetSceneByPath(ScenePath);
            if(!scene.IsValid() || !scene.isLoaded)
                scene=EditorSceneManager.OpenScene(ScenePath,HasDirtyScene()?OpenSceneMode.Additive:OpenSceneMode.Single);
        }
        SceneManager.SetActiveScene(scene);
        var window=GetWindow<BossAnimationGallery>("보스 애니메이션");window.minSize=new Vector2(490,520);window.Refresh();window.FrameAll();window.Show();
    }
    static bool HasDirtyScene(){for(int i=0;i<SceneManager.sceneCount;i++)if(SceneManager.GetSceneAt(i).isDirty)return true;return false;}
    static void Folder(string path){if(AssetDatabase.IsValidFolder(path))return;int slash=path.LastIndexOf('/');Folder(path.Substring(0,slash));AssetDatabase.CreateFolder(path.Substring(0,slash),path.Substring(slash+1));}
    static void CreateScene()
    {
        Folder("Assets/Scenes/Review");
        var previous=SceneManager.GetActiveScene();bool keepPrevious=HasDirtyScene();
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(scene);
        var root=new GameObject(RootName);
        float spacingX=20,spacingY=22;
        for(int stage=1;stage<=5;stage++)
        {
            var group=new GameObject("Stage "+stage);group.transform.SetParent(root.transform,false);
            foreach(bool main in new[]{false,true})
            {
                string asset=BossAnimationPreviewAssets.VisualPath(stage,main);
                var prefab=BossAnimationPreviewAssets.Load(stage,main);
                var cell=new GameObject(main?"Main Boss":"Mid Boss");cell.transform.SetParent(group.transform,false);cell.transform.localPosition=new Vector3((stage-3)*spacingX,main?-spacingY:0,0);
                var boss=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);boss.transform.SetParent(cell.transform,false);boss.transform.localPosition=Vector3.zero;boss.transform.localScale=prefab.transform.localScale*3;
                var animator=boss.GetComponentInChildren<Animator>(true);
                if(animator!=null && animator.runtimeAnimatorController!=null)
                {
                    var idle=animator.runtimeAnimatorController.animationClips.FirstOrDefault(c=>c.name.EndsWith("_Idle",StringComparison.OrdinalIgnoreCase));
                    if(idle!=null)idle.SampleAnimation(animator.gameObject,0);boss.transform.localScale=prefab.transform.localScale*3;
                    foreach(var t in boss.GetComponentsInChildren<Transform>(true))PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                    foreach(var sr in boss.GetComponentsInChildren<SpriteRenderer>(true))PrefabUtility.RecordPrefabInstancePropertyModifications(sr);
                }
                Label(cell.transform,$"STAGE {stage}  /  {(main?"MAIN BOSS":"MID BOSS")}",new Vector3(0,-8,0),.18f);
            }
        }
        Label(root.transform,"BOSS ANIMATION GALLERY",new Vector3(0,11,0),.3f);
        var cameraObject=new GameObject("Gallery Camera");cameraObject.transform.SetParent(root.transform,false);cameraObject.tag="MainCamera";
        var camera=cameraObject.AddComponent<Camera>();camera.orthographic=true;camera.orthographicSize=30;camera.transform.position=new Vector3(0,-10,-100);camera.nearClipPlane=.1f;camera.farClipPlane=200;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.105f,.115f,.135f);camera.scene=scene;
        var light=new GameObject("Gallery Light");light.transform.SetParent(root.transform,false);var global=light.AddComponent<Light>();global.type=LightType.Directional;global.intensity=1;global.shadows=LightShadows.None;
        if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new InvalidOperationException("Could not save gallery scene");
        if(!keepPrevious)
        {
            var others=Enumerable.Range(0,SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Where(s=>s!=scene).ToArray();
            foreach(var other in others)EditorSceneManager.CloseScene(other,true);
        }
    }
    [MenuItem("Tools/Bosses/Refresh Animation Gallery Actors")]
    public static void RefreshGalleryActors()
    {
        foreach(var window in Resources.FindObjectsOfTypeAll<BossAnimationGallery>())window.StopPreview();
        var scene=SceneManager.GetSceneByPath(ScenePath);
        if(!scene.IsValid() || !scene.isLoaded)scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);
        var root=scene.GetRootGameObjects().First(g=>g.name==RootName);
        for(int stage=1;stage<=5;stage++)foreach(bool main in new[]{false,true})
        {
            var prefab=BossAnimationPreviewAssets.Load(stage,main);
            var cell=root.transform.Find($"Stage {stage}/{(main?"Main Boss":"Mid Boss")}");
            var old=cell.GetComponentsInChildren<Animator>(true).FirstOrDefault();
            Vector3 position=Vector3.zero,scale=Vector3.one*3;Quaternion rotation=Quaternion.identity;
            if(old!=null)
            {
                var actor=old.transform;while(actor.parent!=cell)actor=actor.parent;
                position=actor.localPosition;rotation=actor.localRotation;
                UnityEngine.Object.DestroyImmediate(actor.gameObject);
            }
            var next=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);next.transform.SetParent(cell,false);
            next.transform.localPosition=position;next.transform.localRotation=rotation;next.transform.localScale=scale;PrefabUtility.RecordPrefabInstancePropertyModifications(next.transform);
        }
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        foreach(var window in Resources.FindObjectsOfTypeAll<BossAnimationGallery>())window.Refresh();
    }
    static void Label(Transform parent,string text,Vector3 position,float size)
    {
        var go=new GameObject(text);go.transform.SetParent(parent,false);go.transform.localPosition=position;
        var label=go.AddComponent<TextMesh>();label.text=text;label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");label.fontSize=64;label.characterSize=size;label.anchor=TextAnchor.MiddleCenter;label.alignment=TextAlignment.Center;label.color=new Color(.78f,.82f,.89f);
        go.GetComponent<MeshRenderer>().sharedMaterial=label.font.material;
    }
    void OnEnable(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=PlayModeChanged;EditorSceneManager.sceneSaving+=SceneSaving;EditorSceneManager.sceneOpened+=SceneOpened;EditorSceneManager.sceneClosing+=SceneClosing;EditorApplication.hierarchyChanged+=HierarchyChanged;Refresh();}
    void OnDisable(){StopPreview();EditorApplication.update-=Tick;EditorApplication.playModeStateChanged-=PlayModeChanged;EditorSceneManager.sceneSaving-=SceneSaving;EditorSceneManager.sceneOpened-=SceneOpened;EditorSceneManager.sceneClosing-=SceneClosing;EditorApplication.hierarchyChanged-=HierarchyChanged;}
    void PlayModeChanged(PlayModeStateChange state){StopPreview();}
    void SceneSaving(Scene scene,string path){if(path==ScenePath)StopPreview();}
    void SceneOpened(Scene scene,OpenSceneMode mode){if(scene.path==ScenePath)Refresh();}
    void SceneClosing(Scene scene,bool removingScene)
    {
        if(scene.path!=ScenePath)return;
        StopPreview();entries.Clear();refreshPending=true;Repaint();
    }
    void HierarchyChanged(){refreshPending=true;Repaint();}
    static bool Valid(Entry e)=>e!=null && e.actorRoot!=null && e.animator!=null
        && e.animator.runtimeAnimatorController!=null && e.clips!=null
        && e.index>=0 && e.index<e.clips.Length && e.clips.All(c=>c!=null);
    static Animator VisibleAnimator(Transform cell)=>cell.GetComponentsInChildren<Animator>(true)
        .FirstOrDefault(a=>(a.gameObject.hideFlags & HideFlags.DontSave)==0);
    bool MatchesSceneActors()
    {
        var scene=SceneManager.GetSceneByPath(ScenePath);
        var root=scene.IsValid()&&scene.isLoaded?scene.GetRootGameObjects().FirstOrDefault(g=>g.name==RootName):null;
        if(root==null)return entries.Count==0;
        int count=0;
        for(int stage=1;stage<=5;stage++)foreach(bool main in new[]{false,true})
        {
            var cell=root.transform.Find($"Stage {stage}/{(main?"Main Boss":"Mid Boss")}");if(cell==null)continue;
            var animator=VisibleAnimator(cell);
            if(animator==null || animator.runtimeAnimatorController==null || !animator.runtimeAnimatorController.animationClips.Any(c=>c!=null))continue;
            var actor=animator.transform;while(actor!=null && actor.parent!=cell)actor=actor.parent;
            if(actor==null)continue;
            count++;
            if(!entries.Any(e=>Valid(e)&&e.stage==stage&&e.main==main&&e.animator==animator&&e.actorRoot==actor))return false;
        }
        return count==entries.Count;
    }
    bool EnsureEntries()
    {
        if(refreshPending || entries.Any(e=>!Valid(e)))
        {
            refreshPending=false;
            // Rebind only when real actors changed, not when a temporary FX object changed.
            if(entries.Any(e=>!Valid(e)) || !MatchesSceneActors()){Refresh();return false;}
        }
        return entries.Count>0;
    }
    public void Refresh()
    {
        StopPreview();entries.Clear();refreshPending=false;var scene=SceneManager.GetSceneByPath(ScenePath);if(!scene.IsValid()||!scene.isLoaded)return;
        var root=scene.GetRootGameObjects().FirstOrDefault(g=>g.name==RootName);if(root==null)return;
        for(int stage=1;stage<=5;stage++)foreach(bool main in new[]{false,true})
        {
            var cell=root.transform.Find($"Stage {stage}/{(main?"Main Boss":"Mid Boss")}");if(cell==null)continue;
            var animator=VisibleAnimator(cell);if(animator==null||animator.runtimeAnimatorController==null)continue;
            var actorRoot=animator.transform;while(actorRoot!=null && actorRoot.parent!=cell)actorRoot=actorRoot.parent;if(actorRoot==null)continue;
            var clips=animator.runtimeAnimatorController.animationClips.Where(c=>c!=null).Distinct().OrderBy(c=>c.name).ToArray();if(clips.Length==0)continue;
            int idle=Array.FindIndex(clips,c=>c.name.EndsWith("_Idle",StringComparison.OrdinalIgnoreCase));
            entries.Add(new Entry{stage=stage,main=main,actorRoot=actorRoot,animator=animator,clips=clips,names=clips.Select(c=>c.name).ToArray(),index=Mathf.Max(0,idle)});
        }
        Repaint();
    }
    bool BeginPreview(){if(!EnsureEntries())return false;if(ownsPreview)return true;if(AnimationMode.InAnimationMode())AnimationMode.StopAnimationMode();restPoses.Clear();foreach(var e in entries)if(e.animator!=null)foreach(var t in e.animator.GetComponentsInChildren<Transform>(true))restPoses.Add(new RestPose{target=t,position=t.localPosition,rotation=t.localRotation,scale=t.localScale});
        foreach(var e in entries)e.displayScale=e.actorRoot.localScale;
        BossClipEffectsSetup.EndPreview();CombatFXScenePreview.EndReview();CombatFXScenePreview.ExternalClockActive=true;Stage5MainBossPathPreview.ExternalClockActive=true;AnimationMode.StartAnimationMode();ownsPreview=true;lastUpdate=EditorApplication.timeSinceStartup;return true;}
    public void StopPreview(){foreach(var e in entries){e.playing=false;ClearOrbit(e);ClearEffects(e);}if(ownsPreview&&AnimationMode.InAnimationMode())AnimationMode.StopAnimationMode();
        foreach(var e in entries)if(e.animator!=null)e.animator.GetComponent<Stage5MainBossPathPreview>()?.EndGalleryPreview();
        Stage5MainBossPathPreview.ExternalClockActive=false;
        foreach(var p in restPoses)if(p.target!=null){p.target.localPosition=p.position;p.target.localRotation=p.rotation;p.target.localScale=p.scale;}restPoses.Clear();
        ownsPreview=false;CombatFXScenePreview.ExternalClockActive=false;SceneView.RepaintAll();}
    void RestartSampling(){var running=new HashSet<Entry>(entries.Where(e=>e.playing));StopPreview();if(!BeginPreview())return;foreach(var e in entries)e.playing=running.Contains(e);}
    static void ClearEffects(Entry e)
    {
        e.fxFrame?.Dispose();e.fxFrame=null;e.fxTime=float.NaN;e.fxClip=null;
        e.effects?.Dispose();e.effects=null;
    }
    static bool IsOrbit(Entry e)=>e.stage==5 && e.main && e.Clip.name.StartsWith("MainBoss5_skill1");
    static void ClearOrbit(Entry e)
    {
        if(e.orbit!=null){e.orbit.Cancel();DestroyImmediate(e.orbit.gameObject);e.orbit=null;}
        if(e.orbitTarget!=null)DestroyImmediate(e.orbitTarget);e.orbitTarget=null;e.orbitSource=null;e.orbitTime=-1;
    }
    void SampleOrbit(Entry e)
    {
        if(!IsOrbit(e)){ClearOrbit(e);return;}
        bool seek=e.time<e.orbitTime || e.time-e.orbitTime>.15f;
        if(seek)
        {
            Vector3? fixedTarget=e.orbitTarget!=null?(Vector3?)e.orbitTarget.transform.position:null;
            ClearOrbit(e);
            var path=e.animator.GetComponent<Stage5MainBossPathPreview>();
            path?.EndGalleryPreview();
            var scale=e.actorRoot.localScale;
            // Reconstruct the same state as continuous playback when scrubbing or looping.
            for(int frame=0;frame<=Mathf.CeilToInt(e.time*60);frame++)
            {
                float time=Mathf.Min(e.time,frame/60f);
                e.Clip.SampleAnimation(e.animator.gameObject,time);
                e.actorRoot.localScale=scale;path?.SampleForGallery();
                SampleOrbitPose(e,time);
                if(frame==0 && fixedTarget.HasValue)e.orbitTarget.transform.position=fixedTarget.Value;
            }
        }
        else SampleOrbitPose(e,e.time);
        e.orbitTime=e.time;
    }
    void SampleOrbitPose(Entry e,float time)
    {
        if(e.orbit==null)
        {
            // Transient preview host: keep AI/components out of the visual prefab and scene.
            var host=new GameObject("Orbit Sword Gallery Preview"){hideFlags=HideFlags.HideAndDontSave};
            SceneManager.MoveGameObjectToScene(host,e.actorRoot.gameObject.scene);
            e.orbit=host.AddComponent<Stage5OrbitSword>();
            e.orbitTarget=new GameObject("Orbit Sword Preview Target"){hideFlags=HideFlags.HideAndDontSave};
            SceneManager.MoveGameObjectToScene(e.orbitTarget,e.actorRoot.gameObject.scene);
            e.orbitSource=AssetDatabase.LoadAssetAtPath<GameObject>(BossAnimationPreviewAssets.SourcePath(5,true)).GetComponent<BossEffects>();
            float scale=Mathf.Abs(e.actorRoot.lossyScale.x);
            float facing=Mathf.Sign(e.actorRoot.TransformVector(Vector3.right).x);
            e.orbitTarget.transform.position=e.actorRoot.position+Vector3.right*(3*scale*facing);
        }
        e.orbit.transform.SetPositionAndRotation(e.actorRoot.position,e.actorRoot.rotation);
        e.orbit.transform.localScale=e.actorRoot.lossyScale;
        var blade=e.animator.GetComponentsInChildren<SpriteRenderer>(true).First(x=>x.name=="Sword");
        e.orbit.effectsEnabled=showEffects;
        e.orbit.SamplePreview(e.animator,blade.transform,e.orbitTarget.transform,time,
            showEffects?e.orbitSource.horizontal:new MobEffects.Effect(),Mathf.Abs(e.actorRoot.lossyScale.x),orbitAttacks);
    }
    void SampleEffects(Entry e)
    {
        if(IsOrbit(e) || !showEffects){ClearEffects(e);return;}
        if(e.fxClip==e.Clip && Mathf.Abs(e.fxTime-e.time)<.00001f && e.fxMatrix==e.actorRoot.localToWorldMatrix)return;
        e.fxFrame?.Dispose();e.fxFrame=null;
        if(e.effects==null)e.effects=new BossAnimationPreviewAssets.EffectsPreview(e.stage,e.main,e.actorRoot);
        e.effects.Sync();e.Clip.SampleAnimation(e.effects.animator.gameObject,Mathf.Min(e.time,e.Clip.length));
        e.effects.SyncPose(e.animator);
        var driver=e.effects.driver;
        bool basicMain1=MainBoss1AttackSlash.Applies(e.effects.boss,e.Clip);
        var track=driver!=null?driver.Find(e.Clip):null;
        bool boxing=e.stage==4 && e.main;
        bool clipAttack=!boxing && track!=null && track.cues.Any(c=>c.style<=BossClipEffects.Style.Punch);
        if(driver!=null)driver.Sample(e.Clip,e.time,false,basicMain1 || boxing,
            suppressMovement:CombatFXScenePreview.IsMovementClip(e.effects.boss,e.Clip.name,out _));
        else e.effects.animator.GetComponent<BossWeaponSlashTrail>()?.Sample(e.Clip,e.time);
        e.fxFrame=CombatFXScenePreview.SampleForGallery(e.effects.animator,e.Clip,e.time,clipAttack,e.effects.template);
        e.effects.DisplayEffects(e.fxFrame);
        e.fxClip=e.Clip;e.fxTime=e.time;e.fxMatrix=e.actorRoot.localToWorldMatrix;
    }
    void Sample()
    {
        if(!BeginPreview())return;AnimationMode.BeginSampling();
        try{foreach(var e in entries)if(e.animator!=null)
        {
            AnimationMode.SampleAnimationClip(e.animator.gameObject,e.Clip,Mathf.Min(e.time,e.Clip.length));
            // Keep the scene's chosen size when a clip animates root scale, including flips.
            if(e.animator.transform==e.actorRoot)
            {
                var scale=e.displayScale;
                foreach(var binding in AnimationUtility.GetCurveBindings(e.Clip))
                {
                    if(binding.path!="" || binding.type!=typeof(Transform) || !binding.propertyName.StartsWith("m_LocalScale."))continue;
                    int axis=binding.propertyName.EndsWith(".x")?0:binding.propertyName.EndsWith(".y")?1:2;
                    var curve=AnimationUtility.GetEditorCurve(e.Clip,binding);float initial=curve.Evaluate(0);
                    if(Mathf.Abs(initial)>.001f)scale[axis]*=curve.Evaluate(Mathf.Min(e.time,e.Clip.length))/Mathf.Abs(initial);
                }
                e.actorRoot.localScale=scale;
            }
        }}
        finally{AnimationMode.EndSampling();}
        foreach(var e in entries)if(e.animator!=null){e.animator.GetComponent<Stage5MainBossPathPreview>()?.SampleForGallery();SampleOrbit(e);SampleEffects(e);}
        SceneView.RepaintAll();EditorApplication.QueuePlayerLoopUpdate();
    }
    void Tick()
    {
        if(EditorApplication.isCompiling||EditorApplication.isPlayingOrWillChangePlaymode)return;
        if(!EnsureEntries()||!AnyPlaying)return;
        double now=EditorApplication.timeSinceStartup;if(now-lastUpdate<1/30.0)return;float delta=(float)Math.Min(.1,now-lastUpdate)*speed;lastUpdate=now;bool changed=false;
        foreach(var e in entries)
        {
            if(!Valid(e)){Refresh();return;}if(!e.playing)continue;e.time+=delta;
            if(e.time>e.Clip.length+.25f){e.time=0;if(cycle){e.index=(e.index+1)%e.clips.Length;changed=true;}}
        }
        try{if(changed)RestartSampling();Sample();Repaint();}catch(Exception error){StopPreview();Debug.LogException(error);}
    }
    void Choose(bool attack)
    {
        foreach(var e in entries){int i=Array.FindIndex(e.clips,c=>attack?(c.name.EndsWith("_Attack",StringComparison.OrdinalIgnoreCase)||c.name.EndsWith("_Punch",StringComparison.OrdinalIgnoreCase)):c.name.EndsWith("_Idle",StringComparison.OrdinalIgnoreCase));if(attack && i<0)i=Array.FindIndex(e.clips,c=>c.name.EndsWith("_Combo2",StringComparison.OrdinalIgnoreCase));if(i>=0)e.index=i;e.time=0;}
        RestartSampling();Sample();
    }
    public void FrameAll(){var view=SceneView.lastActiveSceneView;if(view==null)return;view.in2DMode=true;view.Frame(new Bounds(new Vector3(0,-10,0),new Vector3(104,52,1)),false);}
    static Bounds BoundsOf(Entry e){var sprites=e.animator.GetComponentsInChildren<SpriteRenderer>().Where(s=>s.enabled&&s.sprite!=null).ToArray();var b=new Bounds(e.animator.transform.position,Vector3.one*4);foreach(var sr in sprites)b.Encapsulate(sr.bounds);b.Expand(3);return b;}
    void OnGUI()
    {
        EditorGUILayout.LabelField("보스 10종 애니메이션 검토",EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("편집 모드에서 재생합니다. 클립별 길이대로 반복하며, 확대는 Scene 뷰에 적용됩니다.",MessageType.Info);
        EnsureEntries();
        if(entries.Count==0){if(GUILayout.Button("검토 씬 열기"))Open();return;}
        using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button(AnyPlaying?"전체 일시정지":"전체 재생")){bool play=!AnyPlaying;if(!BeginPreview())return;foreach(var e in entries)e.playing=play;lastUpdate=EditorApplication.timeSinceStartup;}
                if(GUILayout.Button("정지 · 원위치")){StopPreview();foreach(var e in entries)e.time=0;}
                if(GUILayout.Button("전체 보기"))FrameAll();
            }
            using(new EditorGUILayout.HorizontalScope()){if(GUILayout.Button("모두 대기"))Choose(false);if(GUILayout.Button("모두 기본공격"))Choose(true);cycle=GUILayout.Toggle(cycle,"전체 클립 순환");}
            EditorGUI.BeginChangeCheck();showEffects=EditorGUILayout.Toggle("이펙트 표시",showEffects);
            if(EditorGUI.EndChangeCheck()){foreach(var e in entries)ClearEffects(e);if(ownsPreview)Sample();}
            speed=EditorGUILayout.Slider("재생 배속",speed,.1f,2);
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach(var e in entries)
            {
                if(e.animator==null)continue;
                using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using(new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField($"{e.stage}스테이지 · {(e.main?"메인보스":"중간보스")}  ({e.clips.Length}클립)",EditorStyles.boldLabel);
                        if(GUILayout.Button("선택 · 확대",GUILayout.Width(95))){Selection.activeGameObject=e.animator.gameObject;var view=SceneView.lastActiveSceneView;if(view!=null){view.in2DMode=true;view.Frame(BoundsOf(e),false);}}
                    }
                    using(new EditorGUILayout.HorizontalScope())
                    {
                        if(GUILayout.Button(e.playing?"일시정지":"재생")){if(!BeginPreview())return;e.playing=!e.playing;lastUpdate=EditorApplication.timeSinceStartup;Sample();}
                        if(GUILayout.Button("정지 · 처음")){e.playing=false;e.time=0;RestartSampling();Sample();}
                    }
                    EditorGUI.BeginChangeCheck();int selected=EditorGUILayout.Popup(e.index,e.names);
                    if(EditorGUI.EndChangeCheck()){e.index=selected;e.time=0;RestartSampling();Sample();}
                    using(new EditorGUILayout.HorizontalScope())
                    {
                        float fps=Mathf.Max(1,e.Clip.frameRate);int maxFrame=Mathf.CeilToInt(e.Clip.length*fps);
                        EditorGUI.BeginChangeCheck();int frame=EditorGUILayout.IntSlider("프레임",Mathf.RoundToInt(Mathf.Min(e.time,e.Clip.length)*fps),0,maxFrame);
                        if(EditorGUI.EndChangeCheck()){e.playing=false;e.time=Mathf.Min(frame/fps,e.Clip.length);Sample();}
                    }
                }
            }
            EditorGUILayout.EndScrollView();
        }
    }
    // Used by the creation review to exercise the same sampler and restoration as the UI.
    public void ReviewSampleAll(bool attacks,float normalized){Choose(attacks);foreach(var e in entries)e.time=e.Clip.length*normalized;Sample();}
}
#endif
