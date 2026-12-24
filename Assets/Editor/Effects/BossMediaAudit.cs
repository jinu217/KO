using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Manual verification: sample the same visible rig and FX path used by the gallery.
public static class BossMediaAudit
{
    const BindingFlags F=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static void Set(object entry,string name,object value)=>entry.GetType().GetField(name,F).SetValue(entry,value);
    [MenuItem("Tools/Bosses/Audit All Motion Audio and Effects")]
    public static void Run()
    {
        BossAudioSetup.Run();int clips=0,frames=0,events=0,scenes=0;
        foreach(var path in Directory.GetFiles("Assets/Scenes","*.unity",SearchOption.AllDirectories).Where(p=>!p.Contains("EX_Scene")))
        {
            EditorSceneManager.OpenScene(path);scenes++;
        }
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var gallery=ScriptableObject.CreateInstance<BossAnimationGallery>();
        var type=typeof(BossAnimationGallery).GetNestedType("Entry",BindingFlags.NonPublic);
        CombatFXScenePreview.ExternalClockActive=true;Stage5MainBossPathPreview.ExternalClockActive=true;
        AnimationMode.StartAnimationMode();
        try
        {
            for(int stage=1;stage<=5;stage++)foreach(bool main in new[]{false,true})
            {
                var root=PrefabUtility.InstantiatePrefab(BossAnimationPreviewAssets.Load(stage,main)) as GameObject;
                var animator=root.GetComponentInChildren<Animator>(true);animator.fireEvents=false;
                var template=AssetDatabase.LoadAssetAtPath<GameObject>(BossAnimationPreviewAssets.SourcePath(stage,main));
                var audio=root.AddComponent<BossAudio>();audio.tracks=template.GetComponent<BossAudio>().tracks;
                int fired=0;audio.Played+=(key,time,duration)=>fired++;
                foreach(var clip in animator.runtimeAnimatorController.animationClips.Distinct())
                {
                    var entry=Activator.CreateInstance(type,true);
                    Set(entry,"stage",stage);Set(entry,"main",main);Set(entry,"actorRoot",root.transform);
                    Set(entry,"animator",animator);Set(entry,"clips",new[]{clip});Set(entry,"displayScale",root.transform.localScale);
                    float previous=-.001f;int before=fired;
                    var track=audio.tracks.FirstOrDefault(t=>t.clip==clip);
                    var times=new SortedSet<float>();
                    for(int f=0;f<=Mathf.CeilToInt(clip.length*12);f++)times.Add(Mathf.Min(f/12f,clip.length));
                    if(track!=null)foreach(var cue in track.cues)
                    {
                        if(cue.time<0||cue.time>clip.length+.01f||cue.duration<0||audio.Clip(cue.sound)==null)throw new Exception("Invalid cue: "+clip.name);
                        times.Add(cue.time);
                    }
                    foreach(float time in times)
                    {
                        clip.SampleAnimation(animator.gameObject,time);Set(entry,"time",time);
                        animator.GetComponent<Stage5MainBossPathPreview>()?.SampleForGallery();
                        typeof(BossAnimationGallery).GetMethod("SampleOrbit",F).Invoke(gallery,new[]{entry});
                        typeof(BossAnimationGallery).GetMethod("SampleEffects",F).Invoke(gallery,new[]{entry});
                        audio.Sample(clip,previous,time,false);previous=time;frames++;
                        foreach(var t in root.GetComponentsInChildren<Transform>(true))
                            if(float.IsNaN(t.position.x)||float.IsInfinity(t.position.y))throw new Exception("Invalid transform: "+clip.name);
                    }
                    int expected=track!=null?track.cues.Length:0;
                    if(fired-before!=expected)throw new Exception($"Audio crossing count {clip.name}: {fired-before}/{expected}");
                    foreach(string n in new[]{"ClearEffects","ClearOrbit"})typeof(BossAnimationGallery).GetMethod(n,BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new[]{entry});
                    clips++;
                }
                events+=fired;UnityEngine.Object.DestroyImmediate(root);
            }
        }
        finally
        {
            if(AnimationMode.InAnimationMode())AnimationMode.StopAnimationMode();
            CombatFXScenePreview.ExternalClockActive=false;Stage5MainBossPathPreview.ExternalClockActive=false;
            UnityEngine.Object.DestroyImmediate(gallery);
        }
        string result=$"PASS scenes={scenes} bosses=10 clips={clips} sampledFrames={frames} audioEvents={events}\n";
        File.WriteAllText(BossAudioSetup.Output+"/full-media-audit.txt",result);Debug.Log("FULL_MEDIA_AUDIT_COMPLETE "+result);
    }
}
