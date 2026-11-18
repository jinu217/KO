using UnityEngine;
using UnityEngine.SceneManagement;

// 기계장비 노이즈 효과(PlayerStressScreenFX)가 켜져 있는 동안 지지직 소리를 낮은 볼륨으로 루프 재생한다.
// PlayerStressScreenFX와 같은 오브젝트에 Bootstrap에서 자동으로 붙는다. (Inspector 설정 없음)
[DisallowMultipleComponent, RequireComponent(typeof(PlayerStressScreenFX))]
public sealed class MachineNoiseAudio : MonoBehaviour
{
    //============== 외부 접근 (영애 대화 등에서 소리를 잠시 끌 때 사용) ==============
    static MachineNoiseAudio instance;
    public static MachineNoiseAudio Instance => instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic() { instance = null; }

    PlayerStressScreenFX fx;
    AudioSource source;
    float currentVolume;

    // 대화 연출 등으로 소리를 잠시 끈 상태 (화면 지지직 효과는 그대로 유지됨)
    bool suppressed;
    float suppressFadeSeconds = 0.5f;

    // suppressed=true : fadeSeconds 동안 서서히 줄여서 끈다. false : 원래 설정대로 다시 켠다.
    public void SetSuppressed(bool value, float fadeSeconds = 0.5f)
    {
        suppressed = value;
        suppressFadeSeconds = Mathf.Max(0.01f, fadeSeconds);
    }

    //============== 초기화 ==============
    void Awake()
    {
        instance = this;
        fx = GetComponent<PlayerStressScreenFX>();
    }

    void OnEnable()
    {
        SceneManager.activeSceneChanged += SceneChanged;
    }

    // 씬이 바뀌면 끈 상태를 풀어서, 대화 중 이동해도 소리가 영구히 꺼지지 않게 한다.
    void SceneChanged(Scene oldScene, Scene newScene)
    {
        suppressed = false;
    }

    // settings는 Bootstrap에서 AddComponent 이후에 연결되므로, 사용 시점에 AudioSource를 만든다.
    void EnsureSource()
    {
        if (source != null) return;
        var s = fx.settings;
        if (s == null || s.machineNoiseLoop == null) return;

        source = gameObject.AddComponent<AudioSource>();
        source.clip = s.machineNoiseLoop;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f;                          // 2D 사운드
        source.volume = 0f;
        source.outputAudioMixerGroup = s.machineNoiseOutput;
    }

    //============== 볼륨 갱신 ==============
    void Update()
    {
        if (fx == null || fx.settings == null) return;
        EnsureSource();
        if (source == null) return;

        var s = fx.settings;
        source.ignoreListenerPause = s.machineNoiseWhilePaused;

        // 노이즈 강도(0~1)에 맞춰 min~max 사이 볼륨. 노이즈가 꺼져 있거나 대화 중이면 0
        float level = fx.CurrentNoiseLevel;
        float target = (!suppressed && level > 0.001f)
            ? Mathf.Lerp(s.machineNoiseMinVolume, s.machineNoiseMaxVolume, Mathf.Clamp01(level))
            : 0f;

        // 끌 때는 대화용 페이드 시간, 평소에는 설정의 페이드 시간을 사용
        float fadeSeconds = suppressed ? suppressFadeSeconds : s.machineNoiseFadeSeconds;

        // Time.timeScale = 0 이어도 동작하도록 unscaled 사용
        float step = (Mathf.Max(0.01f, s.machineNoiseMaxVolume) / Mathf.Max(0.01f, fadeSeconds))
                     * Time.unscaledDeltaTime;
        currentVolume = Mathf.MoveTowards(currentVolume, target, step);
        source.volume = currentVolume;

        if (currentVolume > 0.0001f)
        {
            if (!source.isPlaying) source.Play();
        }
        else if (source.isPlaying)
        {
            source.Stop();
        }
    }

    void OnDisable()
    {
        SceneManager.activeSceneChanged -= SceneChanged;

        if (source != null) source.Stop();
        currentVolume = 0f;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}