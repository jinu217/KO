using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Manual authoring calibration, not per-frame foot IK. Jump/attack poses stay authored.
public static class EnemyGroundingCalibration
{
    public const float Overlap=.025f;
    [Serializable] public class Plan {public string path;public float footY,bottomY,topY,deltaLocal,newOffset,newHeight,scale;}
    public static IEnumerable<string> Paths()=>AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/Prefabs"})
        .Select(AssetDatabase.GUIDToAssetPath).Where(p=>!p.Contains("OrbitSpare"))
        .Where(p=>{var a=AssetDatabase.LoadAssetAtPath<GameObject>(p);return a.GetComponent<EnemyController>()!=null||a.GetComponent<MidBossController>()!=null;}).OrderBy(p=>p);
    public static Plan Measure(string path)
    {
        var root=PrefabUtility.LoadPrefabContents(path);
        try{return MeasureRoot(root,path);}
        finally{PrefabUtility.UnloadPrefabContents(root);}
    }
    static Plan MeasureRoot(GameObject root,string path)
    {
            var collider=root.GetComponents<Collider2D>().FirstOrDefault(c=>!c.isTrigger);
            if(!(collider is CapsuleCollider2D)&&!(collider is BoxCollider2D))throw new Exception("Unsupported body collider: "+path);
            var animator=root.GetComponentInChildren<Animator>(true);
            var idle=animator.runtimeAnimatorController.animationClips.FirstOrDefault(c=>c.name.ToLowerInvariant().Contains("idle"));
            if(idle==null)throw new Exception("Idle missing: "+path);
            var samples=new List<float>();
            for(int i=0;i<9;i++)
            {
                idle.SampleAnimation(animator.gameObject,idle.length*i/9);
                var feet=animator.GetComponentsInChildren<SpriteRenderer>(true).Where(s=>s.name.StartsWith("Foot")&&s.sprite!=null&&s.enabled&&s.gameObject.activeInHierarchy).ToArray();
                if(feet.Length==0)throw new Exception("Visible feet missing: "+path);
                samples.Add(feet.Min(f=>BossEffects.VisibleBounds(f).min.y));
            }
            samples.Sort();float foot=samples[samples.Count/2];Physics2D.SyncTransforms();
            var b=collider.bounds;float scale=Mathf.Abs(root.transform.lossyScale.y);
            float overlap=root.GetComponent<MidBossController>()!=null?.06f:Overlap;
            float delta=(foot+overlap+Physics2D.defaultContactOffset-b.min.y)/scale;
            Vector2 offset=collider.offset;float height=collider is CapsuleCollider2D cap?cap.size.y:((BoxCollider2D)collider).size.y;
            if(height-delta<.1f)throw new Exception("Invalid calibrated collider height: "+path);
            return new Plan{path=path,footY=foot-root.transform.position.y,bottomY=b.min.y-root.transform.position.y,topY=b.max.y-root.transform.position.y,
                deltaLocal=delta,newOffset=offset.y+delta*.5f,newHeight=height-delta,scale=scale};
    }
    static void SetContact(GameObject root,Plan plan,bool record)
    {
        var c=root.GetComponents<Collider2D>().First(c=>!c.isTrigger);var offset=c.offset;offset.y=plan.newOffset;c.offset=offset;
        if(c is CapsuleCollider2D cap){var size=cap.size;size.y=plan.newHeight;cap.size=size;}
        else {var box=(BoxCollider2D)c;var size=box.size;size.y=plan.newHeight;box.size=size;}
        if(record)PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        float bottom=plan.newOffset-plan.newHeight*.5f;
        foreach(var sensor in root.GetComponentsInChildren<Transform>(true))
            if(sensor.parent==root.transform&&(sensor.name.Equals("GroundCheck",StringComparison.OrdinalIgnoreCase)||sensor.name.Equals("KnockbackCheck",StringComparison.OrdinalIgnoreCase)))
            {var pos=sensor.localPosition;pos.y=bottom+.025f/plan.scale;sensor.localPosition=pos;if(record)PrefabUtility.RecordPrefabInstancePropertyModifications(sensor);}
    }
    public static void ApplySceneOverrides()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Use a disposable CLI project for scene overrides.");
        var plans=new List<Plan>();
        foreach(var path in Directory.GetFiles("Assets/Scenes","*.unity",SearchOption.AllDirectories).Where(p=>p.Replace('\\','/').Contains("/Stage")))
        {
            string yaml=File.ReadAllText(path);
            if(!yaml.Contains("propertyPath: m_Offset.y")&&!yaml.Contains("propertyPath: m_Size.y"))continue;
            var scene=UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path);bool changed=false;
            foreach(var actor in scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Select(t=>t.gameObject).Where(g=>g.GetComponent<EnemyController>()!=null||g.GetComponent<MidBossController>()!=null).ToArray())
            {
                var c=actor.GetComponents<Collider2D>().FirstOrDefault(c=>!c.isTrigger);if(c==null)continue;
                var source=PrefabUtility.GetCorrespondingObjectFromSource(c);var mods=PrefabUtility.GetPropertyModifications(actor);
                if(mods==null||!mods.Any(m=>m.target==source&&(m.propertyPath=="m_Offset.y"||m.propertyPath=="m_Size.y")))continue;
                var clone=UnityEngine.Object.Instantiate(actor);Plan plan;
                try{plan=MeasureRoot(clone,path+"::"+actor.name);}finally{UnityEngine.Object.DestroyImmediate(clone);}
                plans.Add(plan);SetContact(actor,plan,true);changed=true;
            }
            if(changed)UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        }
        Report(plans,"grounding-scene-overrides");
    }
    static void Report(List<Plan> plans,string name)
    {
        Directory.CreateDirectory(BossAudioSetup.Output);var rows=new System.Text.StringBuilder("prefab\tfootY\toldBottomY\toldGap\tnewOffsetY\tnewHeight\tdelta\n");
        foreach(var p in plans)rows.AppendLine($"{p.path}\t{p.footY:F5}\t{p.bottomY:F5}\t{p.footY-p.bottomY:F5}\t{p.newOffset:F5}\t{p.newHeight:F5}\t{p.deltaLocal:F5}");
        File.WriteAllText(BossAudioSetup.Output+"/"+name+".tsv",rows.ToString());Debug.Log(name+" prefabs="+plans.Count);
    }
    [MenuItem("Tools/Validation/Survey Enemy Ground Contact")]
    public static void Survey()=>Report(Paths().Select(Measure).ToList(),"grounding-before");
    [MenuItem("Tools/Validation/Apply Uniform Enemy Ground Contact")]
    public static void Apply()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Edit Mode required.");
        var plans=Paths().Select(Measure).ToList();Report(plans,"grounding-applied");
        foreach(var plan in plans)
        {
            var root=PrefabUtility.LoadPrefabContents(plan.path);
            try
            {
                SetContact(root,plan,false);
                PrefabUtility.SaveAsPrefabAsset(root,plan.path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        AssetDatabase.SaveAssets();Report(Paths().Select(Measure).ToList(),"grounding-after");
    }
}
