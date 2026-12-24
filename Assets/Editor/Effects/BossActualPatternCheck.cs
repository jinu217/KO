using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Explicit CLI integration check using the unchanged gameplay controllers and ExecuteSkill.
public static class BossActualPatternCheck
{
    const BindingFlags F=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly;
    class Request {public int stage,index;public bool main;}
    static readonly List<Request> requests=new List<Request>();static readonly List<string> errors=new List<string>();
    static readonly System.Text.StringBuilder rows=new System.Text.StringBuilder("stage\tmain\tskill\tduration\taudioCues\thitQueries\tdeltaX\n");
    static PlayerController player;static MidBossController boss;static Vector3 home;static int current=-1,sounds,hits,worldFrames;
    static float started,finished=-1,settle;static bool initialized,pending;static double launched;
    static FieldInfo Field(object o,string name){for(var t=o.GetType();t!=null;t=t.BaseType){var f=t.GetField(name,F);if(f!=null)return f;}return null;}
    static void Set(object o,string n,object v)=>Field(o,n)?.SetValue(o,v);
    static object Get(object o,string n)=>Field(o,n)?.GetValue(o);
    static MethodInfo Method(object o,string name){for(var t=o.GetType();t!=null;t=t.BaseType){var m=t.GetMethod(name,F);if(m!=null)return m;}return null;}
    public static void CaptureThenRun(){BossTrailerCapture.Run();Run();}
    public static void Run()
    {
        if(!Application.isBatchMode)throw new Exception("Disposable CLI project required.");
        EditorSceneManager.OpenScene("Assets/Scenes/Stage1/Stage1-6.unity");
        for(int stage=1;stage<=5;stage++)foreach(bool main in new[]{false,true})
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(BossAnimationPreviewAssets.SourcePath(stage,main));
            for(int index=-1;index<prefab.GetComponent<MidBossController>().data.skills.Count;index++)requests.Add(new Request{stage=stage,main=main,index=index});
        }
        EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        launched=EditorApplication.timeSinceStartup;Application.logMessageReceived+=Log;
        BossSkillExecutor.HitboxObserved+=Hit;EditorApplication.update+=Update;EditorApplication.isPlaying=true;
    }
    static void Log(string message,string stack,LogType type)
    {if((type==LogType.Exception||type==LogType.Error)&&!stack.Contains("UnityEditor.Search.SearchDatabase"))errors.Add(message+"\n"+stack);}
    static void Hit(IBossSkillContext context,BossAttackStepData step,Vector2 center,Collider2D collider){if(boss!=null&&context.BossTransform==boss.transform)hits++;}
    static void Initialize()
    {
        var placed=UnityEngine.Object.FindFirstObjectByType<MidBossController>();home=placed.transform.position;
        foreach(var b in UnityEngine.Object.FindObjectsByType<MidBossController>(FindObjectsSortMode.None))b.gameObject.SetActive(false);
        player=UnityEngine.Object.FindFirstObjectByType<PlayerController>();player.PauseKeyboardControl();
        player.GetComponent<Rigidbody2D>().constraints=RigidbodyConstraints2D.FreezeAll;
        foreach(var d in UnityEngine.Object.FindObjectsByType<MainBossDialogueController>(FindObjectsSortMode.None)){d.StopAllCoroutines();d.enabled=false;}
        Next();
    }
    static void Next()
    {
        if(boss!=null){boss.gameObject.SetActive(false);UnityEngine.Object.Destroy(boss.gameObject);}
        current++;if(current>=requests.Count){Finish();return;}
        var r=requests[current];var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(BossAnimationPreviewAssets.SourcePath(r.stage,r.main));
        boss=UnityEngine.Object.Instantiate(prefab,home,Quaternion.identity).GetComponent<MidBossController>();
        // Awake may bind the rig, but no autonomous cast may start during settling.
        boss.enabled=false;
        boss.data=UnityEngine.Object.Instantiate(boss.data);
        boss.GetComponent<BossAudio>().Played+=(key,t,d)=>sounds++;
        foreach(var c in boss.GetComponents<MonoBehaviour>())if(c.GetType().Name.Contains("Desire")){c.StopAllCoroutines();c.enabled=false;Set(c,"nextUseTime",1000000f);Set(c,"lastUseTime",1000000f);}
        Set(boss,"playEncounterDialogue",false);Set(boss,"dialoguePaused",false);Set(boss,"initialCooldownsApplied",true);
        Set(boss,"playerTransform",player.transform);Set(boss,"currentPhase",3);Set(boss,"shownPhase",3);Set(boss,"currentHp",boss.data.maxHp*.2f);
        Set(boss,"lookDirection",-1);Set(boss,"isChasing",true);Set(boss,"logSkillUsage",false);
        Method(boss,"ApplyFacingDirection")?.Invoke(boss,null);
        var bc=boss.GetComponent<Collider2D>();var pc=player.GetComponent<Collider2D>();
        player.transform.position=home+Vector3.left*3;player.transform.position+=Vector3.up*(bc.bounds.min.y-pc.bounds.min.y+.03f);
        Physics2D.SyncTransforms();sounds=hits=worldFrames=0;finished=-1;pending=true;settle=Time.time+.25f;
    }
    static void Update()
    {
        try
        {
            if(EditorApplication.timeSinceStartup-launched>480){errors.Add("Integration check timeout");Finish();return;}
            if(!EditorApplication.isPlaying)return;Time.timeScale=4;EditorApplication.isPaused=false;
            if(!initialized){initialized=true;Initialize();return;}if(boss==null)return;
            var ps=player.GetComponent<PlayerStatus>();ps.currentHp=100000;ps.currentBpm=91;
            Set(boss,"lastBasicTime",Time.time+100000);Set(boss,"lastSkillTimes",Enumerable.Repeat(Time.time+100000,boss.data.skills.Count).ToArray());
            if(pending)
            {
                if(Time.time<settle)return;pending=false;var r=requests[current];
                boss.enabled=true;boss.StopAllCoroutines();Set(boss,"isAttacking",false);
                var skill=(BossSkillData)Method(boss,r.index<0?"GetBasicAttackData":"GetSkillData").Invoke(boss,r.index<0?null:new object[]{r.index});
                started=Time.time;boss.StartCoroutine((IEnumerator)Method(boss,"ExecuteSkill").Invoke(boss,new object[]{skill,r.index}));
            }
            if(AudioManager.Instance!=null&&AudioManager.Instance.GetComponents<AudioSource>().Any(s=>s.isPlaying&&s.outputAudioMixerGroup!=null&&s.outputAudioMixerGroup.name.Contains("SFX")))worldFrames++;
            bool attacking=(bool)Get(boss,"isAttacking");
            if(!attacking&&finished<0)finished=Time.time;
            if(Time.time-started>45){errors.Add($"Pattern timeout stage {requests[current].stage} main {requests[current].main} skill {requests[current].index}");finished=Time.time-2;}
            if(finished>=0&&Time.time-finished>2)
            {
                var r=requests[current];rows.AppendLine($"{r.stage}\t{r.main}\t{r.index}\t{Time.time-started:F3}\t{sounds}\t{hits}\t{boss.transform.position.x-home.x:F3}");
                File.WriteAllText(BossAudioSetup.Output+"/actual-patterns.tsv",rows.ToString());
                File.WriteAllText(BossAudioSetup.Output+"/actual-pattern-progress.txt",$"{current+1}/{requests.Count}");Next();
            }
        }
        catch(Exception e){errors.Add(e.ToString());Finish();}
    }
    static void Finish()
    {
        EditorApplication.update-=Update;Application.logMessageReceived-=Log;BossSkillExecutor.HitboxObserved-=Hit;
        File.WriteAllText(BossAudioSetup.Output+"/actual-pattern-result.txt",$"{(errors.Count==0?"PASS":"FAIL")} completed={current}/{requests.Count}\n"+string.Join("\n",errors));
        EditorApplication.Exit(errors.Count==0?0:1);
    }
}
