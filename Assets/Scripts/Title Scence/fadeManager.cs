using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class FadeManager : MonoBehaviour
{
    [Header("페이드 설정")]
    public Image fadeImage;
    public float fadeSpeed = 2f;

    private float targetAlpha;
    private int startFrame;

    private void Awake()
    {
        if (fadeImage == null)
        {
            Debug.LogError("[FadeManager] FadeImage가 연결되지 않았습니다.", this);
            return;
        }

        // 씬 로딩에 걸린 시간을 첫 프레임의 페이드 진행 시간으로 사용하지 않는다.
        fadeImage.gameObject.SetActive(true);
        SetAlpha(1f);
        startFrame = Time.frameCount;
    }

    private void Update()
    {
        if (!fadeImage || Time.frameCount == startFrame || fadeImage.color.a == targetAlpha)
            return;

        float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
        float alpha = Mathf.MoveTowards(fadeImage.color.a, targetAlpha, fadeSpeed * dt);
        SetAlpha(alpha);
        if (alpha == 0f)
            fadeImage.gameObject.SetActive(false);
    }

    private void SetAlpha(float alpha)
    {
        Color color = fadeImage.color;
        color.a = alpha;
        fadeImage.color = color;
    }

    public IEnumerator FadeIn() => FadeTo(0f);
    public IEnumerator FadeOut() => FadeTo(1f);

    private IEnumerator FadeTo(float alpha)
    {
        if (!fadeImage) yield break;
        if (targetAlpha != alpha)
        {
            targetAlpha = alpha;
            startFrame = Time.frameCount;
            fadeImage.gameObject.SetActive(true);
        }
        while (targetAlpha == alpha && fadeImage.color.a != alpha)
            yield return null;
    }
}
