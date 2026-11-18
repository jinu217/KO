using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

// =====================================================
// SettingManager
// - 설정 UI 초기화 및 상태 동기화
// - Audio / Display 설정 적용
// - PlayerPrefs 저장값 기반 로드 및 초기화
// =====================================================

public class SettingManager : MonoBehaviour
{
    //====================================================
    // AUDIO
    //====================================================

    [Header("Audio")]
    public Slider masterSlider;
    public Slider bgmSlider;
    public Slider sfxSlider;

    //====================================================
    // DISPLAY
    //====================================================

    [Header("Display")]
    public TMP_Dropdown resolutionDropdown;
    public TMP_Dropdown displayModeDropdown;

    private Resolution[] resolutions;
    private int appliedResolutionIndex = -1;
    private int appliedDisplayMode = -1;
    private bool settingsLoaded;
    private float lastVolumeSoundTime = float.NegativeInfinity;

    //====================================================
    // FIXED ASPECT RATIO
    //====================================================

    [Header("Fixed Screen Ratio")]
    [SerializeField] private int targetWidthRatio = 16;
    [SerializeField] private int targetHeightRatio = 9;

    //====================================================
    // INIT
    //====================================================

    // Keep pointer dragging and keyboard navigation on the same volume path.
    void OnEnable()
    {
        if (masterSlider != null) masterSlider.onValueChanged.AddListener(SetMaster);
        if (bgmSlider != null) bgmSlider.onValueChanged.AddListener(SetBGM);
        if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(SetSFX);
    }

    void OnDisable()
    {
        if (masterSlider != null) masterSlider.onValueChanged.RemoveListener(SetMaster);
        if (bgmSlider != null) bgmSlider.onValueChanged.RemoveListener(SetBGM);
        if (sfxSlider != null) sfxSlider.onValueChanged.RemoveListener(SetSFX);
    }

    void Start()
    {
        InitializeResolution();
        InitializeDisplayMode();
        LoadSettings();
        settingsLoaded = true;
    }

    //====================================================
    // RESOLUTION
    // - 지정한 화면비율에 맞는 해상도만 표시
    //====================================================

    void InitializeResolution()
    {
        Resolution[] allResolutions = Screen.resolutions;

        List<Resolution> validResolutions = new List<Resolution>();

        foreach (Resolution resolution in allResolutions)
        {
            float ratio = (float)resolution.width / resolution.height;
            float targetRatio = (float)targetWidthRatio / targetHeightRatio;

            // 16:9 해상도만 추가 (주사율만 다른 같은 해상도는 한 번만 표시)
            if (resolution.width * targetHeightRatio == resolution.height * targetWidthRatio &&
                !validResolutions.Exists(r => r.width == resolution.width && r.height == resolution.height))
            {
                validResolutions.Add(resolution);
            }
        }

        resolutionDropdown.ClearOptions();

        // 해상도 목록은 낮은 → 높은 순서. 현재 해상도가 목록에 없으면 가장 높은 해상도를 기본값으로 쓴다.
        validResolutions.Sort((a, b) => a.width != b.width ? a.width.CompareTo(b.width) : a.height.CompareTo(b.height));
        resolutions = validResolutions.ToArray();

        List<string> options = new List<string>();
        int currentIndex = Mathf.Max(0, resolutions.Length - 1);

        for (int i = 0; i < resolutions.Length; i++)
        {
            string option =
                resolutions[i].width + " x " +
                resolutions[i].height;

            options.Add(option);

            // 현재 해상도와 동일한 항목 찾기
            if (resolutions[i].width == Screen.width &&
                resolutions[i].height == Screen.height)
            {
                currentIndex = i;
            }
        }

        // 만약 현재 해상도가 16:9 목록에 없다면
        // 가장 높은 해상도를 기본값으로 사용
        if (resolutions.Length == 0)
        {
            Debug.LogWarning(
                "[SettingManager] 지정된 화면비율의 해상도를 찾을 수 없습니다."
            );

            return;
        }

        resolutionDropdown.AddOptions(options);

        resolutionDropdown.value = currentIndex;
        resolutionDropdown.RefreshShownValue();
    }

    //====================================================
    // DISPLAY MODE
    //====================================================

    void InitializeDisplayMode()
    {
        displayModeDropdown.ClearOptions();

        displayModeDropdown.AddOptions(new List<string>
        {
            "Windowed",
            "Borderless",
            "Fullscreen"
        });
    }

    //====================================================
    // LOAD SETTINGS
    //====================================================

