using UnityEngine;
using UnityEngine.Audio;
using System.Collections;

// HeartbeatAudio
// - BPM 단계(A~D)에 따라 심장 박동 소리의 볼륨/피치를 조절
// - BPM 단계가 높아질수록 BGM/SFX 그룹에 로우패스를 걸어 주변 소리를 먹먹하게 만듦
// - HeartBeatUI가 박동할 때 PlayBeat()를 호출해서 소리를 냄
public class HeartbeatAudio : MonoBehaviour
{
    public static HeartbeatAudio Instance { get; private set; }

    //============== 단계별 설정 ==============
    [System.Serializable]
    public class RankSetting
    {
        [Range(0f, 1f)] public float volume = 0.5f;
        [Range(0.5f, 2f)] public float pitch = 1f;
        [Tooltip("이 단계에서 BGM/SFX에 적용할 로우패스 컷오프 (22000 = 먹먹함 없음, 낮을수록 먹먹)")]
        [Range(200f, 22000f)] public float lowpassHz = 22000f;
    }
    //========================================

    //============== 연결 ==============
    [Header("연결")]
    public PlayerStatus playerStatus;

    [Tooltip("심장 소리 전용 Mixer 그룹 (BGM/SFX와 분리해야 먹먹해지지 않습니다)")]
    public AudioMixerGroup heartbeatGroup;
    //=================================

    //============== 사운드 ==============
    [Header("사운드")]
    [Tooltip("첫 번째 박동 소리 (쿵)")]
    public AudioClip beatClip;

    [Tooltip("두 번째 박동 소리 (쿵-쿵의 두 번째). 비워두면 첫 번째 소리 파일을 재사용합니다.")]
    public AudioClip secondBeatClip;

    [Range(0f, 1f)] public float secondBeatVolumeRatio = 0.7f;
    [Range(0.5f, 1.5f)] public float secondBeatPitchRatio = 0.95f;
    //===================================

    //============== 추가: 재생 구간 (파일에 박동이 여러 번 들어있을 때) ==============
    [Header("재생 구간 (파일에 박동이 여러 번 들어있을 때)")]
    [Tooltip("첫 번째 박동이 시작되는 시간(초)")]
    public float beatStartTime = 0f;

    [Tooltip("첫 번째 박동 재생 길이(초). 0이면 구간 설정 없이 파일 전체를 재생합니다.")]
    public float beatLength = 0f;

    [Tooltip("두 번째 박동이 시작되는 시간(초). 두 번째 길이가 0보다 클 때만 사용됩니다.")]
    public float secondBeatStartTime = 0f;

    [Tooltip("두 번째 박동 재생 길이(초). 0이면 첫 번째 구간을 그대로 재사용합니다.")]
    public float secondBeatLength = 0f;

    [Tooltip("구간 끝에서 소리가 뚝 끊기지 않도록 줄이는 시간(초)")]
    public float segmentFadeOut = 0.03f;
    //==================================================================================

    //============== 단계별 값 (A, B, C, D 순서) ==============
    [Header("단계별 설정 (0=A, 1=B, 2=C, 3=D)")]
    public RankSetting[] ranks = new RankSetting[]
    {
        new RankSetting { volume = 0.30f, pitch = 0.90f, lowpassHz = 22000f }, // A 안정
        new RankSetting { volume = 0.50f, pitch = 1.00f, lowpassHz = 8000f  }, // B 긴장
        new RankSetting { volume = 0.75f, pitch = 1.10f, lowpassHz = 3000f  }, // C 위험
        new RankSetting { volume = 1.00f, pitch = 1.20f, lowpassHz = 900f   }, // D 폭주
    };
    //=======================================================

    //============== 먹먹함 ==============
    [Header("먹먹함(로우패스)")]
    [Tooltip("Audio Mixer에서 노출한 BGM 로우패스 파라미터 이름")]
    public string bgmLowpassParam = "BGMLowpass";

    [Tooltip("Audio Mixer에서 노출한 SFX 로우패스 파라미터 이름")]
    public string sfxLowpassParam = "SFXLowpass";

    [Tooltip("먹먹해지고 풀리는 속도 (클수록 빠름)")]
    public float muffleSpeed = 3f;
    //===================================

