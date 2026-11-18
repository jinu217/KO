using TMPro;
using UnityEngine;

// A nonblocking notice stays visible across a scene change, including an ending.
public sealed class SaveFailureNotice : MonoBehaviour
{
    private float expiresAt;

    public static void Show()
    {
        var existing = FindFirstObjectByType<SaveFailureNotice>();
        if (existing != null) { existing.expiresAt = Time.unscaledTime + 8f; return; }
        var root = new GameObject("Save Failure Notice", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
        DontDestroyOnLoad(root);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32760;
        var scaler = root.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        var panel = new GameObject("Message", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        panel.transform.SetParent(root.transform, false);
        var rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(.1f, .05f); rect.anchorMax = new Vector2(.9f, .15f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var background = panel.GetComponent<UnityEngine.UI.Image>();
        background.color = new Color(.15f, .02f, .02f, .95f); background.raycastTarget = false;
        var label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        label.transform.SetParent(panel.transform, false);
        var text = label.GetComponent<TextMeshProUGUI>();
        foreach (var candidate in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (candidate.font != null && candidate.font.HasCharacter('저')) { text.font = candidate.font; break; }
        text.text = "저장하지 못했습니다. 저장 공간과 파일 권한을 확인한 뒤 다시 시도해 주세요.";
        text.fontSize = 28; text.alignment = TextAlignmentOptions.Center; text.raycastTarget = false;
        var textRect = label.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero; textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(16, 8); textRect.offsetMax = new Vector2(-16, -8);
        root.AddComponent<SaveFailureNotice>().expiresAt = Time.unscaledTime + 8f;
    }

    private void Update() { if (Time.unscaledTime >= expiresAt) Destroy(gameObject); }
}
