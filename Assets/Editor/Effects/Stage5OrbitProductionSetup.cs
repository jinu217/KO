#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

// Explicit menu action only. Never runs on reload or project startup.
public static class Stage5OrbitProductionSetup
{
    public const string Archive="Assets/Data/Enemys/Stage5/Dummy/LegacyFlyingSword";
    const string Source="Assets/Prefabs/Stage5_Enemy/Stage5_MainBoss.prefab";
    const string Data="Assets/Data/Enemys/Stage5/Stage5_MainBoss.asset";
    const string Report="Library/Stage5OrbitProductionSetup.txt";
    [MenuItem("Tools/5/MainBoss5/Apply Floating Autoattack %#&F9")]
    public static void Apply()
    {
        try
        {
            foreach(var w in Resources.FindObjectsOfTypeAll<BossAnimationGallery>())w.StopPreview();
            if(AnimationMode.InAnimationMode())AnimationMode.StopAnimationMode();
            BackupLegacy();
            Stage5BossAnimationBuilder.BuildOrbitSkillClips();
            var data=AssetDatabase.LoadMainAssetAtPath(Data);
            var so=new SerializedObject(data);Stage5BossAnimationBuilder.ConfigureOrbitSkillData(so);
            so.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(data);
            foreach(var path in new[]{Source,"Assets/Prefabs/Stage5_Enemy/Stage5_MainBoss_OrbitSpare.prefab"})
            {
                var root=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    root.GetComponent<Stage5_MainBoss>().useOrbitSword=true;
                    var orbit=root.GetComponent<Stage5OrbitSword>()??root.AddComponent<Stage5OrbitSword>();
                    orbit.thrustEffect=root.GetComponent<BossEffects>().horizontal;
                    // These authored cues belong to the archived animation, not the adaptive sword.
                    foreach(var fx in root.GetComponentsInChildren<BossClipEffects>(true))
                        foreach(var track in fx.tracks)
                            if(track.clip!=null && track.clip.name.StartsWith("MainBoss5_skill1"))track.cues=Array.Empty<BossClipEffects.Cue>();
                    PrefabUtility.SaveAsPrefabAsset(root,path);
                }
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            AssetDatabase.SaveAssets();
            File.WriteAllText(Report,"OK: original data, prefab, controller and 3 clips archived; active skill migrated; native Sting assigned.");
        }
        catch(Exception error){File.WriteAllText(Report,error.ToString());Debug.LogException(error);}
    }
    static void Folder(string path)
    {
        if(AssetDatabase.IsValidFolder(path))return;
        int i=path.LastIndexOf('/');Folder(path.Substring(0,i));AssetDatabase.CreateFolder(path.Substring(0,i),path.Substring(i+1));
    }
    static void BackupLegacy()
    {
        // Never overwrite the original snapshot when rerunning the migration.
        if(AssetDatabase.LoadAssetAtPath<GameObject>(Archive+"/Stage5_MainBoss_LegacyDummy.prefab")!=null)return;
        Folder(Archive);
        var source=AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        var controller=source.GetComponentInChildren<Animator>(true).runtimeAnimatorController;
        var map=new Dictionary<UnityEngine.Object,UnityEngine.Object>();
        foreach(var clip in controller.animationClips.Distinct().Where(c=>c.name.StartsWith("MainBoss5_skill1")))
        {
            string dest=Archive+"/"+clip.name+".anim";
            if(!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(clip),dest))throw new Exception("Archive clip failed: "+dest);
            map[clip]=AssetDatabase.LoadAssetAtPath<AnimationClip>(dest);
        }
        string ac=Archive+"/MainBoss5_LegacyDummy.controller";
        if(!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(controller),ac))throw new Exception("Archive controller failed");
        foreach(var obj in AssetDatabase.LoadAllAssetsAtPath(ac))Remap(obj,map);
        map[controller]=AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ac);
        string dp=Archive+"/Stage5_MainBoss_LegacyDummy.asset";
        if(!AssetDatabase.CopyAsset(Data,dp))throw new Exception("Archive data failed");
        map[AssetDatabase.LoadMainAssetAtPath(Data)]=AssetDatabase.LoadMainAssetAtPath(dp);
        var root=PrefabUtility.LoadPrefabContents(Source);
        try
        {
            root.name="Stage5_MainBoss_LegacyDummy";
            root.GetComponent<Stage5_MainBoss>().useOrbitSword=false;
            foreach(var component in root.GetComponentsInChildren<Component>(true))if(component!=null)Remap(component,map);
            PrefabUtility.SaveAsPrefabAsset(root,Archive+"/Stage5_MainBoss_LegacyDummy.prefab");
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
        foreach(var path in AssetDatabase.FindAssets("",new[]{Archive}).Select(AssetDatabase.GUIDToAssetPath))
            AssetDatabase.SetLabels(AssetDatabase.LoadMainAssetAtPath(path),new[]{"Dummy","LegacyFlyingSword"});
        AssetDatabase.SaveAssets();
    }
    static void Remap(UnityEngine.Object obj,Dictionary<UnityEngine.Object,UnityEngine.Object> map)
    {
        var so=new SerializedObject(obj);var p=so.GetIterator();
        while(p.Next(true))if(p.propertyType==SerializedPropertyType.ObjectReference && p.objectReferenceValue!=null && map.TryGetValue(p.objectReferenceValue,out var next))p.objectReferenceValue=next;
        so.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(obj);
    }
}
#endif
