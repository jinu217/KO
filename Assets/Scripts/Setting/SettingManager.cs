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

    private readonly List<Vector2Int> resolutions = new List<Vector2Int>();
    private int initialResolutionIndex;
    private static Vector2Int requestedSize;
    private static int requestedMode = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDisplayRequest()
    {
        requestedSize = default;
        requestedMode = -1;
    }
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
        if (resolutionDropdown != null) resolutionDropdown.onValueChanged.AddListener(SetResolution);
        if (displayModeDropdown != null) displayModeDropdown.onValueChanged.AddListener(SetDisplayMode);
    }

    void OnDisable()
    {
        if (masterSlider != null) masterSlider.onValueChanged.RemoveListener(SetMaster);
        if (bgmSlider != null) bgmSlider.onValueChanged.RemoveListener(SetBGM);
        if (sfxSlider != null) sfxSlider.onValueChanged.RemoveListener(SetSFX);
        if (resolutionDropdown != null) resolutionDropdown.onValueChanged.RemoveListener(SetResolution);
        if (displayModeDropdown != null) displayModeDropdown.onValueChanged.RemoveListener(SetDisplayMode);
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
        var current = new Vector2Int(Screen.width, Screen.height);
        var saved = new Vector2Int(PlayerPrefs.GetInt("ResolutionWidth", 0),
                                   PlayerPrefs.GetInt("ResolutionHeight", 0));
        // The legacy index included one entry for each refresh rate.
        int legacyIndex = PlayerPrefs.GetInt("Resolution", -1);
        int index = 0;
        foreach (var mode in Screen.resolutions)
        {
            if (mode.width * targetHeightRatio != mode.height * targetWidthRatio) continue;
            var size = new Vector2Int(mode.width, mode.height);
            if (saved == Vector2Int.zero && index == legacyIndex) saved = size;
            if (!resolutions.Contains(size)) resolutions.Add(size);
            index++;
        }
        if (resolutions.Count == 0) resolutions.Add(current);
        resolutions.Sort((a, b) => a.x.CompareTo(b.x));
        initialResolutionIndex = resolutions.IndexOf(saved);
        if (initialResolutionIndex < 0) initialResolutionIndex = resolutions.IndexOf(current);
        if (initialResolutionIndex < 0) initialResolutionIndex = resolutions.Count - 1;

        resolutionDropdown.ClearOptions();
        resolutionDropdown.AddOptions(resolutions.ConvertAll(size => $"{size.x} x {size.y}"));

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
            "Exclusive Fullscreen"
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

        int resolution = initialResolutionIndex;
        int displayMode = PlayerPrefs.GetInt("DisplayMode", 1);
        if (displayMode < 0 || displayMode >= displayModeDropdown.options.Count) displayMode = 1;

        masterSlider.SetValueWithoutNotify(master);
        bgmSlider.SetValueWithoutNotify(bgm);
        sfxSlider.SetValueWithoutNotify(sfx);

        resolutionDropdown.SetValueWithoutNotify(resolution);
        displayModeDropdown.SetValueWithoutNotify(displayMode);

        ApplyAudio(master, bgm, sfx);
        ApplyDisplay(resolution, displayMode);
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

    public void SetResolution(int index)
    {
        if (settingsLoaded) ApplyDisplay(index, displayModeDropdown.value);
    }

    public void SetDisplayMode(int mode)
    {
        if (settingsLoaded) ApplyDisplay(resolutionDropdown.value, mode);
    }

    private void ApplyDisplay(int index, int mode)
    {
        if (index < 0 || index >= resolutions.Count || mode < 0 || mode >= displayModeDropdown.options.Count) return;
        Vector2Int size = resolutions[index];
        // 씬별 설정 UI가 같은 디스플레이 모드를 다시 요청하지 않도록 한다.
        if (!settingsLoaded && size == requestedSize && mode == requestedMode) return;
        var screenMode = mode switch
        {
            0 => FullScreenMode.Windowed,
            2 => FullScreenMode.ExclusiveFullScreen,
            _ => FullScreenMode.FullScreenWindow
        };
        if (settingsLoaded) UISound.Play(UISoundId.DisplayAdjust);
        if (Screen.width != size.x || Screen.height != size.y || Screen.fullScreenMode != screenMode)
            Screen.SetResolution(size.x, size.y, screenMode);

        requestedSize = size;
        requestedMode = mode;
        PlayerPrefs.SetInt("ResolutionWidth", size.x);
        PlayerPrefs.SetInt("ResolutionHeight", size.y);
        PlayerPrefs.SetInt("DisplayMode", mode);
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
        resolutionDropdown.SetValueWithoutNotify(resolutions.Count - 1);
        displayModeDropdown.SetValueWithoutNotify(1);

        SetMaster(1f);
        SetBGM(1f);
        SetSFX(1f);

        ApplyDisplay(resolutionDropdown.value, 1);
    }
}
