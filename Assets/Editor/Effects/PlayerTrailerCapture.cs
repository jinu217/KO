using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Explicit disposable-project CLI capture. Equips appearance only: no inventory/save mutation.
public static class PlayerTrailerCapture
{
    const BindingFlags F=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    [Serializable] class Beat {public float time,start,length,volume,pitch;public string asset;}
    [Serializable] class Part {public string name,label;public int frames;public float seconds;public WeaponType weapon;public int machineCount;public string[] equipment;public List<Beat> beats=new List<Beat>();}
    [Serializable] class Manifest {public List<Part> parts=new List<Part>();public float[] heartRect;}
    static EquipmentTestRoom.ArmorSet[] sets;static ItemData[] items;static AnimationClip[] clips;
    static readonly WeaponType[] weapons={WeaponType.Sword,WeaponType.Dagger,WeaponType.Blunt,WeaponType.Scythe};
    static readonly InventoryWeaponType[] inventoryWeapons={InventoryWeaponType.Sword,InventoryWeaponType.Dagger,InventoryWeaponType.Blunt,InventoryWeaponType.Scythe};
    static readonly string[] names={"SWORD","DAGGER","BLUNT","SCYTHE"};
    static PlayerController controller;static PlayerAppearance appearance;static PlayerStatus status;static Animator animator;static PlayerCombatEffects combat;
    static Camera camera;static RenderTexture target;static Texture2D pixels;static PlayerStressScreenFX stress;static StatusUI ui;
    static readonly Manifest manifest=new Manifest();static readonly List<string> errors=new List<string>();
    static int part=-1,frame,lastGameFrame=-1,warmup;static bool initialized;static double launched;static Vector3 home;
    static readonly Dictionary<AudioSource,float> beatTimes=new Dictionary<AudioSource,float>();
    static string W=>BossAudioSetup.Output;
    static object Call(object o,string n,params object[] args)=>o.GetType().GetMethod(n,F)?.Invoke(o,args);
    public static void Run()
    {
        if(!Application.isBatchMode)throw new Exception("Use a disposable CLI project for this capture.");
        EditorSceneManager.OpenScene("Assets/Scenes/Equipment_TestRoom.unity");
        var room=UnityEngine.Object.FindFirstObjectByType<EquipmentTestRoom>();sets=room.armorSets;items=room.items;clips=room.clips;
        EditorSceneManager.OpenScene("Assets/Scenes/Stage1/Stage1-1.unity");
        foreach(var e in UnityEngine.Object.FindObjectsByType<EnemyController>(FindObjectsInactive.Include,FindObjectsSortMode.None))e.gameObject.SetActive(false);
        foreach(var b in UnityEngine.Object.FindObjectsByType<MidBossController>(FindObjectsInactive.Include,FindObjectsSortMode.None))b.gameObject.SetActive(false);
        EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        launched=EditorApplication.timeSinceStartup;Application.logMessageReceived+=Log;EditorApplication.update+=Update;
        Directory.CreateDirectory(W);File.WriteAllText(W+"/meditation-audit.tsv","frame\ttime\tclip\tbpm\tmeditating\n");File.WriteAllText(W+"/equipment-pose-audit.tsv","part\tframe\tweapon\tbeforeAngle\texpectedRestAngle\tafterAngle\tmaxPositionError\tmachineParts\n");File.WriteAllText(W+"/player-ui-audit.tsv","part\tframe\tbpm\tmachine\tvisibleMachineUI\tred\tnoise\n");
        EditorApplication.isPlaying=true;
    }
    static void Log(string msg,string stack,LogType type)
    {if((type==LogType.Exception||type==LogType.Error)&&!stack.Contains("UnityEditor.Search.SearchDatabase"))errors.Add(msg+"\n"+stack);}
    static void Initialize()
    {
        controller=UnityEngine.Object.FindFirstObjectByType<PlayerController>();if(controller==null)throw new Exception("Missing stage player");
        controller.PauseKeyboardControl();controller.enabled=false;
        var rb=controller.GetComponent<Rigidbody2D>();rb.linearVelocity=Vector2.zero;rb.constraints=RigidbodyConstraints2D.FreezeAll;
        appearance=controller.GetComponent<PlayerAppearance>();appearance.enabled=false;status=controller.GetComponent<PlayerStatus>();
        animator=controller.GetComponentInChildren<Animator>();animator.enabled=false;animator.fireEvents=false;combat=controller.GetComponent<PlayerCombatEffects>();
        status.bpmLocked=true;status.bpmLockTimer=9999;status.currentHp=status.maxHp;status.currentSp=status.maxSp;
        foreach(var d in UnityEngine.Object.FindObjectsByType<MainBossDialogueController>(FindObjectsSortMode.None)){d.StopAllCoroutines();d.enabled=false;}
        ui=UnityEngine.Object.FindFirstObjectByType<StatusUI>();if(ui==null)throw new Exception("Missing gameplay heart UI");ui.status=status;
        foreach(var heart in UnityEngine.Object.FindObjectsByType<HeartBeatUI>(FindObjectsInactive.Include,FindObjectsSortMode.None))heart.playerStatus=status;
        foreach(var heart in UnityEngine.Object.FindObjectsByType<MachineHeartShake>(FindObjectsInactive.Include,FindObjectsSortMode.None))heart.playerStatus=status;
        if(EndingManager.Instance==null)new GameObject("Trailer ending preview").AddComponent<EndingManager>();
        typeof(EndingManager).GetField("debugMachineCount",F).SetValue(EndingManager.Instance,0);
        camera=Camera.main;if(camera==null)throw new Exception("Missing stage camera");
        var follow=camera.GetComponent<CameraFollow2D>();if(follow!=null)follow.enabled=false;
        foreach(var c in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))if(c!=camera)c.enabled=false;
        foreach(var cv in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            if(cv.GetComponentInChildren<StatusUI>(true)==null)cv.enabled=false;
        foreach(var image in ui.baseBpmImages.Concat(ui.machineBpmImages).Concat(new[]{ui.HP,ui.SP}).Where(i=>i!=null))
            foreach(var cv in image.GetComponentsInParent<Canvas>(true)){cv.gameObject.SetActive(true);cv.enabled=true;}
        target=new RenderTexture(1280,720,24);pixels=new Texture2D(1280,720,TextureFormat.RGB24,false);camera.targetTexture=target;camera.aspect=16f/9;
        camera.orthographicSize=2.45f;camera.cullingMask|=1<<5;
        var sprites=controller.GetComponentsInChildren<SpriteRenderer>().Where(s=>s.sprite!=null).ToArray();
        var bounds=sprites[0].bounds;foreach(var sr in sprites)bounds.Encapsulate(BossEffects.VisibleBounds(sr));
        home=controller.transform.position;camera.transform.position=new Vector3(home.x+.35f,bounds.center.y+.15f,-10);
        stress=UnityEngine.Object.FindFirstObjectByType<PlayerStressScreenFX>();if(stress==null)throw new Exception("Missing actual screen FX");
        stress.preview=true;
        for(int i=0;i<4;i++)manifest.parts.Add(new Part{name="gear"+i.ToString("D2"),label=names[i],frames=69,seconds=2.3f,weapon=weapons[i],machineCount=i==3?5:0});
        manifest.parts.Add(new Part{name="bpm",label="BPM",frames=150,seconds=5f});
        Time.captureFramerate=30;Time.timeScale=1;warmup=15;
    }
    static void EquipBase(int index)
    {
        var normal=sets.Where(s=>s.items!=null&&s.items.Any()&&s.items.All(i=>i==null||i.rarity!=ItemRarity.Mechanization)).ToArray();
        var set=normal[Mathf.Clamp(index*2,0,normal.Length-1)];foreach(var item in set.items)appearance.Equip(item);
        var matches=items.Where(i=>i!=null&&i.equipType==EquipmentType.Weapon&&i.weaponType==inventoryWeapons[index]&&i.rarity!=ItemRarity.Mechanization&&i.previewSprite!=null).OrderBy(i=>i.id).ToArray();
        var selected=matches.Where(i=>!i.itemName.Contains("나무")).ElementAtOrDefault(index)??matches.Last();appearance.Equip(selected);controller.currentWeapon=weapons[index];
        manifest.parts[Mathf.Clamp(part,0,manifest.parts.Count-1)].equipment=set.items.Where(i=>i!=null).Select(i=>i.itemName).Concat(new[]{selected.itemName}).ToArray();
    }
    static void EquipMachine(int count, InventoryWeaponType weaponType)
    {
        var set=sets.First(s=>s.name.StartsWith("4기사")&&s.items.Count(i=>i!=null&&i.rarity==ItemRarity.Mechanization)==4);
        var types=new[]{EquipmentType.Head,EquipmentType.Body,EquipmentType.Hand,EquipmentType.Foot,EquipmentType.Weapon};
        var machineItems=types.Select(type=>type==EquipmentType.Weapon
            ?items.First(i=>i!=null&&i.equipType==type&&i.rarity==ItemRarity.Mechanization&&i.weaponType==weaponType&&i.itemName=="제로 커터 기계낫"&&i.previewSprite!=null)
            :set.items.First(i=>i!=null&&i.equipType==type)).ToArray();
        for(int i=0;i<count;i++)appearance.Equip(machineItems[i]);
        if(count==5)controller.currentWeapon=WeaponType.Scythe;
        manifest.parts[part].equipment=machineItems.Take(count).Select(i=>i.itemName).ToArray();
    }
    // The same restore -> animation -> equipment order used by normal gameplay.
    static void SamplePose(AnimationClip clip,float time)
    {
        Call(appearance,"Update");
        clip.SampleAnimation(animator.gameObject,time);
        var visual=(EquipmentVisualState)typeof(PlayerAppearance).GetField("visualState",F).GetValue(appearance);
        var sprites=appearance.GetComponentsInChildren<SpriteRenderer>(true);
        var before=sprites.ToDictionary(r=>r,r=>r.transform.position);
        var sword=sprites.First(r=>r.name=="Sword");var item=visual.ItemFor("Sword");
        float angle=sword.transform.localEulerAngles.z;
        float rest=item.previewSprite!=null&&(item.previewSprite.name=="나무 검"||item.previewSprite.name=="나무 단검")?0:EquipmentVisualState.WeaponRestAngle(item.weaponType);
        Call(appearance,"LateUpdate");
        if(Mathf.Abs(Mathf.DeltaAngle(angle+rest,sword.transform.localEulerAngles.z))>.01f)throw new Exception("Incorrect captured weapon rest rotation");
        float maxError=0;
        foreach(var sr in sprites)
        {
            var equipped=visual.ItemFor(sr.name);var adjustment=equipped?.visualAdjustments?.Find(a=>a.part==sr.name);
            if(adjustment==null)continue;
            var expected=before[sr]+appearance.transform.TransformVector(adjustment.positionOffset);
            maxError=Mathf.Max(maxError,Vector3.Distance(expected,sr.transform.position));
        }
        if(maxError>.0001f)throw new Exception("Incorrect captured equipment position offset: "+maxError);
        if(frame%15==0)File.AppendAllText(W+"/equipment-pose-audit.tsv",$"{manifest.parts[part].name}\t{frame}\t{item.itemName}\t{angle:F3}\t{rest:F3}\t{sword.transform.localEulerAngles.z:F3}\t{maxError:F6}\t{visual.Items.Count(i=>i.rarity==ItemRarity.Mechanization)}\n");
    }
    static void Begin()
    {
        part++;frame=0;if(part>=manifest.parts.Count){Finish();return;}
        EquipBase(part<4?part:0);if(manifest.parts[part].machineCount==5)EquipMachine(5,InventoryWeaponType.Scythe);Directory.CreateDirectory(W+"/player/"+manifest.parts[part].name);
        foreach(string field in new[]{"machineAmount","redAmount","tension","zoomAmount"})typeof(PlayerStressScreenFX).GetField(field,F)?.SetValue(stress,0f);
        status.isMeditating=false;if(manifest.parts[part].name=="bpm"){status.currentBpm=190;status.bpmLocked=false;}
        stress.previewMachineCount=0;stress.previewBpm=manifest.parts[part].name=="bpm"?190:105;Call(stress,"Update");
        if(combat!=null)combat.PreviewAttack(WeaponType.Sword,Vector2.zero,1,-1);
    }
    static void Update()
    {
        try
        {
            if(EditorApplication.timeSinceStartup-launched>240){errors.Add("Capture timeout");Finish();return;}
            if(!EditorApplication.isPlaying)return;
            Time.timeScale=1;EditorApplication.isPaused=false;
            if(!initialized){initialized=true;Initialize();return;}
            if(lastGameFrame==Time.frameCount)return;lastGameFrame=Time.frameCount;
            if(warmup>0){warmup--;return;}
            if(part<0){Begin();return;}if(part>=manifest.parts.Count)return;
            var shot=manifest.parts[part];float t=frame/30f;int count=shot.machineCount;float bpm=105;
            if(shot.name=="bpm")
            {
                status.isMeditating=t>=1.1f&&t<4.3f;
                bpm=status.currentBpm; // Real PlayerStatus decay and meditation, not a fabricated numeric ramp.
            }
            typeof(EndingManager).GetField("debugMachineCount",F).SetValue(EndingManager.Instance,count);
            status.currentBpm=bpm;status.bpmLocked=shot.name!="bpm";status.bpmLockTimer=9999;
            stress.previewMachineCount=count;stress.previewBpm=bpm;
            controller.transform.position=home;
            var idle=clips.First(c=>c.name=="Player_Idle");AnimationClip clip=idle;float poseTime=Mathf.Repeat(t,idle.length);
            if(shot.name.StartsWith("gear")&&t>=.35f&&t<1.85f)
            {clip=clips.First(c=>c.name==PlayerController.WeaponAttackClipName(controller.currentWeapon));poseTime=Mathf.Min(t-.35f,clip.length);}
            if(shot.name=="bpm"&&t>=1.1f&&t<4.58f)
            {
                string name=t<1.7f?"Start":t<4.3f?"Loop":"End";
                clip=AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animations/1/Player/Player_Meditation"+name+".anim");
                if(clip==null)throw new Exception("Missing original meditation clip: "+name);
                poseTime=t<1.7f?t-1.1f:t<4.3f?Mathf.Repeat(t-1.7f,clip.length):Mathf.Min(t-4.3f,clip.length);
            }
            SamplePose(clip,poseTime);
            if(shot.name=="bpm"&&frame%15==0)File.AppendAllText(W+"/meditation-audit.tsv",$"{frame}\t{t:F3}\t{clip.name}\t{status.currentBpm:F3}\t{status.isMeditating}\n");
            if(shot.name.StartsWith("gear")&&clip!=idle&&combat!=null)combat.PreviewAttack(controller.currentWeapon,controller.transform.position,1,poseTime);
            else if(combat!=null)combat.PreviewAttack(WeaponType.Sword,Vector2.zero,1,-1);
            Call(ui,"UpdateUI");
            if(ui.machineBpmImages.Count(i=>i!=null&&i.gameObject.activeSelf)!=count)throw new Exception("Machine heart UI count mismatch");
            var heartbeat=HeartbeatAudio.Instance;
            if(heartbeat!=null)foreach(string key in new[]{"sourceA","sourceB"})
            {
                var audio=typeof(HeartbeatAudio).GetField(key,F)?.GetValue(heartbeat) as AudioSource;if(audio==null)continue;
                float previous=beatTimes.TryGetValue(audio,out float p)?p:-1;
                if(audio.isPlaying&&audio.clip!=null&&(previous<0||audio.time<previous-.02f))
                {
                    bool machine=count>=heartbeat.machineHeartCount;bool second=key=="sourceB";
                    shot.beats.Add(new Beat{time=t,asset=AssetDatabase.GetAssetPath(audio.clip),volume=audio.volume,pitch=audio.pitch,
                        start=machine?(second?heartbeat.machineSecondBeatStartTime:heartbeat.machineBeatStartTime):(second?heartbeat.secondBeatStartTime:heartbeat.beatStartTime),
                        length=machine?(second?heartbeat.machineSecondBeatLength:heartbeat.machineBeatLength):(second?heartbeat.secondBeatLength:heartbeat.beatLength)});
                }
                beatTimes[audio]=audio.isPlaying?audio.time:-1;
            }
            foreach(var cv in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))if(cv.enabled&&cv.isRootCanvas)
            {
                // Offscreen Camera.Render omits screen-overlay UI in batch mode. Render the
                // original widgets as a pixel-aligned world canvas in front of the camera.
                float h=cv.name.Contains("Stress")?720:1080;float w=h*16/9;
                cv.renderMode=RenderMode.WorldSpace;cv.worldCamera=camera;
                var rect=cv.transform as RectTransform;rect.SetParent(null,true);rect.sizeDelta=new Vector2(w,h);
                rect.position=camera.transform.position+Vector3.forward;rect.rotation=Quaternion.identity;
                rect.localScale=Vector3.one*(camera.orthographicSize*2/h);
                cv.overrideSorting=true;cv.sortingLayerID=SortingLayer.layers.OrderBy(l=>l.value).Last().id;
                cv.sortingOrder=cv.name.Contains("Stress")?32000:31000;
            }
            Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,1280,720),0,0);pixels.Apply();RenderTexture.active=null;
            if(frame==0)File.AppendAllText(W+"/canvas-audit.txt",shot.name+"\n"+string.Join("\n",UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Select(c=>$"{c.name} enabled={c.enabled} mode={c.renderMode} scale={c.scaleFactor} rect={(c.transform as RectTransform)?.rect} camera={c.worldCamera?.name}"))+"\n");
            File.WriteAllBytes(W+"/player/"+shot.name+"/"+frame.ToString("D4")+".png",pixels.EncodeToPNG());
            if(frame==45&&part==0)
            {
                var points=new List<Vector2>();foreach(var image in ui.baseBpmImages.Concat(ui.machineBpmImages).Where(i=>i!=null))
                {var corners=new Vector3[4];image.rectTransform.GetWorldCorners(corners);points.AddRange(corners.Select(p=>RectTransformUtility.WorldToScreenPoint(camera,p)));}
                float x=points.Min(p=>p.x),y=points.Min(p=>p.y),right=points.Max(p=>p.x),top=points.Max(p=>p.y);
                manifest.heartRect=new[]{x,720-top,right-x,top-y};
                if(x<0||y<0||right>1281||top>721||right-x<50)throw new Exception("Heart UI capture outside frame");
            }
            if(frame%30==0)File.AppendAllText(W+"/player-ui-audit.tsv",$"{shot.name}\t{frame}\t{bpm:F1}\t{count}\t{ui.machineBpmImages.Count(i=>i!=null&&i.gameObject.activeSelf)}\t{stress.CurrentMechanizationRed:F4}\t{stress.CurrentNoiseLevel:F4}\n");
            frame++;if(frame>=shot.frames)Begin();
        }
        catch(Exception e){errors.Add(e.ToString());Finish();}
    }
    static void Finish()
    {
        EditorApplication.update-=Update;Application.logMessageReceived-=Log;Time.captureFramerate=0;
        Directory.CreateDirectory(W);File.WriteAllText(W+"/player-manifest.json",JsonUtility.ToJson(manifest,true));
        File.WriteAllText(W+"/player-capture-result.txt",(errors.Count==0?"PASS":"FAIL")+"\n"+string.Join("\n",errors));
        EditorApplication.Exit(errors.Count==0?0:1);
    }
}
