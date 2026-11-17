using System.Collections;
using UnityEngine;

// PrologueAudio
// - 프롤로그 씬의 BGM / 번개 효과음 / 씬 이동 시 BGM 페이드 아웃 담당
// - 대화 ~ 컷씬1 : 프롤로그 BGM
// - 컷씬1 다음 첫 Flash : BGM 페이드 아웃 + 번개 효과음 -> 프롤 컷씬 BGM으로 전환
// - 프롤로그 종료/스킵 : BGM 페이드 아웃 (PrologueManager가 FadeOutForSceneChange 호출)
// - 실제 소리 재생은 기존 AudioManager를 통해서만 처리 (믹서/볼륨 설정 그대로 적용)
public class PrologueAudio : MonoBehaviour
{
    public static PrologueAudio Instance;

    //============== BGM / SFX 클립 ==============
    [Header("BGM")]
    [SerializeField] private AudioClip prologueBGM;      // 대화 ~ 컷씬1
    [SerializeField] private AudioClip cutsceneBGM;      // 컷씬1 이후 (프롤 컷씬 BGM)

    [Header("SFX")]
    [SerializeField] private AudioClip lightningSFX;     // 번개 소리
    [Range(0f, 1f)]
    [SerializeField] private float lightningVolume = 1f;

    //============== 전환 타이밍 ==============
    [Header("전환 타이밍")]
    [Tooltip("프롤로그 BGM이 서서히 줄어드는 시간(초)")]
    [SerializeField] private float bgmFadeOutDuration = 1.0f;
    [Tooltip("BGM 페이드 아웃이 끝난 뒤 컷씬 BGM이 시작되기까지의 무음 시간(초)")]
    [SerializeField] private float silenceGap = 0.3f;
    [Tooltip("Flash 시작 후 번개 소리가 나기까지의 지연 시간(초)")]
    [SerializeField] private float lightningDelay = 0f;

    //============== 번개 옵션 ==============
    [Header("번개 옵션")]
    [Tooltip("체크하면 컷씬1 이후 모든 Flash에서 번개 소리가 남. 해제하면 첫 Flash에서만 남")]
    [SerializeField] private bool lightningOnEveryFlash = false;

    //============== 씬 이동 시 페이드 ==============
    [Header("씬 이동")]
    [Tooltip("프롤로그 종료/스킵 시 BGM이 줄어드는 시간(초). 화면 FadeOut 시간과 비슷하게 맞추세요")]
    [SerializeField] private float sceneChangeFadeDuration = 1.0f;

    private int flashCount = 0;

    //============== 초기화 ==============
    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        // 씬 로드 후 AudioManager.OnSceneLoaded가 끝난 다음에 호출되므로 Start에서 재생
        StartPrologueBGM();
    }

    //============== 프롤로그 BGM 시작 ==============
    public void StartPrologueBGM()
    {
        if (AudioManager.Instance == null || prologueBGM == null) return;
        AudioManager.Instance.PlayBGM(prologueBGM, true);
    }

    //============== Flash 처리 (PrologueManager.PlayFlash에서 호출) ==============
    public void OnFlash()
    {
        flashCount++;
        bool isFirstFlash = flashCount == 1;

        // 컷씬1 -> 컷씬2로 넘어가는 첫 Flash : BGM 교체 + 번개
        if (isFirstFlash)
        {
            if (AudioManager.Instance != null && cutsceneBGM != null)
                AudioManager.Instance.FadeOutBGMThenPlay(cutsceneBGM, bgmFadeOutDuration, silenceGap, true);

            PlayLightning();
        }
        // 이후 Flash : 옵션이 켜져 있을 때만 번개
        else if (lightningOnEveryFlash)
        {
            PlayLightning();
        }
    }

    //============== 씬 이동 직전 BGM 페이드 아웃 ==============
    // 페이드 시간(초)을 반환 -> PrologueManager가 이 시간만큼 기다린 뒤 씬 이동
    public float FadeOutForSceneChange()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.FadeOutBGM(sceneChangeFadeDuration);

        return sceneChangeFadeDuration;
    }

    //============== 번개 효과음 ==============
    private void PlayLightning()
    {
        if (lightningSFX == null) return;
        StartCoroutine(LightningRoutine());
    }

    private IEnumerator LightningRoutine()
    {
        if (lightningDelay > 0f)
            yield return new WaitForSecondsRealtime(lightningDelay);

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlaySFX(lightningSFX, lightningVolume);
    }
}