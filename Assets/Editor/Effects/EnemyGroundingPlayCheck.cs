using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// Explicit disposable-project physics check against real flat colliders.
public static class EnemyGroundingPlayCheck
{
    class Actor {public string path;public GameObject root;public Collider2D collider;public SpriteRenderer[] feet;public float x,floor;public bool sceneActor;}
    static readonly List<Actor> actors=new List<Actor>();static readonly List<string> errors=new List<string>();
    static bool initialized;static float started;static double launched;
    public static void Run()
    {
        if(!Application.isBatchMode)throw new Exception("Disposable CLI project required.");
        EditorSceneManager.OpenScene("Assets/Scenes/Stage1/Stage1-6.unity");
        EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        launched=EditorApplication.timeSinceStartup;Application.logMessageReceived+=Log;EditorApplication.update+=Update;EditorApplication.isPlaying=true;
    }
    public static void ApplyAndRun(){EnemyGroundingCalibration.Apply();Run();}
    public static void OverrideAndRun(){EnemyGroundingCalibration.ApplySceneOverrides();Run();}
    static void Log(string message,string stack,LogType type)
    {if((type==LogType.Exception||type==LogType.Error)&&!stack.Contains("UnityEditor.Search.SearchDatabase"))errors.Add(message+"\n"+stack);}
    static void Initialize()
    {
        foreach(var b in UnityEngine.Object.FindObjectsByType<MidBossController>(FindObjectsSortMode.None))
        {
            if(b is Stage1_MainBoss)
            {
                foreach(var c in b.GetComponents<MonoBehaviour>())if(c is MidBossController||c.GetType().Name.Contains("Desire")){c.StopAllCoroutines();c.enabled=false;}
                var anim=b.GetComponentInChildren<Animator>(true);anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;anim.fireEvents=false;
                b.GetComponent<Rigidbody2D>().constraints=RigidbodyConstraints2D.FreezePositionX|RigidbodyConstraints2D.FreezeRotation;
                actors.Add(new Actor{path="Scene:Stage1-6",root=b.gameObject,collider=b.GetComponents<Collider2D>().First(c=>!c.isTrigger),feet=anim.GetComponentsInChildren<SpriteRenderer>(true).Where(s=>s.name.StartsWith("Foot")&&s.sprite!=null&&s.enabled).ToArray(),x=b.transform.position.x,sceneActor=true});
            }
            else b.gameObject.SetActive(false);
        }
        foreach(var m in UnityEngine.Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None))m.gameObject.SetActive(false);
        foreach(var d in UnityEngine.Object.FindObjectsByType<MainBossDialogueController>(FindObjectsSortMode.None)){d.StopAllCoroutines();d.enabled=false;}
        int i=0;
        foreach(string path in EnemyGroundingCalibration.Paths())
        {
            var root=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path),new Vector3(1000+i*8,9,0),Quaternion.identity);
            foreach(var b in root.GetComponentsInChildren<MonoBehaviour>(true))if(b is EnemyController||b is MidBossController||b.GetType().Name.Contains("Desire")){b.StopAllCoroutines();b.enabled=false;}
            var col=root.GetComponents<Collider2D>().First(c=>!c.isTrigger);var rb=root.GetComponent<Rigidbody2D>();
            if(rb.bodyType!=RigidbodyType2D.Dynamic)throw new Exception("Non-dynamic gameplay body: "+path);
            rb.constraints=RigidbodyConstraints2D.FreezePositionX|RigidbodyConstraints2D.FreezeRotation;
            if(rb.gravityScale<=0)throw new Exception("Non-gravity gameplay body: "+path);
            var boss=root.GetComponent<MidBossController>();var mob=root.GetComponent<EnemyController>();int mask=boss!=null?boss.wallLayer.value:mob.groundLayer.value;
            int layer=Enumerable.Range(0,32).First(n=>(mask&(1<<n))!=0);
            var ground=new GameObject("Flat floor "+i);ground.layer=layer;ground.transform.position=new Vector3(1000+i*8,-.5f,0);
            var box=ground.AddComponent<BoxCollider2D>();box.size=new Vector2(7,1);
            var animator=root.GetComponentInChildren<Animator>(true);animator.fireEvents=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            var idle=animator.runtimeAnimatorController.animationClips.First(c=>c.name.ToLowerInvariant().Contains("idle"));
            var controller=new AnimatorController();controller.AddLayer("Base Layer");var state=controller.layers[0].stateMachine.AddState("Idle");state.motion=idle;animator.runtimeAnimatorController=controller;animator.Rebind();animator.Play("Base Layer.Idle");
            actors.Add(new Actor{path=path,root=root,collider=col,feet=animator.GetComponentsInChildren<SpriteRenderer>(true).Where(s=>s.name.StartsWith("Foot")&&s.sprite!=null&&s.enabled).ToArray(),x=1000+i*8});i++;
        }
        Physics2D.SyncTransforms();started=Time.time;
    }
    static void Update()
    {
        try
        {
            if(EditorApplication.timeSinceStartup-launched>100){errors.Add("Physics check timeout");Finish();return;}
            if(!EditorApplication.isPlaying)return;Time.timeScale=1;EditorApplication.isPaused=false;
            if(!initialized){initialized=true;Initialize();return;}
            if(Time.time-started>2.5f){Capture();Finish();}
        }
        catch(Exception e){errors.Add(e.ToString());Finish();}
    }
    static void Capture()
    {
        Directory.CreateDirectory(BossAudioSetup.Output+"/contacts");var rows=new System.Text.StringBuilder("prefab\tfootY\tcolliderBottomY\tvelocityY\n");
        var cam=new GameObject("Contact review camera").AddComponent<Camera>();cam.orthographic=true;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.065f,.07f,.08f);cam.aspect=1.5f;
        var rt=new RenderTexture(480,320,24);cam.targetTexture=rt;var pixels=new Texture2D(480,320,TextureFormat.RGB24,false);
        var groundArt=new GameObject("Contact review floor").AddComponent<SpriteRenderer>();groundArt.sprite=Sprite.Create(Texture2D.whiteTexture,new Rect(0,0,1,1),Vector2.one*.5f,1);groundArt.color=new Color(.22f,.23f,.25f);groundArt.sortingOrder=-20000;groundArt.transform.localScale=new Vector3(8,1,1);
        foreach(var a in actors)foreach(var sr in a.root.GetComponentsInChildren<SpriteRenderer>(true))sr.forceRenderingOff=true;
        foreach(var a in actors)
        {
            if(a.sceneActor)
            {
                var b=a.collider.bounds;var hit=Physics2D.Raycast(new Vector2(b.center.x,b.min.y+.05f),Vector2.down,.2f,a.root.GetComponent<MidBossController>().wallLayer);
                if(hit.collider==null)throw new Exception("Scene boss is not grounded");a.floor=hit.point.y;
            }
            float foot=a.feet.Min(f=>BossEffects.VisibleBounds(f).min.y);float velocity=a.root.GetComponent<Rigidbody2D>().linearVelocity.y;
            float overlap=foot-a.floor;rows.AppendLine($"{a.path}\t{overlap:F5}\t{a.collider.bounds.min.y-a.floor:F5}\t{velocity:F5}");
            float target=a.root.GetComponent<MidBossController>()!=null?-.06f:-.025f;
            if(Mathf.Abs(overlap-target)>.03f||Mathf.Abs(velocity)>.02f)errors.Add($"Unsettled/nonuniform feet {a.path}: y={overlap:F4} velocity={velocity:F3}");
            foreach(var sr in a.root.GetComponentsInChildren<SpriteRenderer>(true))sr.forceRenderingOff=false;
            float height=a.collider.bounds.size.y;cam.orthographicSize=Mathf.Max(1.2f,height*.7f);cam.transform.position=new Vector3(a.x,a.floor+height*.43f,-20);groundArt.transform.position=new Vector3(a.x,a.floor-.5f,0);
            cam.Render();RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,480,320),0,0);pixels.Apply();RenderTexture.active=null;
            File.WriteAllBytes(BossAudioSetup.Output+"/contacts/"+Path.GetFileNameWithoutExtension(a.path)+".png",pixels.EncodeToPNG());
            foreach(var sr in a.root.GetComponentsInChildren<SpriteRenderer>(true))sr.forceRenderingOff=true;
        }
        File.WriteAllText(BossAudioSetup.Output+"/grounding-physics.tsv",rows.ToString());
    }
    static void Finish()
    {
        EditorApplication.update-=Update;Application.logMessageReceived-=Log;
        File.WriteAllText(BossAudioSetup.Output+"/grounding-physics-result.txt",$"{(errors.Count==0?"PASS":"FAIL")} actors={actors.Count}\n"+string.Join("\n",errors));
        EditorApplication.Exit(errors.Count==0?0:1);
    }
}
