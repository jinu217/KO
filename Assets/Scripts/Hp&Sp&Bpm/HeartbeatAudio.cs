using UnityEngine;
using UnityEngine.Audio;
using System.Collections;

// HeartbeatAudio
// - BPM 단계(A~D)에 따라 심장 박동 소리의 볼륨/피치를 조절
// - BPM 단계가 높아질수록 BGM/SFX 그룹에 로우패스를 걸어 주변 소리를 먹먹하게 만듦
// - HeartBeatUI가 박동할 때 PlayBeat()를 호출해서 소리를 냄
// - 기계장비가 machineHeartCount개 이상이면 기계 심장 소리를 직접 반복 재생
public class HeartbeatAudio : MonoBehaviour
{
    public static HeartbeatAudio Instance { get; private set; }

    //============== 추가: 기계 심장 박동 알림 ==============
    // 기계 심장이 박동할 때마다 호출됩니다. (false=첫 번째 박동, true=두 번째 박동)
    // MachineHeartShake가 이 알림을 받아서 박동에 맞춰 흔들립니다.
    public static event System.Action<bool> OnMachineBeat;
    //======================================================
    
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

    //============== 추가: 기계 심장 단계별 설정 ==============
    [System.Serializable]
    public class MachineRankSetting
    {
        [Range(0f, 1f)] public float volume = 0.6f;
        [Range(0.5f, 2f)] public float pitch = 1f;
        [Tooltip("두근두근 한 쌍이 끝난 뒤 다음 박동까지 쉬는 시간(초). 작을수록 빠르게 뜁니다.")]
        public float delay = 0.85f;
    }
    //========================================================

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

    [Range(0f, 1f)] public float secondBeatVolumeRatio = 0.2f;
    [Range(0.5f, 1.5f)] public float secondBeatPitchRatio = 0.5f;
    //===================================

    //============== 재생 구간 (파일에 박동이 여러 번 들어있을 때) ==============
    [Header("재생 구간 (파일에 박동이 여러 번 들어있을 때)")]
    [Tooltip("첫 번째 박동이 시작되는 시간(초)")]
    public float beatStartTime = 0f;

    [Tooltip("첫 번째 박동 재생 길이(초). 0이면 구간 설정 없이 파일 전체를 재생합니다.")]
    public float beatLength = 0.7f;

    [Tooltip("두 번째 박동이 시작되는 시간(초). 두 번째 길이가 0보다 클 때만 사용됩니다.")]
    public float secondBeatStartTime = 1f;

    [Tooltip("두 번째 박동 재생 길이(초). 0이면 첫 번째 구간을 그대로 재사용합니다.")]
    public float secondBeatLength = 1.7f;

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

    //============== 기계 심장 ==============
    [Header("기계 심장")]
    [Tooltip("기계장비가 이 개수 이상이면 기계 심장 소리로 바뀌고 먹먹함이 해제됩니다.")]
    public int machineHeartCount = 5;
    //========================================

    //============== 추가: 기계 심장 소리 ==============
    [Header("기계 심장 소리")]
    [Tooltip("기계 심장 첫 번째 박동 소리")]
    public AudioClip machineBeatClip;

    [Tooltip("기계 심장 두 번째 박동 소리. 비워두면 첫 번째 소리를 재사용합니다.")]
    public AudioClip machineSecondBeatClip;

    [Range(0f, 1f)] public float machineSecondBeatVolumeRatio = 0.7f;
    [Range(0.5f, 1.5f)] public float machineSecondBeatPitchRatio = 0.95f;

    [Tooltip("첫 번째 박동 후 두 번째 박동까지의 간격(초). 기존 HeartBeatUI 박동과 비슷한 값입니다.")]
    public float machineSecondBeatDelay = 0.16f;

    [Header("기계 심장 재생 구간 (파일에 박동이 여러 번 들어있을 때, 0이면 전체 재생)")]
    public float machineBeatStartTime = 0f;
    public float machineBeatLength = 0f;
    public float machineSecondBeatStartTime = 0f;
    public float machineSecondBeatLength = 0f;

    [Header("기계 심장 전체 볼륨")]
    [Tooltip("기계 심장 소리 전체 크기 배율 (모든 단계에 곱해집니다). 낮출수록 작아집니다.")]
    [Range(0f, 1f)] public float machineVolumeScale = 0.5f;

    [Header("기계 심장 단계별 설정 (0=A, 1=B, 2=C, 3=D) - 전부 같게 하면 일정한 박동")]
    public MachineRankSetting[] machineRanks = new MachineRankSetting[]
    {
        new MachineRankSetting { volume = 0.45f, pitch = 0.95f, delay = 0.85f }, // A
        new MachineRankSetting { volume = 0.65f, pitch = 1.00f, delay = 0.55f }, // B
        new MachineRankSetting { volume = 0.85f, pitch = 1.10f, delay = 0.32f }, // C
        new MachineRankSetting { volume = 1.00f, pitch = 1.20f, delay = 0.16f }, // D
    };
    //=================================================

