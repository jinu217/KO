using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Explicit menu/CLI only. Never runs on editor load or asset import.
public static class BossAudioSetup
{
    public static string Output
    {
        get
        {
            var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-bossMediaOutput");
            return i>=0&&i+1<args.Length?args[i+1]:Path.GetFullPath(Path.Combine(Application.dataPath,"../Library/BossMedia"));
        }
    }
    [MenuItem("Tools/Bosses/Apply and Audit Boss Audio %#&F8")]
    public static void Run()
    {
        Directory.CreateDirectory(Output);var report=new System.Text.StringBuilder();
        int bosses=0,tracks=0,cues=0;
        for(int stage=1;stage<=5;stage++)foreach(bool main in new[]{false,true})
        {
            string path=BossAnimationPreviewAssets.SourcePath(stage,main);
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var fx=root.GetComponentInChildren<BossEffects>(true);
                var driver=root.GetComponentInChildren<BossClipEffects>(true);
                var trail=root.GetComponentInChildren<BossWeaponSlashTrail>(true);
                var anim=root.GetComponentInChildren<Animator>(true);
                var audio=root.GetComponent<BossAudio>()??root.AddComponent<BossAudio>();
                audio.stage=stage;audio.mainBoss=main;audio.animator=anim;
                var list=new List<BossAudio.Track>();
                foreach(var clip in anim.runtimeAnimatorController.animationClips.Distinct())
                {
                    string n=clip.name.ToLowerInvariant();var keys=new List<BossAudio.Cue>();
                    // These are driven by their actual gameplay transition, not the visual charge sheet.
                    if(n.Contains("groggy")||n.Contains("desiresuccess")||n.Contains("dead")||n.Contains("death"))continue;
                    var raw=driver!=null?driver.Find(clip):null;
                    if(raw!=null && BossMotionFXSettings.Applies(fx,clip))
                        raw=(BossClipEffects.Track)typeof(BossClipEffects).GetMethod("MotionTrack",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(driver,new object[]{raw});
                    Action<float,string,float> add=(time,sound,duration)=>
                    {
                        if(string.IsNullOrEmpty(sound)||time<0||time>clip.length+.01f)return;
                        // Multiple visual layers at one contact produce a single sound per class.
                        if(keys.Any(k=>Mathf.Abs(k.time-time)<.1f&&k.sound==sound))return;
                        keys.Add(new BossAudio.Cue{time=Mathf.Clamp(time,0,clip.length),sound=sound,duration=duration});
                    };
                    var windows=trail!=null?Array.Find(trail.tracks,t=>t.clip==clip):null;
                    bool orbit=main&&stage==5&&n.Contains("skill1");
                    var impacts=new List<float>();
                    for(int ordinal=0;ordinal<24;ordinal++)
                    { if(fx.TryMotionImpact(clip,ordinal,out float time))impacts.Add(time);else break; }
                    bool authored=impacts.Count>0;
                    if(raw!=null)foreach(var cue in raw.cues)
                    {
                        string sound=null;
                        if(cue.style==BossClipEffects.Style.Buff)
                        {
                            if(main&&stage==4)continue; // fists have their own contact sounds.
                            sound=stage==5?"TimeBuff":"Buff";
                        }
                        else if(cue.style==BossClipEffects.Style.Sand)
                        {
                            if(cue.footLanding)continue; // no landing sound requested.
                            sound="GroundSlam";
                        }
                        else if(cue.style==BossClipEffects.Style.Dash)
                        {
                            if(main&&stage==4&&n.Contains("skill4"))continue; // one sound per weaving foot plant.
                            sound="Dash2x";
                        }
                        else if(cue.style<=BossClipEffects.Style.Punch && !orbit && !(main&&stage==4))
                        {
                            if(authored)continue;
                            sound=AttackSound(stage,main,clip,cue);
                        }
                        if(sound!=null)add(cue.time,sound,cue.duration);
                    }
                    if(authored&&!orbit&&!(main&&stage==4))foreach(float impact in impacts)
                    {
                        var near=raw?.cues.Where(q=>q.style<=BossClipEffects.Style.Punch).OrderBy(q=>Mathf.Abs(q.time-impact)).FirstOrDefault();
                        add(impact,AttackSound(stage,main,clip,near),0);
                    }
                    if(!authored && raw==null && windows!=null&&!orbit&&!(main&&stage==4))foreach(var window in windows.windows)
                    {
                        var near=raw?.cues.Where(q=>q.style<=BossClipEffects.Style.Punch).OrderBy(q=>Mathf.Abs(q.time-window.x)).FirstOrDefault();
                        add(window.x,AttackSound(stage,main,clip,near),window.y-window.x);
                    }
                    // Motion clips that implement special/charge actions outside normal hit data.
                    if(n.Contains("dskill")&&!n.Contains("success")&&!keys.Any(k=>k.sound=="Buff"||k.sound=="TimeBuff"))add(.05f,stage==5?"TimeBuff":"Buff",0);
                    if(main&&stage==5&&n=="mainboss5_skill5")add(0,"SwordPower",0);
                    if(stage==5&&!main&&n.Contains("skill2"))
                    { add(.72f,"Mid5Grab",0); }
                    if(stage==4&&!main&&n.Contains("skill2"))
                    { add(.55f,"ScytheGrab",0); }
                    if(!keys.Any()&&(n.Contains("buff")||n.Contains("charge")))add(.05f,stage==5?"TimeBuff":"Buff",0);
                    var owner=root.GetComponent<MidBossController>();
                    int skillIndex=SkillIndex(stage,main,clip.name);
                    var skill=skillIndex<0?owner.data.basicAttack:skillIndex<owner.data.skills.Count?owner.data.skills[skillIndex]:null;
                    if(skill!=null && (n.Contains("skill")||n.Contains("attack")||n.Contains("combo")||n.Contains("dash")||n.Contains("buff")))
                    {
                        if(skill.skillType==BossSkillType.Buff && !(main&&stage==4&&skillIndex==2)
                            && !keys.Any(k=>k.sound=="Buff"||k.sound=="TimeBuff"))
                            add(Mathf.Min(skill.preDelay,clip.length*.5f),stage==5?"TimeBuff":"Buff",0);
                        if(skill.skillType!=BossSkillType.Buff && !orbit && !(main&&stage==4))
                        {
                            bool authoredMovement=keys.Any(k=>k.sound=="Dash2x");
                            float clock=skill.preDelay;
                            foreach(var step in skill.active.attackSteps)
                            {
                                clock+=step.preDelay;
                                if(!authoredMovement && (step.actionType==BossActionType.DashAttack || step.actionType==BossActionType.MoveForward)&&step.duration>0)
                                {
                                    float from=clock,to=clock+step.duration;
                                    if(BossEffects.TryMovementWindow(clip,step.actionType,out float begin,out float end)){from=begin;to=end;}
                                    keys.RemoveAll(k=>k.sound=="Dash2x"&&Mathf.Abs(k.time-from)<.35f);
                                    if(from<clip.length)add(from,"Dash2x",Mathf.Min(to,clip.length)-from);
                                }
                                if(step.actionType==BossActionType.PersistentHitbox && step.duration>0)
                                {
                                    float begin=impacts.Count>0?impacts[0]:clock;
                                    float stride=Resources.Load<AudioClip>("Audio/Boss/Spin").length*.85f;
                                    for(float t=begin;t<Mathf.Min(begin+step.duration,clip.length);t+=stride)add(t,"Spin",0);
                                }
                                clock+=(step.actionType==BossActionType.MeleeAttack?Mathf.Max(0,step.attackCount-1)*step.interval:step.duration)+step.postDelay;
                            }
                        }
                    }
                    // Rotation sheets can have one cue per visual segment. A sound already containing
                    // several sweeps must not be stacked at every 0.15 second segment boundary.
                    float spinEnd=-1;
                    foreach(var k in keys.Where(k=>k.sound=="Spin").OrderBy(k=>k.time).ToArray())
                    {
                        if(k.time<spinEnd-.01f)keys.Remove(k);
                        else spinEnd=k.time+Resources.Load<AudioClip>("Audio/Boss/Spin").length*.85f;
                    }
                    if(keys.Count>0)
                    {
                        if(main && (stage==1||stage==3))
                            foreach(var dash in keys.Where(k=>k.sound=="Dash2x").ToArray())
                                if(n.Contains("skill2")||n.Contains("skill3")&&dash.time<1f||stage==1&&n.Contains("skill4"))
                                    add(dash.time,"DashSlash",0);
                        var t=new BossAudio.Track{clip=clip,cues=keys.OrderBy(k=>k.time).ToArray()};list.Add(t);
                        foreach(var k in t.cues)
                        {
                            var sound=Resources.Load<AudioClip>("Audio/Boss/"+k.sound);
                            if(sound==null||sound.length<=0)throw new Exception("Missing audio "+k.sound);
                            report.AppendLine($"{stage}\t{main}\t{clip.name}\t{k.time:F4}\t{k.duration:F4}\t{k.sound}");
                        }
                        tracks++;cues+=keys.Count;
                    }
                }
                audio.tracks=list.ToArray();PrefabUtility.SaveAsPrefabAsset(root,path);bosses++;
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        AssetDatabase.SaveAssets();File.WriteAllText(Output+"/audio-cues.tsv","stage\tmain\tclip\ttime\tduration\tsound\n"+report);
        File.WriteAllText(Output+"/audio-audit.txt",$"PASS bosses={bosses} tracks={tracks} cues={cues}\n");
        Debug.Log($"BOSS_AUDIO_SETUP_COMPLETE bosses={bosses} tracks={tracks} cues={cues}");
    }
    static int SkillIndex(int stage,bool main,string name)
    {
        string n=name.ToLowerInvariant();int index=-1;
        var m=System.Text.RegularExpressions.Regex.Match(n,@"skill([1-9])");
        if(m.Success)index=int.Parse(m.Groups[1].Value)-1;
        if(stage==1&&!main){if(n.Contains("combo3"))index=1;else if(n.Contains("dash"))index=2;else if(n.Contains("buff"))index=0;}
        return BossEffects.ClipSkillIndex(stage,main,name,index);
    }
    static string AttackSound(int stage,bool main,AnimationClip clip,BossClipEffects.Cue cue)
    {
        string n=clip.name.ToLowerInvariant();
        if(stage==3&&main&&n=="mainboss3_skill1")return "Spin";
        if(stage==4&&!main&&n=="midboss4_skill1"&&cue!=null&&cue.time<2)return "Spin";
        if(cue!=null&&cue.style==BossClipEffects.Style.Thrust)return "Thrust";
        bool horizontal=cue!=null&&cue.style==BossClipEffects.Style.Spin&&(stage==1);
        if(cue!=null&&cue.style==BossClipEffects.Style.Spin&&!horizontal)return "Spin";
        if(n.Contains("dash")||n.Contains("rush")||n.Contains("skill5")&&main&&stage==5)return "DashSlash";
        if(stage<=2&&(!main||stage==2))return cue!=null&&cue.style==BossClipEffects.Style.Down?"SwingHeavy":"SwingNormal";
        if(stage==4&&!main)return cue!=null&&cue.style==BossClipEffects.Style.Down?"SwingHeavy":"Spin";
        if(cue!=null&&cue.style==BossClipEffects.Style.Down)return "HeavySlash";
        return "LightSlash";
    }
}
