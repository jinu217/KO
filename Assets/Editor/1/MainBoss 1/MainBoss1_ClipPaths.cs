#if UNITY_EDITOR
using System;using System.IO;using UnityEditor;using UnityEngine;

// One layout for source generators and prepared runtime variants. Keep clip names
// and GUIDs stable: gameplay and FX distinguish actions with identical motion.
public static class MainBoss1_ClipPaths
{
    public const string Root="Assets/Animations/1/MainBoss 1";
    public static void EnsureFolder(string path)
    {
        if(AssetDatabase.IsValidFolder(path))return;
        string parent=Path.GetDirectoryName(path).Replace('\\','/');
        EnsureFolder(parent);AssetDatabase.CreateFolder(parent,Path.GetFileName(path));
    }
    public static string SourcePath(string name)
    {
        string found=null;
        foreach(string guid in AssetDatabase.FindAssets(name+" t:AnimationClip"))
        {
            string path=AssetDatabase.GUIDToAssetPath(guid);
            var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if(clip==null || clip.name!=name)continue;
            if(found!=null)throw new InvalidOperationException("Duplicate MainBoss1 source clip: "+name);
            found=path;
        }
        if(found!=null)return found;
        string key=name.StartsWith("MainBoss1_")?name.Substring(10):name;
        string group=key=="Idle" || key=="Idle2" || key=="Walk" || key=="Chase"?"Locomotion":
            key=="P2E" || key=="P3E"?"PhaseTransitions":
            key=="Attack" || key=="Dskill" || key.StartsWith("skill")?"Combat":"Generated";
        string folder=Root+"/02_Source/"+group;EnsureFolder(folder);
        return folder+"/"+name+".anim";
    }
    public static string RuntimeFolder(string root,string key)
    {
        string group=key.EndsWith("_Phase3",StringComparison.Ordinal)?"Phase3":
            key=="Idle" || key=="Idle2" || key=="Walk" || key=="Chase" || key=="P2E" || key=="P3E"?"Common":"Phase1_2";
        string folder=root+"/01_Runtime/"+group;EnsureFolder(folder);return folder;
    }
}
#endif