    void LoadSettings()
    {
        float master = PlayerPrefs.GetFloat("MasterVolume", 1f);
        float bgm = PlayerPrefs.GetFloat("BGMVolume", 1f);
        float sfx = PlayerPrefs.GetFloat("SFXVolume", 1f);

        // 해상도는 목록 순번이 아니라 가로·세로 값으로 저장한다 (모니터가 바뀌어도 같은 해상도 유지)
        int resolution = FindResolutionIndex(
            PlayerPrefs.GetInt(ResolutionWidthKey, 0),
            PlayerPrefs.GetInt(ResolutionHeightKey, 0),
            resolutionDropdown.value);

        // 기본값은 프로젝트 설정과 같은 Borderless(창 모드 전체화면)
        int displayMode =
            PlayerPrefs.GetInt("DisplayMode", DefaultDisplayMode);

        // 저장된 해상도 인덱스가 현재 목록보다 큰 경우 방지
        resolution = Mathf.Clamp(
            resolution,
            0,
            resolutionDropdown.options.Count - 1
        );

        displayMode = Mathf.Clamp(displayMode, 0, 2);

        masterSlider.SetValueWithoutNotify(master);
        bgmSlider.SetValueWithoutNotify(bgm);
        sfxSlider.SetValueWithoutNotify(sfx);

        resolutionDropdown.SetValueWithoutNotify(resolution);
        displayModeDropdown.SetValueWithoutNotify(displayMode);

        ApplyAudio(master, bgm, sfx);
        ApplyResolution(resolution);
        ApplyDisplayMode(displayMode);
    }

    //====================================================
    // AUDIO APPLY
    //====================================================

    void ApplyAudio(float master, float bgm, float sfx)
    {
        AudioManager.Instance.SetMasterVolume(master);
        AudioManager.Instance.SetBGMVolume(bgm);
        AudioManager.Instance.SetSFXVolume(sfx);
    }

    public void SetMaster(float value)
    {
        if (AudioManager.Instance == null) return;
        bool changed = !Mathf.Approximately(AudioManager.Instance.GetMasterVolume(), Mathf.Clamp01(value));
        AudioManager.Instance.SetMasterVolume(value);
        if (changed) PlayVolumeAdjustment();
    }

    public void SetBGM(float value)
    {
        if (AudioManager.Instance == null) return;
        bool changed = !Mathf.Approximately(AudioManager.Instance.GetBGMVolume(), Mathf.Clamp01(value));
        AudioManager.Instance.SetBGMVolume(value);
        if (changed) PlayVolumeAdjustment();
    }

    public void SetSFX(float value)
    {
        if (AudioManager.Instance == null) return;
        bool changed = !Mathf.Approximately(AudioManager.Instance.GetSFXVolume(), Mathf.Clamp01(value));
        AudioManager.Instance.SetSFXVolume(value);
        if (changed) PlayVolumeAdjustment();
    }

    private void PlayVolumeAdjustment()
    {
        if (!settingsLoaded || Time.unscaledTime - lastVolumeSoundTime < 0.14f) return;
        lastVolumeSoundTime = Time.unscaledTime;
        UISound.Play(UISoundId.VolumeAdjust);
    }

    //====================================================
    // DISPLAY APPLY
    //====================================================

    private const string ResolutionWidthKey = "ResolutionWidth";
    private const string ResolutionHeightKey = "ResolutionHeight";
    private const int DefaultDisplayMode = 1;

    private int FindResolutionIndex(int width, int height, int fallback)
    {
        if (resolutions != null && width > 0 && height > 0)
        {
            for (int i = 0; i < resolutions.Length; i++)
            {
                if (resolutions[i].width == width && resolutions[i].height == height)
                    return i;
            }
        }

        return fallback;
    }

    public void SetResolution(int index)
    {
        if (resolutions == null || resolutions.Length == 0)
            return;

        if (index < 0 || index >= resolutions.Length)
            return;

        Resolution res = resolutions[index];

        if (settingsLoaded && appliedResolutionIndex != index)
            UISound.Play(UISoundId.DisplayAdjust);
        appliedResolutionIndex = index;

        Screen.SetResolution(
            res.width,
            res.height,
            Screen.fullScreenMode
        );

        PlayerPrefs.SetInt(ResolutionWidthKey, res.width);
        PlayerPrefs.SetInt(ResolutionHeightKey, res.height);
    }

    public void SetDisplayMode(int mode)
    {
        if (mode < 0 || mode > 2) return;
        if (settingsLoaded && appliedDisplayMode != mode)
            UISound.Play(UISoundId.DisplayAdjust);
        appliedDisplayMode = mode;
        switch (mode)
        {
            case 0:
                Screen.fullScreenMode =
                    FullScreenMode.Windowed;
                break;

            case 1:
                Screen.fullScreenMode =
                    FullScreenMode.FullScreenWindow;
                break;

            case 2:
                Screen.fullScreenMode =
                    FullScreenMode.ExclusiveFullScreen;
                break;
        }

        PlayerPrefs.SetInt("DisplayMode", mode);
    }

    void ApplyResolution(int index)
    {
        SetResolution(index);
    }

    void ApplyDisplayMode(int mode)
    {
        SetDisplayMode(mode);
    }

    //====================================================
    // RESET
    //====================================================

    public void ResetSettings()
    {
        masterSlider.value = 1f;
        bgmSlider.value = 1f;
        sfxSlider.value = 1f;

        // 가장 높은 해상도 선택
        resolutionDropdown.value =
            resolutionDropdown.options.Count - 1;

        displayModeDropdown.value = DefaultDisplayMode;

        SetMaster(1f);
        SetBGM(1f);
        SetSFX(1f);

        SetResolution(resolutionDropdown.value);
        SetDisplayMode(DefaultDisplayMode);
    }
}
