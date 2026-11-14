using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

// Include the original sprite in built scenes without relying on editor-only loading at runtime.
public sealed class ShopInteractionPromptBuildProcessor : IProcessSceneWithReport
{
    public int callbackOrder => 0;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (scene.name != "Town_0" && scene.name != "Town_N")
            return;

        Sprite promptSprite = null;
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(
            "Assets/Sprites/설정창/키보드키/키보드키 T.png"))
        {
            if (asset is Sprite sprite)
            {
                promptSprite = sprite;
                break;
            }
        }

        if (promptSprite == null)
            throw new BuildFailedException("상점 상호작용 안내에 사용할 키보드키 T 스프라이트가 없습니다.");

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (NPCShopBase shop in root.GetComponentsInChildren<NPCShopBase>(true))
            {
                var serializedShop = new SerializedObject(shop);
                var spriteProperty = serializedShop.FindProperty("interactionPromptSprite");
                if (spriteProperty.objectReferenceValue != null)
                    continue;
                spriteProperty.objectReferenceValue = promptSprite;
                serializedShop.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
