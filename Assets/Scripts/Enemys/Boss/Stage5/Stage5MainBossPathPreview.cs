using UnityEngine;

// Editor-only movement display. Runtime movement remains owned by Stage5_MainBoss.
[ExecuteAlways, DisallowMultipleComponent]
public sealed class Stage5MainBossPathPreview : MonoBehaviour
{
    public Transform target;
    [HideInInspector] public float active, frame;
#if UNITY_EDITOR
    public static bool ExternalClockActive;
    bool sampling, captured;
    public void SampleForGallery(){sampling=true;try{Refresh();}finally{sampling=false;}}
    public void EndGalleryPreview()=>Restore();
    Vector3 origin, center, localOrigin, originalScale;
    int lastMode;
    void OnEnable() { UnityEditor.EditorApplication.update += Refresh; }
    void OnDisable() { UnityEditor.EditorApplication.update -= Refresh; Restore(); }
    void OnDestroy() { Restore(); }
    void Restore()
    {
        if (!captured) return;
        if (!Application.isPlaying) { transform.localPosition = localOrigin; transform.localScale = originalScale; }
        captured = false;
    }
    void Refresh()
    {
        if (this == null || Application.isPlaying || ExternalClockActive && !sampling) return;
        if (!UnityEditor.AnimationMode.InAnimationMode() || active < .5f) { Restore(); return; }
        if (captured && lastMode != Mathf.RoundToInt(active)) Restore();
        if (!captured)
        {
            origin = transform.position; localOrigin = transform.localPosition; originalScale = transform.localScale; lastMode = Mathf.RoundToInt(active);
            Transform player = target;
            if (player == null)
            {
                try { var obj = GameObject.FindGameObjectWithTag("Player"); if (obj != null && obj.scene == gameObject.scene) player = obj.transform; }
                catch (UnityException) { }
            }
            float facing = Mathf.Sign(transform.TransformVector(Vector3.right).x);
            center = player != null ? player.position : origin + Vector3.right * (2.5f * facing);
            center.z = origin.z;
            foreach (string axis in new[] { "x", "y", "z" })
            {
                float value = axis == "x" ? localOrigin.x : axis == "y" ? localOrigin.y : localOrigin.z;
                UnityEditor.AnimationMode.AddPropertyModification(
                    UnityEditor.EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalPosition." + axis),
                    new UnityEditor.PropertyModification
                    {
                        target = transform,
                        propertyPath = "m_LocalPosition." + axis,
                        value = value.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    }, true);
            }
            captured = true;
        }
        Vector3 firstStart = center + new Vector3(-8,-1.8f,0);
        Vector3 up = center + new Vector3(8,1.8f,0);
        Vector3 down = firstStart;
        Vector3 thirdStart = center + new Vector3(8,-1.8f,0);
        Vector3 thirdEnd = center + new Vector3(-8,1.8f,0);
        Vector3 lastStart = center + Vector3.left * 8;
        Vector3 lastEnd = center + Vector3.right * 8;
        Vector3 position;
        int pass = Mathf.Clamp(Mathf.FloorToInt((frame - 8) / 14), 0, 3);
        float uPass = Mathf.Clamp01((frame - (8 + pass * 14)) / 8);
        float progress = Stage5_MainBoss.CrossSlashProgress(uPass);
        if (frame < 8) position = Vector3.Lerp(origin,firstStart,Mathf.SmoothStep(0,1,frame/8));
        else if (pass == 0) position = Vector3.Lerp(firstStart, up, progress);
        else if (pass == 1) position = Vector3.Lerp(up, down, progress);
        else if (pass == 2) position = Vector3.Lerp(thirdStart, thirdEnd, progress);
        else position = Vector3.Lerp(lastStart, lastEnd, progress);
        // Blink to the third preparation pose after pass two; keep the final reposition continuous.
        if(frame>=30 && frame<36)position=thirdStart;
        if(frame>=44 && frame<50)position=Vector3.Lerp(thirdEnd,lastStart,Mathf.SmoothStep(0,1,(frame-44)/6));
        float direction = center.x >= origin.x ? 1 : -1;
        int mode = Mathf.RoundToInt(active);
        if (mode == 2) position = origin + Vector3.right * direction * 5.6f * Mathf.Clamp01((frame - 22) / 7);
        else if (mode == 3) position = Vector3.MoveTowards(origin, new Vector3(center.x - direction * .7f, origin.y, origin.z), Mathf.Clamp(frame - 12, 0, 72) / 12 * 1.25f);
        else if (mode == 4) position = origin + Vector3.up * .32f * Mathf.Clamp01(frame / 3) + Vector3.right * direction * 4 * Mathf.Clamp01((frame - 10) / 11);
        else if (mode == 5) { float t = Mathf.Clamp01(frame / 12); float u = t * t * (3 - 2 * t); position = origin + Vector3.right * direction * 3 * u + Vector3.up * Mathf.Sin(u * Mathf.PI) * 2.1f; }
        else if (mode == 6) position = origin;
        float parentFacing = transform.parent != null ? Mathf.Sign(transform.parent.TransformVector(Vector3.right).x) : 1f;
        if (mode == 1)
        {
            bool left = frame >= 22 && frame < 50;
            Vector3 scale = originalScale; scale.x = Mathf.Abs(scale.x) * (left ? -1 : 1) * parentFacing;
            transform.localScale = scale;
        }
        else if (mode == 2 || mode == 3 || mode == 4)
        {
            Vector3 scale = originalScale; scale.x = Mathf.Abs(scale.x) * direction * parentFacing;
            transform.localScale = scale;
        }
        else if (mode == 5)
        {
            Vector3 scale = originalScale;
            scale.x = Mathf.Abs(scale.x) * direction * parentFacing;
            if (frame >= 6) scale.x *= -1;
            transform.localScale = scale;
        }
        else transform.localScale = originalScale;
        transform.position = position;
        UnityEditor.SceneView.RepaintAll();
    }
#endif
}
