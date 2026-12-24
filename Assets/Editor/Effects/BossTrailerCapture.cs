using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Manually invoked CLI capture. Uses production maps and the reviewed gameplay FX sampler.
public static class BossTrailerCapture
{
    const BindingFlags F=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static string W=>BossAudioSetup.Output;
    [Serializable] class Shot {public int stage;public bool main;public string clip;public float seconds;public float offset;public string label;}
    [Serializable] class Sound {public string sound;public float time,duration,volume;}
    [Serializable] class Result {public string name,clip,label;public int frames;public float seconds;public List<Sound> sounds=new List<Sound>();}
    [Serializable] class Manifest {public List<Result> shots=new List<Result>();}
    static Shot[] Shots=new[] {
        new Shot{stage=1,main=true,clip="MainBoss1_Prepared_Attack",seconds=2.7f,label="PATTERN"},
        new Shot{stage=1,main=true,clip="MainBoss1_Prepared_skill2",seconds=2.4f,label="READ. DODGE. STRIKE."},
        new Shot{stage=2,main=true,clip="MainBoss2_Skill1",seconds=3.5f,label="WEIGHT"},
        new Shot{stage=3,main=true,clip="MainBoss3_Skill2",seconds=3.0f,label="SPEED"},
        new Shot{stage=4,main=false,clip="MidBoss4_Skill1",seconds=3.4f,label="PRESSURE"},
        new Shot{stage=4,main=true,clip="MainBoss4_skill4",seconds=4.5f,label="INSTINCT"},
        new Shot{stage=5,main=false,clip="MidBoss5_skill2",seconds=3.5f,label="DESIRE"},
        new Shot{stage=5,main=true,clip="MainBoss5_skill1",seconds=7.5f,label="CONTROL"},
        new Shot{stage=5,main=true,clip="MainBoss5_Attack",seconds=3.0f,label="KNIGHT ONLY"}
    };
    static void Set(object e,string n,object v)=>e.GetType().GetField(n,F).SetValue(e,v);
    static float Travel(MidBossController boss,AnimationClip clip,float time)
    {
        if(boss is Stage5_MainBoss)return 0; // the authored path component supplies this motion.
        var match=System.Text.RegularExpressions.Regex.Match(clip.name.ToLowerInvariant(),@"skill([1-9])");
        int index=match.Success?int.Parse(match.Groups[1].Value)-1:-1;
        var fx=boss.GetComponent<BossEffects>();index=BossEffects.ClipSkillIndex(fx.stage,fx.mainBoss,clip.name,index);
        var skill=index<0?boss.data.basicAttack:index<boss.data.skills.Count?boss.data.skills[index]:null;
        if(skill?.active?.attackSteps==null)return 0;
        float clock=skill.preDelay,travel=0;
        foreach(var step in skill.active.attackSteps)
        {
            clock+=step.preDelay;
            float begin=clock,end=clock+step.duration;
            bool authored=BossEffects.TryMovementWindow(clip,step.actionType,out float a,out float b);
            if(authored){begin=a;end=b;}
            if(step.actionType==BossActionType.MoveForward||step.actionType==BossActionType.DashAttack)
            {
                float distance=Mathf.Max(0,Mathf.Min(time,end)-begin)*step.moveSpeed;
                if(boss is Stage3_MainBoss && index==1 && end>begin)
                    distance=(end-begin)*step.moveSpeed*Stage3_MainBoss.Skill2RushProgress((time-begin)/(end-begin));
                if(step.maxMoveDistance>0)distance=Mathf.Sign(distance)*Mathf.Min(Mathf.Abs(distance),step.maxMoveDistance);
                travel-=distance; // world-left is the same look direction as the production fight.
            }
            clock=(authored?end:clock+(step.actionType==BossActionType.MeleeAttack?Mathf.Max(0,step.attackCount-1)*step.interval:step.duration))+step.postDelay;
        }
        return travel;
    }
    [MenuItem("Tools/Bosses/Capture Trailer and FX Audit")]
    public static void Run()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play Mode before capturing.");
        if(Enumerable.Range(0,SceneManager.sceneCount).Any(i=>SceneManager.GetSceneAt(i).isDirty))
            throw new InvalidOperationException("Save the open scene before starting a capture.");
        Directory.CreateDirectory(W+"/footage");
        File.WriteAllText(W+"/boss-direction-audit.tsv","clip\tframe\tfacingScale\tworldX\n");
        var manifest=new Manifest();var log=new System.Text.StringBuilder();
        int i=0;foreach(var shot in Shots)
        {
            File.WriteAllText(W+"/capture-progress.txt",$"shot {i+1}/{Shots.Length}: {shot.clip}");
            manifest.shots.Add(Capture(shot,i++));File.WriteAllText(W+"/trailer-manifest.json",JsonUtility.ToJson(manifest,true));
        }
        File.WriteAllText(W+"/capture-progress.txt","COMPLETE");Debug.Log("TRAILER_CAPTURE_COMPLETE");
    }
    static float JumpHeight(Shot shot,float t)
    {
        if(shot.stage!=4||shot.main||shot.clip!="MidBoss4_Skill1"||t<1.32f||t>=1.94f)return 0;
        float u=(t-1.32f)/.62f;
        return 2.1f*(u<=.54545f?Mathf.Sin(u/.54545f*Mathf.PI*.5f):Mathf.Cos((u-.54545f)/.45455f*Mathf.PI*.5f));
    }
    static Result Capture(Shot shot,int number)
    {
        string scenePath=$"Assets/Scenes/Stage{shot.stage}/Stage{shot.stage}-{(shot.main?6:3)}.unity";
        var scene=EditorSceneManager.OpenScene(scenePath);
        var placed=UnityEngine.Object.FindObjectsByType<MidBossController>(FindObjectsInactive.Include,FindObjectsSortMode.None)
            .FirstOrDefault(b=>b.gameObject.scene==scene);
        Vector3 origin=placed!=null?placed.transform.position:Vector3.zero;
        foreach(var cv in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None))cv.gameObject.SetActive(false);
        foreach(var boss in UnityEngine.Object.FindObjectsByType<MidBossController>(FindObjectsInactive.Include,FindObjectsSortMode.None))boss.gameObject.SetActive(false);
        foreach(var mob in UnityEngine.Object.FindObjectsByType<EnemyController>(FindObjectsInactive.Include,FindObjectsSortMode.None))mob.gameObject.SetActive(false);
        foreach(var camera in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))camera.enabled=false;
        var placement=new GameObject("Trailer actor placement").transform;placement.position=origin;
        placement.localScale=new Vector3(-1,1,1);
        var art=PrefabUtility.InstantiatePrefab(BossAnimationPreviewAssets.Load(shot.stage,shot.main)) as GameObject;
        art.transform.SetParent(placement,false);
        art.transform.position=origin;var animator=art.GetComponentInChildren<Animator>(true);animator.fireEvents=false;
        var clips=animator.runtimeAnimatorController.animationClips.Distinct().ToArray();
        var clip=clips.FirstOrDefault(c=>c.name==shot.clip)??clips.FirstOrDefault(c=>c.name.Equals(shot.clip,StringComparison.OrdinalIgnoreCase));
        if(clip==null)throw new Exception("Trailer clip missing: "+shot.clip);
        var renderers=art.GetComponentsInChildren<SpriteRenderer>(true).Where(s=>s.sprite!=null).ToArray();
        Bounds bounds=renderers[0].bounds;foreach(var sr in renderers)bounds.Encapsulate(BossEffects.VisibleBounds(sr));
        // Match the production actor's apparent size; preserve the actual pixel-art proportions.
        if(placed!=null)
        {
            var existing=placed.GetComponentsInChildren<SpriteRenderer>(true).Where(s=>s.sprite!=null).ToArray();
            if(existing.Length>0){Bounds b=existing[0].bounds;foreach(var sr in existing)b.Encapsulate(BossEffects.VisibleBounds(sr));
                if(b.size.y>.1f&&bounds.size.y>.1f)art.transform.localScale*=Mathf.Clamp(b.size.y/bounds.size.y,.2f,5f);}
        }
        var cam=new GameObject("Trailer Camera").AddComponent<Camera>();cam.orthographic=true;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.07f,.08f,.09f);cam.farClipPlane=500;
        cam.transform.position=origin+new Vector3(0,0,-100);cam.aspect=16f/9;
        var rt=new RenderTexture(1280,720,24);cam.targetTexture=rt;var pixels=new Texture2D(1280,720,TextureFormat.RGB24,false);
        bool floatingOnly=shot.stage==5&&shot.main&&shot.clip.Contains("skill1");
        var gallery=ScriptableObject.CreateInstance<BossAnimationGallery>();Set(gallery,"orbitAttacks",!floatingOnly);var entryType=typeof(BossAnimationGallery).GetNestedType("Entry",BindingFlags.NonPublic);var entry=Activator.CreateInstance(entryType,true);
        Set(entry,"stage",shot.stage);Set(entry,"main",shot.main);Set(entry,"actorRoot",art.transform);Set(entry,"animator",animator);Set(entry,"clips",new[]{clip});Set(entry,"displayScale",art.transform.localScale);
        var source=AssetDatabase.LoadAssetAtPath<GameObject>(BossAnimationPreviewAssets.SourcePath(shot.stage,shot.main));
        var template=source.GetComponent<MidBossController>();
        var audio=source.GetComponent<BossAudio>();
        float seconds=Mathf.Min(shot.seconds,clip.length-shot.offset+.12f);
        var result=new Result{name="shot"+number.ToString("D2"),clip=clip.name,seconds=seconds,label=shot.label,frames=Mathf.RoundToInt(seconds*30)};
        string dir=W+"/footage/"+result.name;Directory.CreateDirectory(dir);
        for(float loop=0;loop<.001f;loop+=clip.length)
            foreach(var track in audio.tracks)if(track.clip==clip)foreach(var cue in track.cues)
                if(loop+cue.time>=shot.offset&&loop+cue.time<shot.seconds+shot.offset)
                    result.sounds.Add(new Sound{sound=cue.sound,time=loop+cue.time-shot.offset,duration=cue.duration,volume=cue.volume});
        // Existing boxing/orbit sounds are triggered by runtime contact code, not duplicate audio tracks.
        if(shot.stage==4&&shot.main)
        {
            var data=source.GetComponent<MidBossController>().data;float t=data.skills[3].preDelay;
            foreach(var step in data.skills[3].active.attackSteps)
            {t+=step.preDelay;if(step.damage>0)result.sounds.Add(new Sound{sound="@Boss4Punch",time=t,duration=.5f,volume=.65f});t+=step.duration+step.postDelay;}
            for(float step=.18f;step<.88f*(data.skills[3].active.attackSteps[0].preDelay+data.skills[3].active.attackSteps[0].duration);step+=.18f)
                result.sounds.Add(new Sound{sound="@Boss4WeavingStep",time=data.skills[3].preDelay+step,duration=.4f,volume=.65f});
        }
        AnimationMode.StartAnimationMode();CombatFXScenePreview.ExternalClockActive=true;Stage5MainBossPathPreview.ExternalClockActive=true;
        Vector3 cameraBase=origin;float size=5;
        GameObject previewWave=null;BossAttackStepData waveStep=null;float waveLaunch=0,waveLifetime=0;
        Vector3 waveOrigin=default;Animator waveAnimator=null;AnimationClip waveClip=null;
        try
        {
            Physics2D.SyncTransforms();
            var ground=Physics2D.RaycastAll(new Vector2(origin.x,origin.y+12),Vector2.down,40)
                .Where(h=>h.collider!=null && (h.collider is UnityEngine.Tilemaps.TilemapCollider2D || h.collider is CompositeCollider2D) && h.point.y<=origin.y+1f)
                .OrderByDescending(h=>h.point.y).ToArray();
            float floorY=ground.Length>0?ground[0].point.y:origin.y;
            clip.SampleAnimation(animator.gameObject,0);
            var feet=renderers.Where(r=>r.name.StartsWith("Foot")).ToArray();
            if(feet.Length>0)placement.position+=Vector3.up*(floorY-feet.Min(r=>BossEffects.VisibleBounds(r).min.y)-.06f);
            Vector3 placementHome=placement.position;
            if(shot.stage==1&&shot.main&&shot.clip=="MainBoss1_Prepared_skill2")
            {
                var skill=template.data.skills[1];waveStep=skill.active.attackSteps.First(s=>s.actionType==BossActionType.SpawnPrefab);
                waveLaunch=skill.preDelay+waveStep.preDelay;
                previewWave=(GameObject)PrefabUtility.InstantiatePrefab(waveStep.spawnPrefab,scene);
                foreach(var rb in previewWave.GetComponentsInChildren<Rigidbody2D>())rb.simulated=false;
                foreach(var hit in previewWave.GetComponentsInChildren<Collider2D>())hit.enabled=false;
                var native=previewWave.GetComponent<Stage1_BossSwordWave>();
                waveLifetime=new SerializedObject(native).FindProperty("lifeTime").floatValue;
                foreach(var b in previewWave.GetComponentsInChildren<MonoBehaviour>())b.enabled=false;
                previewWave.transform.localScale*=waveStep.spawnScaleMultiplier>0?waveStep.spawnScaleMultiplier:1;
                previewWave.GetComponent<SpriteRenderer>().flipX=true;
                waveAnimator=previewWave.GetComponentInChildren<Animator>();
                if(waveAnimator!=null){waveAnimator.fireEvents=false;waveClip=waveAnimator.runtimeAnimatorController.animationClips.First();waveAnimator.enabled=false;}
                var bodyCollider=placed.GetComponents<Collider2D>().First(c=>!c.isTrigger);
                // Placed actors are inactive during capture, so Collider2D.bounds is empty.
                float height=bodyCollider is CapsuleCollider2D capsule?capsule.size.y:((BoxCollider2D)bodyCollider).size.y;
                float bottom=bodyCollider.transform.TransformPoint(bodyCollider.offset-Vector2.up*(height*.5f)).y;
                float rootY=floorY-(bottom-placed.transform.position.y)+.005f;
                float rootX=art.transform.position.x+placed.transform.position.x-placed.GetComponent<BossEffects>().motionAnimator.transform.position.x;
                waveOrigin=new Vector3(rootX-waveStep.spawnOffset.x,rootY+waveStep.spawnOffset.y,origin.z);
                previewWave.transform.position=waveOrigin;previewWave.SetActive(false);
                if(!result.sounds.Any(s=>s.sound=="@SwordWaveLaunch"))result.sounds.Add(new Sound{sound="@SwordWaveLaunch",time=waveLaunch-shot.offset,duration=.65f,volume=.65f});
                File.WriteAllText(W+"/sword-wave-audit.tsv","frame\ttime\tactive\tx\ty\tspeed\n");
            }
            // Frame using a short bounds pass over the actual motion, including weapon reach.
            bool found=false;Bounds motion=new Bounds();
            for(int f=0;f<=24;f++)
            {float t=Mathf.Min(shot.offset+seconds*f/24,clip.length);placement.position=placementHome+Vector3.right*Travel(template,clip,t)+Vector3.up*JumpHeight(shot,t);clip.SampleAnimation(animator.gameObject,t);if(!floatingOnly)animator.GetComponent<Stage5MainBossPathPreview>()?.SampleForGallery();if(floatingOnly){Set(entry,"time",t);typeof(BossAnimationGallery).GetMethod("SampleOrbit",F).Invoke(gallery,new[]{entry});}foreach(var sr in renderers)if(sr.sprite!=null){var b=BossEffects.VisibleBounds(sr);if(!found){motion=b;found=true;}else motion.Encapsulate(b);}}
            animator.GetComponent<Stage5MainBossPathPreview>()?.EndGalleryPreview();
            placement.position=placementHome;
            typeof(BossAnimationGallery).GetMethod("ClearOrbit",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new[]{entry});
            if(previewWave!=null){motion.Encapsulate(waveOrigin+Vector3.left*(waveStep.projectileSpeed*.70f));motion.Encapsulate(waveOrigin+Vector3.up*1.2f);}
            size=Mathf.Clamp(Mathf.Max(motion.size.y*.76f,motion.size.x/1.777f*.67f),3.4f,8);
            cameraBase=new Vector3(motion.center.x-.3f, motion.center.y+size*.04f,-100);
            // Boss-only skill showcase: no player rig, weapon, or attached visual remains.
            foreach(var player in scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Where(t=>t.CompareTag("Player")).ToArray())
                player.gameObject.SetActive(false);
            if(scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<SpriteRenderer>(false)).Any(r=>r.GetComponentInParent<PlayerController>()!=null))
                throw new Exception("Player renderer remains visible in boss showcase");
            File.AppendAllText(W+"/boss-pose-audit.tsv","clip\tframe\trootY\tfootY\tfloorY\tstrike\tbladeX\tbladeY\n");
            int previousStrike=-1;
            for(int f=0;f<result.frames;f++)
            {
                float time=shot.offset+f/30f;float local=Mathf.Min(time,clip.length);
                placement.position=placementHome+Vector3.right*Travel(template,clip,local)+Vector3.up*JumpHeight(shot,local);
                clip.SampleAnimation(animator.gameObject,local);
                if(!floatingOnly)animator.GetComponent<Stage5MainBossPathPreview>()?.SampleForGallery();
                Set(entry,"time",local);
                typeof(BossAnimationGallery).GetMethod(shot.stage==5&&shot.main&&shot.clip.Contains("skill1")?"SampleOrbit":"SampleEffects",F).Invoke(gallery,new[]{entry});
                var orbit=entryType.GetField("orbit",F).GetValue(entry) as Stage5OrbitSword;
                int strike=orbit!=null?orbit.CurrentStrike:-1;
                if(strike>=0&&strike!=previousStrike)result.sounds.Add(new Sound{sound="Thrust",time=f/30f,duration=.3f,volume=.65f});
                previousStrike=strike;
                var blade=renderers.FirstOrDefault(r=>r.name=="Sword"||r.name=="Scythe");
                File.AppendAllText(W+"/boss-pose-audit.tsv",$"{clip.name}\t{f}\t{art.transform.position.y:F5}\t{feet.Min(r=>BossEffects.VisibleBounds(r).min.y):F5}\t{floorY:F5}\t{strike}\t{(blade!=null?blade.bounds.center.x:0):F5}\t{(blade!=null?blade.bounds.center.y:0):F5}\n");
                if(f==0||f==result.frames-1)File.AppendAllText(W+"/boss-direction-audit.tsv",$"{clip.name}\t{f}\t{art.transform.lossyScale.x:F3}\t{art.transform.position.x:F3}\n");
                foreach(var v in Resources.FindObjectsOfTypeAll<BossSlashSweepVisual>())if(v!=null&&v.gameObject.scene==scene)typeof(BossSlashSweepVisual).GetMethod("LateUpdate",F).Invoke(v,null);
                if(previewWave!=null)
                {
                    float age=time-waveLaunch;bool visible=age>=0&&age<waveLifetime;
                    previewWave.SetActive(visible);
                    previewWave.transform.position=waveOrigin+Vector3.left*(Mathf.Max(0,age)*waveStep.projectileSpeed);
                    if(visible&&waveClip!=null)waveClip.SampleAnimation(waveAnimator.gameObject,Mathf.Repeat(age,waveClip.length));
                    File.AppendAllText(W+"/sword-wave-audit.tsv",$"{f}\t{time:F5}\t{visible}\t{previewWave.transform.position.x:F5}\t{previewWave.transform.position.y:F5}\t{waveStep.projectileSpeed:F3}\n");
                }
                cam.orthographicSize=size;cam.transform.position=cameraBase+new Vector3(Mathf.Sin(f/(float)result.frames*Mathf.PI)*.12f,0,0);
                cam.Render();RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,1280,720),0,0);pixels.Apply();RenderTexture.active=null;
                File.WriteAllBytes(dir+"/"+f.ToString("D4")+".png",pixels.EncodeToPNG());
            }
        }
        finally
        {
            foreach(string n in new[]{"ClearEffects","ClearOrbit"})typeof(BossAnimationGallery).GetMethod(n,BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new[]{entry});
            if(AnimationMode.InAnimationMode())AnimationMode.StopAnimationMode();CombatFXScenePreview.ExternalClockActive=false;Stage5MainBossPathPreview.ExternalClockActive=false;
            if(previewWave!=null)UnityEngine.Object.DestroyImmediate(previewWave);
            UnityEngine.Object.DestroyImmediate(gallery);cam.targetTexture=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(pixels);
        }
        return result;
    }
}
