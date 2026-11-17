using UnityEngine;

// 기계장비 노이즈 효과(PlayerStressScreenFX)가 켜져 있는 동안 지지직 소리를 낮은 볼륨으로 루프 재생한다.
// PlayerStressScreenFX와 같은 오브젝트에 Bootstrap에서 자동으로 붙는다. (Inspector 설정 없음)
[DisallowMultipleComponent, RequireComponent(typeof(PlayerStressScreenFX))]
public sealed class MachineNoiseAudio : MonoBehaviour
{
    PlayerStressScreenFX fx;
    AudioSource source;
    float currentVolume;

    //============== 초기화 ==============
    void Awake()
    {
        fx = GetComponent<PlayerStressScreenFX>();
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

        // 노이즈 강도(0~1)에 맞춰 min~max 사이 볼륨. 노이즈가 꺼져 있으면 0
        float level = fx.CurrentNoiseLevel;
        float target = level > 0.001f
            ? Mathf.Lerp(s.machineNoiseMinVolume, s.machineNoiseMaxVolume, Mathf.Clamp01(level))
            : 0f;

        // Time.timeScale = 0 이어도 동작하도록 unscaled 사용
        float step = (Mathf.Max(0.01f, s.machineNoiseMaxVolume) / Mathf.Max(0.01f, s.machineNoiseFadeSeconds))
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
        if (source != null) source.Stop();
        currentVolume = 0f;
    }
}