    private const float NormalHz = 22000f;

    private AudioSource sourceA;
    private AudioSource sourceB;
    private Coroutine segmentRoutineA;
    private Coroutine segmentRoutineB;
    private Coroutine machineRoutine;   //대화 연출 등으로 기계 심장 소리를 멈춘 상태
    private bool machineHeartSuppressed;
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

    //============== 추가: 기계 심장 상태 확인 ==============
    bool IsMachineHeart()
    {
        return EndingManager.Instance != null &&
               EndingManager.Instance.MachineEquipmentCount >= machineHeartCount;
    }
    //======================================================

    //============== 추가: 설정창 효과음 볼륨 ==============
    // 심장 소리는 먹먹함의 영향을 안 받으려고 SFX 그룹이 아닌 Heartbeat 그룹으로 나가기 때문에
    // 설정창의 효과음 볼륨(AudioManager.GetSFXVolume)을 직접 곱해줍니다.
    float GetSfxVolume()
    {
        return AudioManager.Instance != null
            ? AudioManager.Instance.GetSFXVolume()
            : 1f;
    }
    //=====================================================

    //============== 박동 소리 재생 (HeartBeatUI에서 호출) ==============
    // second=false : 첫 번째 박동, second=true : 두 번째 박동
    public void PlayBeat(string rank, bool second)
    {
        if (beatClip == null || ranks == null || ranks.Length == 0) return;

        //============== 추가: 기계 심장일 때는 일반 박동 소리를 내지 않음 ==============
        if (IsMachineHeart()) return;
        //==============================================================================

        RankSetting s = ranks[Mathf.Clamp(RankToIndex(rank), 0, ranks.Length - 1)];

        float volume = s.volume * (second ? secondBeatVolumeRatio : 1f) * GetSfxVolume();
        float pitch = s.pitch * (second ? secondBeatPitchRatio : 1f);

        // 이번 박동에 쓸 파일과 구간 정하기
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

        PlayClip(clip, start, length, volume, pitch, second);   // 추가: 공통 재생 함수 사용
    }
    //==================================================================

    //============== 추가: 공통 재생 (구간 설정이 없으면 전체 재생) ==============
    void PlayClip(AudioClip clip, float start, float length, float volume, float pitch, bool second)
    {
        AudioSource src = second ? sourceB : sourceA;

        // 구간 설정이 없으면 기존처럼 전체 재생
        if (length <= 0f && start <= 0f)
        {
            // 이전 구간 정지 루틴이 남아 있으면 정리하고 볼륨을 복구
            CancelSegment(second);

            src.volume = 1f;
            src.pitch = pitch;
            src.PlayOneShot(clip, volume);
            return;
        }

        PlaySegment(src, clip, start, length, volume, pitch, second);
    }

    void CancelSegment(bool second)
    {
        if (second)
        {
            if (segmentRoutineB != null) StopCoroutine(segmentRoutineB);
            segmentRoutineB = null;
        }
        else
        {
            if (segmentRoutineA != null) StopCoroutine(segmentRoutineA);
            segmentRoutineA = null;
        }
    }
    //========================================================================

    //============== 파일의 일부 구간만 재생 ==============
    void PlaySegment(AudioSource src, AudioClip clip, float start, float length, float volume, float pitch, bool second)
    {
        // 이 소스에서 재생 중이던 구간 정지 루틴이 있으면 정리 (다음 박동을 끊지 않도록)
        CancelSegment(second);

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
        UpdateMachineHeart();   // 추가
    }

    //============== 추가: 기계 심장 시작/중지 ==============
    // 기계장비가 machineHeartCount개 이상이 되면 두근두근 루프를 시작하고,
    // 그 아래로 내려가면 멈춥니다.
    // 타이틀/엔딩처럼 PlayerStatus가 없는 씬에서는 소리를 내지 않습니다.
    void UpdateMachineHeart()
    {
        // 추가: 정지 요청(machineHeartSuppressed)이 걸려 있으면 기계 심장 루프를 켜지 않음
        bool machine = IsMachineHeart() && playerStatus != null && !machineHeartSuppressed;

        if (machine && machineRoutine == null)
        {
            machineRoutine = StartCoroutine(MachineHeartLoop());
        }
        else if (!machine && machineRoutine != null)
        {
            StopCoroutine(machineRoutine);
            machineRoutine = null;
        }
    }

