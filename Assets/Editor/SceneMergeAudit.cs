using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Explicit CLI/menu audit only. Does not save scenes, prefabs or game data.
public static class SceneMergeAudit
{
    [MenuItem("Tools/Validation/Audit Gameplay Scene References")]
    public static void Run()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play Mode first.");
        if(Enumerable.Range(0,UnityEngine.SceneManagement.SceneManager.sceneCount).Any(i=>UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty))throw new InvalidOperationException("Save open scenes first.");
        int scenes=0,hearts=0;var rows=new System.Text.StringBuilder("scene\tstatusUIs\tmachineImages\tmissingScripts\n");
        foreach(string path in Directory.GetFiles("Assets/Scenes","*.unity",SearchOption.AllDirectories).Select(p=>p.Replace('\\','/')).Where(p=>!p.Contains("EX_Scene")))
        {
            var scene=EditorSceneManager.OpenScene(path);int missing=0;
            foreach(var root in scene.GetRootGameObjects())foreach(var t in root.GetComponentsInChildren<Transform>(true))missing+=GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
            var uis=UnityEngine.Object.FindObjectsByType<StatusUI>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(u=>u.gameObject.scene==scene).ToArray();
            bool gameplay=path.Contains("/Stage")||path.Contains("Town")||path.Contains("Tutorial");
            foreach(var ui in uis.Where(u=>gameplay))
            {
                if(ui.machineBpmImages==null||ui.machineBpmImages.Length!=5||ui.machineBpmImages.Any(i=>i==null))throw new Exception("Incomplete machine-heart UI: "+path);
                if(ui.machineBpmImages.Select(i=>i.GetInstanceID()).Distinct().Count()!=5)throw new Exception("Duplicate heart images: "+path);
                if(ui.machineBpmImages[4].GetComponent<MachineHeartShake>()==null)throw new Exception("Missing machine-heart beat: "+path);
                hearts++;
            }
            if(missing>0)throw new Exception("Missing scripts: "+path+" count="+missing);
            rows.AppendLine($"{path}\t{uis.Length}\t{uis.Sum(u=>u.machineBpmImages.Length)}\t{missing}");scenes++;
        }
        Directory.CreateDirectory(BossAudioSetup.Output);File.WriteAllText(BossAudioSetup.Output+"/scene-merge-audit.tsv",rows.ToString());
        string result=$"PASS scenes={scenes} completeHeartUIs={hearts}\n";File.WriteAllText(BossAudioSetup.Output+"/scene-merge-result.txt",result);Debug.Log(result);
    }
}
