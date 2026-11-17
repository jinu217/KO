#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Manual only: clips remain ordinary editable Animator assets.
public static class PlayerMeditationGenerator
{
    public const string Folder = "Assets/Animations/1/Player/";
    public const float EnterDuration = .6f, LoopDuration = 3f, ExitDuration = .28f;
    [MenuItem("Tools/Player/Meditation/Generate And Setup %#&F8")]
    public static void Generate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
        var root = PrefabUtility.LoadPrefabContents("Assets/Prefab/Player.prefab");
        try
        {
            var animator = root.GetComponentInChildren<Animator>(true);
            var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "Player_Idle.anim");
            idle.SampleAnimation(animator.gameObject, 0);
            var rig = new Rig(animator.transform);
            var enter = Bake(rig, "Player_MeditationStart", EnterDuration, false, t => (Smooth(t / EnterDuration), 0f));
            var loop = Bake(rig, "Player_MeditationLoop", LoopDuration, true, t => (1f, (1f - Mathf.Cos(t / LoopDuration * Mathf.PI * 2)) * .5f));
            var exit = Bake(rig, "Player_MeditationEnd", ExitDuration, false, t => (1f - Smooth(t / ExitDuration), 0f));
            Setup(enter, loop, exit);
            AssetDatabase.SaveAssets();
            Debug.Log("[Meditation] Generated start / breathing loop / end and connected Player_AC.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
    [MenuItem("Tools/Player/Meditation/Generate Two Alternatives %#&F6")]
    public static void GenerateAlternatives()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
        var root = PrefabUtility.LoadPrefabContents("Assets/Prefab/Player.prefab");
        try
        {
            var animator = root.GetComponentInChildren<Animator>(true);
            var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "Player_Idle.anim");
            foreach (int style in new[]{1,2})
            {
                idle.SampleAnimation(animator.gameObject,0);
                var rig = new Rig(animator.transform,style);
                var prefix = "Player_Meditation" + (style == 1 ? "Standing" : "Seated");
                Bake(rig,prefix+"Start",EnterDuration,false,t=>(Smooth(t/EnterDuration),0f));
                Bake(rig,prefix+"Loop",LoopDuration,true,t=>(1f,(1f-Mathf.Cos(t/LoopDuration*Mathf.PI*2))*.5f));
                Bake(rig,prefix+"End",ExitDuration,false,t=>(1f-Smooth(t/ExitDuration),0f));
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Meditation] Two alternative sets saved; current controller selection preserved.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
    static float Smooth(float t) => Mathf.SmoothStep(0, 1, Mathf.Clamp01(t));
    sealed class Rig
    {
        public Transform root; public Transform[] nodes;
        public Vector3[] positions, scales; public float[] angles;
        public Dictionary<string, Transform> names;
        public Vector3 footF, footB; public float floor; readonly int style;
        public Rig(Transform r, int variant = 0)
        {
            style = variant;
            root = r; nodes = r.Find("Body").GetComponentsInChildren<Transform>(true);
            positions = nodes.Select(n => n.localPosition).ToArray(); scales = nodes.Select(n => n.localScale).ToArray();
            angles = nodes.Select(n => Mathf.DeltaAngle(0, n.localEulerAngles.z)).ToArray();
            names = nodes.ToDictionary(n => n.name); footF = root.InverseTransformPoint(names["Foot_F"].position);
            footB = root.InverseTransformPoint(names["Foot_B"].position); floor = Lowest(names["Foot_B"]);
        }
        public void Pose(float weight, float breath)
        {
            for (int i = 0; i < nodes.Length; i++)
            {
                nodes[i].localPosition = positions[i]; nodes[i].localScale = scales[i];
                float angle = 0;
                switch (nodes[i].name)
                {
                    case "Body": angle = 8f - breath; break;
                    case "Head": angle = 12f - breath * 1.5f; break;
                    case "ShoulderJoint_F": angle = -48f + breath; break;
                    case "ArmJoint_F": angle = -38f; break;
                    case "ShoulderJoint_B": angle = 10f - breath; break;
                    case "ArmJoint_B": angle = -20f; break;
                    case "Sword": angle = 28f; break;
                    case "LegJoint_B": angle = 64f; break;
                    case "Foot_B": angle = -12f; break;
                    case "LegJoint_F": angle = -8f; break;
                }
                if(style != 0) angle = AlternativeAngle(nodes[i].name,breath);
                nodes[i].localRotation = Quaternion.Euler(0, 0, angles[i] + angle * weight);
            }
            if(style != 0) { AlternativePosition(weight,breath); return; }
            names["Body"].localPosition += new Vector3(-.025f, -.22f + breath * .012f, 0) * weight;
            names["LegJoint_B"].localPosition += new Vector3(.14f, .04f, 0) * weight;
            // Keep the supporting boot planted while the torso settles.
            var f = names["Foot_F"];
            f.position = root.TransformPoint(Vector3.Lerp(footF, new Vector3(-.22f,footF.y,footF.z),weight));
            f.localRotation = Quaternion.Euler(0, 0, Mathf.LerpAngle(angles[Array.IndexOf(nodes,f)], -Mathf.DeltaAngle(root.eulerAngles.z,f.parent.eulerAngles.z),weight));
            var back = names["Foot_B"];
            back.position = root.TransformPoint(Vector3.Lerp(footB,new Vector3(.24f,footB.y,footB.z),weight));
            back.position += root.TransformVector(Vector3.up * (floor - Lowest(back)) * weight);
        }
        float AlternativeAngle(string part,float breath)
        {
            if(style == 1) switch(part)
            {
                case "Body": return 2f - breath;
                case "Head": return 15f - breath*1.5f;
                case "ShoulderJoint_F": return -65f + breath;
                case "ArmJoint_F": return -40f;
                case "ShoulderJoint_B": return 7f;
                case "ArmJoint_B": return -8f;
                case "Sword": return 34f;
                default: return 0;
            }
            switch(part)
            {
                case "Body": return 1f - breath;
                case "Head": return 10f - breath;
                case "ShoulderJoint_F": return -44f + breath;
                case "ArmJoint_F": return -18f;
                case "ShoulderJoint_B": return -12f;
                case "ArmJoint_B": return 26f;
                case "Sword": return 18f;
                case "LegJoint_F": return 88f;
                case "LegJoint_B": return -82f;
                default: return 0;
            }
        }
        void AlternativePosition(float weight,float breath)
        {
            names["Body"].localPosition += new Vector3(0, (style == 1 ? -.015f : -.35f) + breath*.012f,0)*weight;
            foreach(bool front in new[]{true,false})
            {
                var f=names[front?"Foot_F":"Foot_B"];
                var rest=front?footF:footB;
                var target=style==1?rest:new Vector3(front?-.04f:.07f,rest.y,rest.z);
                f.position=root.TransformPoint(Vector3.Lerp(rest,target,weight));
                if(style==1)
                    f.localRotation=Quaternion.Euler(0,0,Mathf.LerpAngle(angles[Array.IndexOf(nodes,f)],-Mathf.DeltaAngle(root.eulerAngles.z,f.parent.eulerAngles.z),weight));
                else
                    f.position+=root.TransformVector(Vector3.up*(floor-Lowest(f))*weight);
            }
        }
        float Lowest(Transform part)
        {
            var sr=part.GetComponent<SpriteRenderer>();
            return sr.sprite.vertices.Min(v=>root.InverseTransformPoint(part.TransformPoint(new Vector3(v.x,v.y,0))).y);
        }
    }
    static AnimationClip Bake(Rig rig, string name, float duration, bool loop, Func<float, (float weight, float breath)> pose)
    {
        var path = Folder + name + ".anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
        clip.ClearCurves(); clip.name = name; clip.frameRate = loop ? 12 : 60;
        var curves = new AnimationCurve[rig.nodes.Length, 7];
        for (int i = 0; i < rig.nodes.Length; i++) for (int c = 0; c < 7; c++) curves[i,c] = new AnimationCurve();
        float sampleRate = clip.frameRate;
        int frames = Mathf.CeilToInt(duration * sampleRate);
        for (int frame = 0; frame <= frames; frame++)
        {
            float t = Mathf.Min(frame / sampleRate, duration); var p = pose(t); rig.Pose(p.weight, p.breath);
            for (int i = 0; i < rig.nodes.Length; i++)
            {
                var n = rig.nodes[i];
                for (int a = 0; a < 3; a++) { curves[i,a].AddKey(t,n.localPosition[a]); curves[i,a+4].AddKey(t,n.localScale[a]); }
                curves[i,3].AddKey(t,Mathf.DeltaAngle(0,n.localEulerAngles.z));
            }
        }
        for (int i = 0; i < rig.nodes.Length; i++) for (int c = 0; c < 7; c++)
        {
            for (int k = 0; k < curves[i,c].length; k++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curves[i,c],k,loop ? AnimationUtility.TangentMode.Constant : AnimationUtility.TangentMode.ClampedAuto);
                AnimationUtility.SetKeyRightTangentMode(curves[i,c],k,loop ? AnimationUtility.TangentMode.Constant : AnimationUtility.TangentMode.ClampedAuto);
            }
            string prop = c < 3 ? "m_LocalPosition." + "xyz"[c] : c == 3 ? "localEulerAnglesRaw.z" : "m_LocalScale." + "xyz"[c-4];
            AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve(AnimationUtility.CalculateTransformPath(rig.nodes[i],rig.root),typeof(Transform),prop),curves[i,c]);
        }
        AnimationUtility.SetAnimationEvents(clip,Array.Empty<AnimationEvent>());
        var settings = AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime = loop; settings.loopBlend = false;
        AnimationUtility.SetAnimationClipSettings(clip,settings); EditorUtility.SetDirty(clip); return clip;
    }
    static void Setup(AnimationClip startClip, AnimationClip loopClip, AnimationClip endClip)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Folder + "Player_AC.controller");
        if (!controller.parameters.Any(p => p.name == "IsMeditating")) controller.AddParameter("IsMeditating", AnimatorControllerParameterType.Bool);
        var machine = controller.layers[0].stateMachine;
        AnimatorState State(string name, AnimationClip clip, Vector3 position)
        {
            var state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == name) ?? machine.AddState(name,position);
            state.motion = clip; state.writeDefaultValues = true; state.tag = "Meditation"; return state;
        }
        var start = State(startClip.name,startClip,new Vector3(650,340));
        var hold = State(loopClip.name,loopClip,new Vector3(890,340));
        var end = State(endClip.name,endClip,new Vector3(890,450));
        var idle = machine.states.Select(s => s.state).Single(s => s.name == "Player_Idle");
        foreach (var state in new[]{start,hold,end}) foreach(var t in state.transitions.ToArray()) state.RemoveTransition(t);
        AnimatorStateTransition Link(AnimatorState from, AnimatorState to, bool exitTime, float duration)
        {
            var tr = from.AddTransition(to); tr.hasExitTime = exitTime; tr.exitTime = 1; tr.hasFixedDuration = true; tr.duration = duration;
            tr.canTransitionToSelf = false; tr.interruptionSource = TransitionInterruptionSource.SourceThenDestination; return tr;
        }
        Link(start,end,false,.08f).AddCondition(AnimatorConditionMode.IfNot,0,"IsMeditating");
        Link(start,hold,true,0).AddCondition(AnimatorConditionMode.If,0,"IsMeditating");
        Link(hold,end,false,.08f).AddCondition(AnimatorConditionMode.IfNot,0,"IsMeditating");
        var run = machine.states.Select(s => s.state).Single(s => s.name == "Run");
        var fall = machine.states.Select(s => s.state).Single(s => s.name == "Fall");
        Link(end,fall,false,.05f).AddCondition(AnimatorConditionMode.IfNot,0,"IsGrounded");
        Link(end,run,false,.05f).AddCondition(AnimatorConditionMode.Greater,.1f,"MoveSpeed");
        Link(end,idle,true,0);
        // Entry and movement/damage cancellation are commanded by PlayerController,
        // so a pending AnyState transition cannot restart meditation after an interruption.
        EditorUtility.SetDirty(controller);
    }
}
#endif

