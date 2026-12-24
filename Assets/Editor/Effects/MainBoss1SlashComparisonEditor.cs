#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
[CustomEditor(typeof(MainBoss1SlashComparison))]
public sealed class MainBoss1SlashComparisonEditor : Editor
{
    [MenuItem("Tools/Effects/Bosses/메보1 Slash 비교 설정")]
    [MenuItem("Tools/Effects/Bosses/보스 베기 이펙트 설정")]
    public static void Open()
    {
        Selection.activeObject=Resources.Load<MainBoss1SlashComparison>("MainBoss1SlashComparison");
        EditorGUIUtility.PingObject(Selection.activeObject);
    }
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.HelpBox("무기 종류와 관계없이 가로베기는 Sting, 세로베기는 Slash를 사용합니다. 기존 공격 궤적과 픽셀 표현을 유지합니다.",MessageType.Info);
        {
            foreach(string field in new[]{"verticalSlash","horizontalSlash","verticalAngle","horizontalAngle","basicAttackPoses"})
                EditorGUILayout.PropertyField(serializedObject.FindProperty(field),true);
        }
        if(serializedObject.ApplyModifiedProperties())
        {
            foreach(var trail in Resources.FindObjectsOfTypeAll<BossWeaponSlashTrail>())trail.Clear();
            SceneView.RepaintAll();EditorApplication.QueuePlayerLoopUpdate();
        }
    }
}
#endif