    //============== 기계 심장 (다음 작업 자리) ==============
    [Header("기계 심장")]
    [Tooltip("기계장비가 이 개수 이상이면 먹먹함을 해제합니다. (기계 심장 소리는 다음 작업에서 추가)")]
    public int machineHeartCount = 5;
    //========================================================

    private const float NormalHz = 22000f;

    private AudioSource sourceA;
    private AudioSource sourceB;
    private Coroutine segmentRoutineA;   // 추가
    private Coroutine segmentRoutineB;   // 추가
    private AudioMixer mixer;
    private float currentLog;
    private float lastAppliedHz = -1f;
    private bool warnedMissingParam;

    void Awake()
    {
        Instance = this;

        sourceA = CreateSource();
        sourceB = CreateSource();

        currentLog = Mathf.Log10(NormalHz);
    }

    void Start()
    {
        if (playerStatus == null)
            playerStatus = FindFirstObjectByType<PlayerStatus>();

        if (playerStatus == null)
            Debug.LogWarning("HeartbeatAudio: PlayerStatus를 찾지 못했습니다.");
    }

    //============== 박동 소리 재생 (HeartBeatUI에서 호출) ==============
    // second=false : 첫 번째 박동, second=true : 두 번째 박동
    public void PlayBeat(string rank, bool second)
    {
        if (beatClip == null || ranks == null || ranks.Length == 0) return;

        RankSetting s = ranks[Mathf.Clamp(RankToIndex(rank), 0, ranks.Length - 1)];

        //============== 효과음 볼륨 슬라이더 반영 ==============
        // 심장 소리는 먹먹함의 영향을 안 받으려고 SFX 그룹이 아닌 Heartbeat 그룹으로 나가기 때문에
        // 설정창의 효과음 볼륨(AudioManager.GetSFXVolume)을 직접 곱해줍니다.
        float sfxVolume = AudioManager.Instance != null
            ? AudioManager.Instance.GetSFXVolume()
            : 1f;
        //======================================================

        float volume = s.volume * (second ? secondBeatVolumeRatio : 1f) * sfxVolume;
        float pitch = s.pitch * (second ? secondBeatPitchRatio : 1f);

        //============== 추가: 이번 박동에 쓸 파일과 구간 정하기 ==============
        AudioClip clip;
        float start;
        float length;

        if (second)
        {
            if (secondBeatClip != null)
            {
                // 두 번째 전용 파일이 있으면 그 파일의 두 번째 구간 설정을 사용
                clip = secondBeatClip;
                start = secondBeatStartTime;
                length = secondBeatLength;
            }
            else if (secondBeatLength > 0f)
            {
                // 같은 파일 안에서 다른 구간을 두 번째 박동으로 사용
                clip = beatClip;
                start = secondBeatStartTime;
                length = secondBeatLength;
            }
            else
            {
                // 두 번째 설정이 없으면 첫 번째 구간을 그대로 재사용
                clip = beatClip;
                start = beatStartTime;
                length = beatLength;
            }
        }
        else
        {
            clip = beatClip;
            start = beatStartTime;
            length = beatLength;
        }
        //====================================================================

        AudioSource src = second ? sourceB : sourceA;

        //============== 추가: 구간 설정이 없으면 기존처럼 전체 재생 ==============
        if (length <= 0f && start <= 0f)
        {
            src.pitch = pitch;
            src.PlayOneShot(clip, volume);
            return;
        }
        //========================================================================

        PlaySegment(src, clip, start, length, volume, pitch, second);
    }
    //==================================================================

