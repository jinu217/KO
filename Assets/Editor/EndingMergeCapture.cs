using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public static class EndingMergeCapture
{
    public static void Run()
    {
        string output = "C:/Users/User/Documents/Codex/2026-11-05/knight-only-continuation/work/merge-review-nov17/endings";
        Directory.CreateDirectory(output);
        for (int i=1;i<=6;i++)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/EndingScene.unity");
            var controller=UnityEngine.Object.FindFirstObjectByType<EndingSceneController>();
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            Func<string,object> field=n=>typeof(EndingSceneController).GetField(n,flags).GetValue(controller);
            Func<string,object[],object> call=(n,a)=>typeof(EndingSceneController).GetMethod(n,flags).Invoke(controller,a);
            var type=(EndingType)i;
            call("SetEndingBackground",new object[]{type});
            call("SetGradientShadow",Array.Empty<object>());
            ((Image)field("backgroundImage")).gameObject.SetActive(true);
            ((Image)field("gradientShadowImage")).gameObject.SetActive(true);
            foreach (string name in new[]{"endingTitleText","endingStoryText","continueText"})
            {
                var text=(TMP_Text)field(name);text.gameObject.SetActive(true);text.maxVisibleCharacters=int.MaxValue;
                if(name=="endingTitleText")text.text=(string)call("GetEndingTitle",new object[]{type});
                if(name=="endingStoryText")text.text=string.Join(" ",(List<string>)call("GetEndingParagraphs",new object[]{type}));
                var color=text.color;color.a=1;text.color=color;
            }
            var cameraObject=new GameObject("Capture Camera");var camera=cameraObject.AddComponent<Camera>();
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
            var rt=new RenderTexture(1920,1080,24);camera.targetTexture=rt;
            foreach(var cv in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                if(cv.isRootCanvas){cv.renderMode=RenderMode.ScreenSpaceCamera;cv.worldCamera=camera;cv.planeDistance=1;}
            }
            foreach(var image in UnityEngine.Object.FindObjectsByType<Image>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if(image.name.ToLower().Contains("fade")){var color=image.color;color.a=0;image.color=color;}
            Canvas.ForceUpdateCanvases();
            foreach(var txt in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))txt.ForceMeshUpdate();
            camera.Render();RenderTexture.active=rt;
            var tex=new Texture2D(1920,1080,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1920,1080),0,0);tex.Apply();
            File.WriteAllBytes(Path.Combine(output,type+".png"),tex.EncodeToPNG());
            RenderTexture.active=null;camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);
        }
        Debug.Log("ENDING_CAPTURE_COMPLETE");
    }
}
