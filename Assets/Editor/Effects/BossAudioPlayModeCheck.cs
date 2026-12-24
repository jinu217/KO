using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// Explicit CLI-only runtime check. Never registers editor callbacks on load.
public static class BossAudioPlayModeCheck
{
    class Request {public GameObject root;public Animator animator;public BossAudio audio;public AnimationClip clip;public string state;}
    static readonly List<Request> requests=new List<Request>();
    static readonly List<string> errors=new List<string>();
    static int current=-1,events,liveEvents,editorSearchWarnings;static float started;static double launched;static bool initialized;
    public static void Run()
    {
        if(!Application.isBatchMode)throw new Exception("Run this check only in a disposable CLI project.");
        EditorSceneManager.OpenScene("Assets/Scenes/Stage1/Stage1-6.unity");
        EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        launched=EditorApplication.timeSinceStartup;
        Application.logMessageReceived+=Log;EditorApplication.update+=Update;
        EditorApplication.isPlaying=true;
    }
    static void Log(string message,string stack,LogType type)
    {
        if((type==LogType.Exception||type==LogType.Error)&&stack.Contains("UnityEditor.Search.SearchDatabase")){editorSearchWarnings++;return;}
        if(type==LogType.Exception||type==LogType.Error)errors.Add(message+"\n"+stack);
    }
    static void States(AnimatorStateMachine sm,string path,List<(string,AnimationClip)> output)
    {
        foreach(var state in sm.states)if(state.state.motion is AnimationClip clip)output.Add((path+state.state.name,clip));
        foreach(var child in sm.stateMachines)States(child.stateMachine,path+child.stateMachine.name+".",output);
    }
    static void Initialize()
    {
        foreach(var b in UnityEngine.Object.FindObjectsByType<MidBossController>(FindObjectsSortMode.None))b.gameObject.SetActive(false);
        for(int stage=1;stage<=5;stage++)foreach(bool main in new[]{false,true})
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(BossAnimationPreviewAssets.SourcePath(stage,main));
            var root=UnityEngine.Object.Instantiate(prefab,new Vector3(1000+stage*100,0,0),Quaternion.identity);
            foreach(var b in root.GetComponentsInChildren<MonoBehaviour>(true))if(b is EnemyController||b is MidBossController||b.GetType().Name.Contains("Desire"))b.enabled=false;
            foreach(var rb in root.GetComponentsInChildren<Rigidbody2D>())rb.constraints=RigidbodyConstraints2D.FreezeAll;
            var audio=root.GetComponent<BossAudio>();var animator=audio.animator;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            animator.speed=1;animator.fireEvents=false;
            audio.Played+=(key,time,duration)=>
            {
                events++;if(root.GetComponents<AudioSource>().Any(s=>s.isPlaying&&s.outputAudioMixerGroup!=null))liveEvents++;
            };
            // Isolate source playback from AI-driven conditional transitions. These controllers
            // exist only in memory; gameplay controllers and saved prefab references stay intact.
            var controller=new AnimatorController();controller.AddLayer("Base Layer");
            foreach(var track in audio.tracks){var state=controller.layers[0].stateMachine.AddState(track.clip.name);state.motion=track.clip;}
            animator.runtimeAnimatorController=controller;animator.Rebind();
            foreach(var track in audio.tracks)
            {
                requests.Add(new Request{root=root,animator=animator,audio=audio,clip=track.clip,state="Base Layer."+track.clip.name});
            }
            root.SetActive(false);
        }
        Time.timeScale=4;Next();
    }
    static void Next()
    {
        if(current>=0)
        {
            var old=requests[current];old.root.SetActive(false);
            if(old.root.GetComponents<AudioSource>().Any(s=>s.isPlaying))errors.Add("Audio survived disable: "+old.clip.name);
        }
        current++;
        if(current>=requests.Count){Finish();return;}
        var r=requests[current];r.root.SetActive(true);r.animator.Play(r.state,0,0);r.animator.Update(0);started=Time.time;
    }
    static void Update()
    {
        try
        {
            if(EditorApplication.timeSinceStartup-launched>180){errors.Add("PlayMode check timed out");Finish();return;}
            if(!EditorApplication.isPlaying)return;
            Time.timeScale=4;EditorApplication.isPaused=false;
            if(!initialized){initialized=true;Initialize();return;}
            if(current>=0&&current<requests.Count&&Time.time-started>requests[current].clip.length+.15f)Next();
        }
        catch(Exception e){errors.Add(e.ToString());Finish();}
    }
    static void Finish()
    {
        EditorApplication.update-=Update;Application.logMessageReceived-=Log;
        int expected=requests.Sum(r=>r.audio.tracks.First(t=>t.clip==r.clip).cues.Length);
        if(events!=expected||liveEvents!=events)errors.Add($"Active routed playback {liveEvents}/{events}, expected {expected}");
        string report=$"{(errors.Count==0?"PASS":"FAIL")} PlayMode tracks={requests.Count} events={events} activeRoutedEvents={liveEvents} expected={expected}\nEditor search index warnings (not gameplay): {editorSearchWarnings}\n"+string.Join("\n",errors);
        File.WriteAllText(BossAudioSetup.Output+"/playmode-audit.txt",report);Debug.Log(report);
        EditorApplication.Exit(errors.Count==0?0:1);
    }
}