    //============== 추가: 파일의 일부 구간만 재생 ==============
    void PlaySegment(AudioSource src, AudioClip clip, float start, float length, float volume, float pitch, bool second)
    {
        // 이 소스에서 재생 중이던 구간 정지 루틴이 있으면 정리 (다음 박동을 끊지 않도록)
        if (second)
        {
            if (segmentRoutineB != null) StopCoroutine(segmentRoutineB);
        }
        else
        {
            if (segmentRoutineA != null) StopCoroutine(segmentRoutineA);
        }

        start = Mathf.Clamp(start, 0f, Mathf.Max(0f, clip.length - 0.01f));

        float playLength = length > 0f
            ? Mathf.Min(length, clip.length - start)
            : clip.length - start;

        src.Stop();
        src.clip = clip;
        src.loop = false;
        src.time = start;
        src.pitch = pitch;
        src.volume = volume;
        src.Play();

        // pitch가 높을수록 실제로는 더 빨리 끝나므로 나눠줍니다.
        float realDuration = playLength / Mathf.Max(0.1f, pitch);

        Coroutine routine = StartCoroutine(StopSegment(src, realDuration, volume));

        if (second) segmentRoutineB = routine;
        else segmentRoutineA = routine;
    }

    IEnumerator StopSegment(AudioSource src, float duration, float startVolume)
    {
        float fade = Mathf.Min(segmentFadeOut, duration);
        float holdTime = Mathf.Max(0f, duration - fade);

        yield return new WaitForSecondsRealtime(holdTime);

        float t = 0f;

        while (t < fade)
        {
            t += Time.unscaledDeltaTime;
            src.volume = startVolume * (1f - Mathf.Clamp01(t / fade));
            yield return null;
        }

        src.Stop();
    }
    //==========================================================

    void Update()
    {
        UpdateMuffle();
    }

    //============== 먹먹함 갱신 ==============
    void UpdateMuffle()
    {
        if (mixer == null)
        {
            if (AudioManager.Instance == null) return;
            mixer = AudioManager.Instance.audioMixer;
            if (mixer == null) return;
        }

        float targetHz = NormalHz;

        bool machineHeart =
            EndingManager.Instance != null &&
            EndingManager.Instance.MachineEquipmentCount >= machineHeartCount;

        if (!machineHeart && playerStatus != null && ranks != null && ranks.Length > 0)
        {
            int idx = Mathf.Clamp(RankToIndex(playerStatus.GetBPMRank()), 0, ranks.Length - 1);
            targetHz = ranks[idx].lowpassHz;
        }

        // 사람 귀는 주파수를 로그로 느끼므로 로그 공간에서 부드럽게 보간
        float targetLog = Mathf.Log10(targetHz);
        float t = 1f - Mathf.Exp(-muffleSpeed * Time.unscaledDeltaTime);
        currentLog = Mathf.Lerp(currentLog, targetLog, t);

        ApplyLowpass(Mathf.Pow(10f, currentLog));
    }

    void ApplyLowpass(float hz)
    {
        if (Mathf.Abs(hz - lastAppliedHz) < 1f) return;
        lastAppliedHz = hz;

        bool okBgm = mixer.SetFloat(bgmLowpassParam, hz);
        bool okSfx = mixer.SetFloat(sfxLowpassParam, hz);

        if ((!okBgm || !okSfx) && !warnedMissingParam)
        {
            warnedMissingParam = true;
            Debug.LogWarning(
                "HeartbeatAudio: Audio Mixer에 로우패스 파라미터가 노출되어 있지 않습니다. " +
                $"({bgmLowpassParam}, {sfxLowpassParam})"
            );
        }
    }
    //=======================================

    //============== 정리: 씬을 나가거나 꺼질 때 먹먹함 해제 ==============
    // AudioMixer는 씬이 바뀌어도 값이 유지되므로 반드시 원래대로 돌려놓아야 합니다.
    void OnDisable()
    {
        ResetLowpass();
    }

    void OnDestroy()
    {
        ResetLowpass();

        if (Instance == this)
            Instance = null;
    }

    void ResetLowpass()
    {
        currentLog = Mathf.Log10(NormalHz);
        lastAppliedHz = -1f;

        if (mixer == null) return;

        mixer.SetFloat(bgmLowpassParam, NormalHz);
        mixer.SetFloat(sfxLowpassParam, NormalHz);
    }
    //=====================================================================

    static int RankToIndex(string rank)
    {
        switch (rank)
        {
            case "A": return 0;
            case "B": return 1;
            case "C": return 2;
            case "D": return 3;
            default: return 0;
        }
    }

    AudioSource CreateSource()
    {
        AudioSource s = gameObject.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.outputAudioMixerGroup = heartbeatGroup;
        return s;
    }
}