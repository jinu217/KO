using System;
using System.Collections.Generic;
using UnityEngine;

// Sound keys use the same authored animation clock as the reviewed attack effects.
// No AI decisions, animation events or gameplay timing are changed by this component.
[DisallowMultipleComponent, DefaultExecutionOrder(1600)]
public sealed class BossAudio : MonoBehaviour
{
    [Serializable] public class Cue { public float time, duration; public string sound; public float volume = .65f; }
    [Serializable] public class Track { public AnimationClip clip; public Cue[] cues = Array.Empty<Cue>(); }
    public Animator animator;
    public Track[] tracks = Array.Empty<Track>();
    public int stage;
    public bool mainBoss;
    AudioSource oneShot, movement, special;
    UIAudioLibrary library;
    AnimationClip previousClip;
    float previousTime = -1;
    int previousState;
    float movementEnd;
    readonly Dictionary<string,AudioClip> clips = new Dictionary<string,AudioClip>();
    public event Action<string,float,float> Played;
    void Awake() { EnsureSources(); }
    void EnsureSources()
    {
        if (oneShot != null) return;
        library = Resources.Load<UIAudioLibrary>("Audio/UIAudioLibrary");
        oneShot = Source(); movement = Source(); special = Source();
    }
    AudioSource Source()
    {
        var s=gameObject.AddComponent<AudioSource>();s.playOnAwake=false;s.spatialBlend=0;
        if(library!=null)s.outputAudioMixerGroup=library.sfxGroup;
        return s;
    }
    public AudioClip Clip(string key)
    {
        if(!clips.TryGetValue(key,out var clip))clips[key]=clip=Resources.Load<AudioClip>("Audio/Boss/"+key);
        return clip;
    }
    public void Play(string key,float volume=.65f)
    {
        EnsureSources();var clip=Clip(key);if(clip==null)return;
        oneShot.PlayOneShot(clip,volume*(library!=null?library.GetSoundGain(clip):1));Played?.Invoke(key,0,clip.length);
    }
    public void PlayGroggy(float duration)
    {
        EnsureSources();var key=stage==3?"Groggy3":"Groggy5";var clip=Clip(key);
        if(clip==null||duration<=0)return;
        special.Stop();special.clip=clip;special.loop=false;special.pitch=clip.length/duration;
        special.volume=.65f;special.Play();Played?.Invoke(key,0,duration);
    }
    public void StopMovement() { if(movement!=null)movement.Stop(); }
    public void EndGroggy() { if(special!=null)special.Stop(); }
    bool MovementLoop(AnimationClip clip)
    {
        if(!clip.isLooping)return false;
        foreach(var track in tracks)if(track.clip==clip)
        {
            if(track.cues.Length==0)return false;
            foreach(var cue in track.cues)if(cue.sound!="Dash2x")return false;
            return true;
        }
        return false;
    }
    void LateUpdate()
    {
        var boss=GetComponent<MidBossController>();
        if(boss!=null&&boss.IsDead){Stop();return;}
        if(animator==null||!animator.isActiveAndEnabled)return;
        var info=animator.GetCurrentAnimatorClipInfo(0);AnimationClip clip=null;float weight=0;
        foreach(var i in info)if(i.weight>weight){clip=i.clip;weight=i.weight;}
        if(clip==null)return;
        var state=animator.GetCurrentAnimatorStateInfo(0);
        // A short looping locomotion clip must not restart its long dash sound every cycle.
        if(clip==previousClip&&state.fullPathHash==previousState&&MovementLoop(clip))return;
        float time=(clip.isLooping?Mathf.Repeat(state.normalizedTime,1):state.normalizedTime)*clip.length;
        if(clip!=previousClip||state.fullPathHash!=previousState||time<previousTime-.02f)
        { previousTime=-.001f;if(movement!=null)movement.Stop(); }
        // Time advances with the animation; pausing cannot repeatedly fire an event.
        Sample(clip,previousTime,time,true);
        previousClip=clip;previousState=state.fullPathHash;previousTime=time;
        if(movement!=null&&movement.isPlaying&&time>=movementEnd)movement.Stop();
    }
    public void Sample(AnimationClip clip,float from,float to,bool playback)
    {
        foreach(var track in tracks)if(track.clip==clip)
            foreach(var cue in track.cues)if(from<cue.time&&to>=cue.time)
            {
                if(cue.sound=="Dash2x")
                {
                    if(playback)
                    {
                        EnsureSources();movement.Stop();movement.clip=Clip(cue.sound);
                        movement.volume=cue.volume;movement.pitch=1;movement.loop=MovementLoop(clip);
                        if(movement.clip!=null)movement.Play();movementEnd=cue.time+cue.duration;
                    }
                    Played?.Invoke(cue.sound,cue.time,cue.duration);
                }
                else
                {
                    if(playback)Play(cue.sound,cue.volume);
                    else Played?.Invoke(cue.sound,cue.time,Clip(cue.sound)!=null?Clip(cue.sound).length:0);
                }
            }
    }
    void Stop()
    {
        if(oneShot!=null)oneShot.Stop();if(movement!=null)movement.Stop();if(special!=null)special.Stop();
        previousClip=null;previousTime=-1;
    }
    void OnDisable()=>Stop();
}