    //============== 추가: 기계 심장 소리 정지 / 재개 ==============
    // 영애 대화처럼 몰입이 필요한 구간에서 기계 심장 소리를 끄고(true) 다시 켭니다(false).
    // - true : 박동 루프를 멈추고, 이미 울리고 있는 소리는 fadeTime 동안 줄여서 끕니다.
    // - false: 정지 요청을 해제합니다. UpdateMachineHeart가 루프를 다시 시작합니다.
    // 기계 심장이 아닐 때(5개 미만)는 멈출 루프가 없으므로 아무 일도 일어나지 않습니다.
    public void SetMachineHeartSuppressed(bool suppressed, float fadeTime = 0.3f)
    {
        if (machineHeartSuppressed == suppressed)
            return;

        machineHeartSuppressed = suppressed;

        if (!suppressed)
            return;

        // 즉시 루프 중단 (다음 프레임 Update를 기다리지 않음)
        if (machineRoutine == null)
            return;

        StopCoroutine(machineRoutine);
        machineRoutine = null;

        StartCoroutine(FadeOutBeatSources(fadeTime));
    }

    // 박동 소리가 울리던 두 소스를 서서히 줄인 뒤 정지합니다.
    IEnumerator FadeOutBeatSources(float duration)
    {
        CancelSegment(false);
        CancelSegment(true);

        float startA = sourceA.volume;
        float startB = sourceB.volume;
        float t = 0f;

        while (t < duration)
        {
            // 페이드 도중 정지 요청이 해제되면 중단 (다음 박동이 볼륨을 다시 설정함)
            if (!machineHeartSuppressed)
                yield break;

            t += Time.unscaledDeltaTime;
            float k = 1f - Mathf.Clamp01(t / duration);

            sourceA.volume = startA * k;
            sourceB.volume = startB * k;
            yield return null;
        }

        sourceA.Stop();
        sourceB.Stop();
        sourceA.volume = 1f;
        sourceB.volume = 1f;
    }
    //=============================================================

    IEnumerator MachineHeartLoop()
    {
        while (true)
        {
            // BPM 단계(A~D)에 따라 기계 심장 설정을 고름 (기존 심장과 동일하게 동작)
            MachineRankSetting s = GetMachineRankSetting();

            // 첫 번째 박동
            PlayMachineBeat(s, false);

            yield return new WaitForSeconds(machineSecondBeatDelay);

            // 두 번째 박동
            PlayMachineBeat(s, true);

            yield return new WaitForSeconds(Mathf.Max(0.05f, s.delay));
        }
    }

    // 현재 BPM 단계에 맞는 기계 심장 설정을 돌려줍니다. 박동마다 새로 읽으므로 단계가 바뀌면 바로 반영됩니다.
    MachineRankSetting GetMachineRankSetting()
    {
        MachineRankSetting s = null;

        if (machineRanks != null && machineRanks.Length > 0)
        {
            int idx = 0;

            if (playerStatus != null)
                idx = Mathf.Clamp(RankToIndex(playerStatus.GetBPMRank()), 0, machineRanks.Length - 1);

            s = machineRanks[idx];
        }

        return s ?? new MachineRankSetting();
    }

    void PlayMachineBeat(MachineRankSetting s, bool second)
    {
        OnMachineBeat?.Invoke(second);
        AudioClip clip;
        float start;
        float length;

        if (second)
        {
            if (machineSecondBeatClip != null)
            {
                clip = machineSecondBeatClip;
                start = machineSecondBeatStartTime;
                length = machineSecondBeatLength;
            }
            else if (machineSecondBeatLength > 0f)
            {
                clip = machineBeatClip;
                start = machineSecondBeatStartTime;
                length = machineSecondBeatLength;
            }
            else
            {
                clip = machineBeatClip;
                start = machineBeatStartTime;
                length = machineBeatLength;
            }
        }
        else
        {
            clip = machineBeatClip;
            start = machineBeatStartTime;
            length = machineBeatLength;
        }

        if (clip == null) return;

        // 단계별 볼륨 × 기계 심장 전체 볼륨 × (두 번째 박동 비율) × 설정창 효과음 볼륨
        float volume = s.volume * machineVolumeScale * (second ? machineSecondBeatVolumeRatio : 1f) * GetSfxVolume();
        float pitch = s.pitch * (second ? machineSecondBeatPitchRatio : 1f);

        PlayClip(clip, start, length, volume, pitch, second);
    }
    //======================================================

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

        // 기계 심장이면 먹먹함 해제
        if (!IsMachineHeart() && playerStatus != null && ranks != null && ranks.Length > 0)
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
        // 추가: 오브젝트가 꺼지면 코루틴이 멈추므로 참조도 비워서 다시 켜졌을 때 재시작되게 함
        machineRoutine = null;
        segmentRoutineA = null;
        segmentRoutineB = null;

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