using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

// AudioManager
// - 게임 전체 오디오 시스템 관리
// - BGM / SFX 재생 처리
// - 볼륨 적용 (AudioMixer 연동)
// - 설정값 저장 / 로드

public enum WorldSoundId { EnemyProjectileLaunch, BoxHit, BoxBreak, TrapHurt, PortalUse, JarHit, JarBreak, RumHit, PlayerDash, PlayerLand, PlayerJump, SwordWaveBreak, SwordWaveLaunch, Stage2Rock1, Stage2Rock2, Stage2Rock3, Stage2Rock4, Stage2Rock5, EnemySwordSwing, EnemyDaggerSwing, EnemyBluntSwing, Boss4Jab, Boss4Punch, Boss4FistBump, Boss4Groggy, Boss4WeavingStep }

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance;

    //============== Mixer & Sources ==============
    [Header("Audio Mixer")]
    public AudioMixer audioMixer;

    [Header("Audio Sources")]
    public AudioSource bgmSource;
    public AudioSource sfxSource;
    private UIAudioLibrary uiLibrary;
    private AudioSource combatSource;
    private AudioClip bossDoorClip;
    private readonly AudioClip[] worldClips = new AudioClip[System.Enum.GetValues(typeof(WorldSoundId)).Length];
    private readonly AudioClip[] combatClips = new AudioClip[5];
    private readonly AudioClip[,,] impactClips = new AudioClip[5, 2, 3];
    private readonly AudioClip[,] swingClips = new AudioClip[4, 3];
    private readonly int[] swingVariants = new int[4];
    private float lastSwingTime = -100f;
    private readonly float[] lastCombatTimes = { -100f, -100f, -100f, -100f, -100f };
    private int lastUISoundFrame = -1;
    private UISoundId lastUISound;
    private AudioClip sequenceA;
    private AudioClip sequenceB;
    private bool sequencePlayingB;
    private bool bgmPaused;
    private bool sceneBGMActive;
    private bool loadingAudioActive;
    private readonly System.Collections.Generic.Dictionary<AudioSource, bool> loadingAudioSources =
        new System.Collections.Generic.Dictionary<AudioSource, bool>();

    // Loading pauses gameplay, but scene music and SFX keep using the audio clock.
    public void SetLoadingAudioActive(bool active)
    {
        loadingAudioActive = active;
        if (active)
        {
            KeepLoadingAudioPlaying(bgmSource);
            KeepLoadingAudioPlaying(sfxSource);
            KeepLoadingAudioPlaying(combatSource);
        }
        else
        {
            foreach (var entry in loadingAudioSources)
                if (entry.Key != null) entry.Key.ignoreListenerPause = entry.Value;
            loadingAudioSources.Clear();
        }
    }

    private void KeepLoadingAudioPlaying(AudioSource source)
    {
        if (source == null) return;
        if (!loadingAudioSources.ContainsKey(source))
            loadingAudioSources.Add(source, source.ignoreListenerPause);
        source.ignoreListenerPause = true;
    }
    private float musicGainDb;
    //프롤로그
    private Coroutine bgmSwapRoutine;
    private int sceneLoadVersion;

    //============== PlayerPrefs Key ==============
    private const string MASTER_KEY = "MasterVolume";
    private const string BGM_KEY = "BGMVolume";
    private const string SFX_KEY = "SFXVolume";

    //============== 초기화 ==============
    void Awake()
    {
        // 싱글톤 유지
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(transform.root.gameObject);
        uiLibrary = Resources.Load<UIAudioLibrary>("Audio/UIAudioLibrary");
        bossDoorClip = Resources.Load<AudioClip>("Audio/World/BossDoorRattle");
        for (int i = 0; i < worldClips.Length; i++)
            worldClips[i] = Resources.Load<AudioClip>("Audio/World/" + (WorldSoundId)i);
        if (bgmSource == null) bgmSource = gameObject.AddComponent<AudioSource>();
        if (sfxSource == null) sfxSource = gameObject.AddComponent<AudioSource>();
        if (uiLibrary != null)
        {
            audioMixer = uiLibrary.mixer;
            bgmSource.outputAudioMixerGroup = uiLibrary.bgmGroup;
            sfxSource.outputAudioMixerGroup = uiLibrary.sfxGroup;
        }
        bgmSource.playOnAwake = sfxSource.playOnAwake = false;
        bgmSource.spatialBlend = sfxSource.spatialBlend = 0f;
        sfxSource.ignoreListenerPause = true;
        combatSource = gameObject.AddComponent<AudioSource>();
        combatSource.playOnAwake = false;
        combatSource.spatialBlend = 0f;
        combatSource.outputAudioMixerGroup = sfxSource.outputAudioMixerGroup;
        for (int i = 0; i < combatClips.Length; i++)
            combatClips[i] = Resources.Load<AudioClip>("Audio/Combat/" +
                (i == (int)CombatSoundId.Hit ? "PlayerHurt_First" :
                 i == (int)CombatSoundId.Critical ? "Critical_A" :
                 i == (int)CombatSoundId.PlayerDeath ? "PlayerDeath_Original" :
                 i == (int)CombatSoundId.PlayerHurt ? "PlayerHurt_TrapOriginal" : ((CombatSoundId)i).ToString()));
        for (int stage = 0; stage < 5; stage++)
            for (int type = 0; type < 2; type++)
                for (int variant = 0; variant < 3; variant++)
                    impactClips[stage, type, variant] = Resources.Load<AudioClip>(
                        $"Audio/Combat/Impacts/Stage{stage + 1}_{(type == 0 ? "Hit" : "Critical")}_{variant + 1:00}");
        string[] weapons = { "Sword", "Blunt", "Spear", "Scythe" };
        for (int weapon = 0; weapon < weapons.Length; weapon++)
            for (int variant = 0; variant < 3; variant++)
                swingClips[weapon, variant] = Resources.Load<AudioClip>($"Audio/Combat/Swings/{weapons[weapon]}_{variant + 1:00}");
    }

    private void OnEnable()
    {
        if (Instance == this) SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Start()
    {
        LoadVolume();
        ApplySceneBGM(SceneManager.GetActiveScene().name);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single)
        {
            sceneLoadVersion++;   // 진행 중이던 BGM 교체 취소
            if (bgmSwapRoutine != null)
            {
                StopCoroutine(bgmSwapRoutine);
                bgmSwapRoutine = null;
                bgmFading = false;
                SetBGMVolume(GetBGMVolume());
            }
            ApplySceneBGM(scene.name);
        }
    }

    private void ApplySceneBGM(string sceneName)
    {
        if (uiLibrary == null || bgmSource == null) return;

        AudioClip clip = null;
        AudioClip nextClip = null;
        if (sceneName == "Tutorial_0" || sceneName == "Tutorial_N")
            clip = uiLibrary.tutorialBGM;
        else if (sceneName == "Town_0" || sceneName == "Town_N")
            clip = uiLibrary.townBGM;
        else if (sceneName == "DeathScene")
            clip = uiLibrary.deathBGM;
        else if (sceneName.StartsWith("Stage", System.StringComparison.Ordinal))
        {
            string[] parts = sceneName.Substring(5).Split('-');
            if (parts.Length == 2 && int.TryParse(parts[0], out int stage) &&
                int.TryParse(parts[1], out int room) && uiLibrary.stageMusic != null &&
                stage >= 1 && stage <= uiLibrary.stageMusic.Length)
            {
                UIAudioLibrary.StageMusic music = uiLibrary.stageMusic[stage - 1];
                if (music != null)
                {
                    switch (room)
                    {
                        case 1:
                        case 2: clip = music.fieldA; break;
                        case 4:
                        case 5: clip = music.fieldB; break;
                        case 3: clip = music.midBossA; nextClip = music.midBossB; break;
                        case 6: clip = music.mainBossA; nextClip = music.mainBossB; break;
                    }
                }
            }
        }

        if (clip != null)
        {
            if (nextClip != null) PlayBGMSequence(clip, nextClip);
            else PlayBGM(clip);
            sceneBGMActive = true;
        }
        else if (sceneBGMActive)
        {
            StopBGM();
            bgmSource.clip = null;
        }
    }

    private void PlayBGMSequence(AudioClip first, AudioClip second)
    {
        if (sequenceA == first && sequenceB == second &&
            (bgmSource.isPlaying || bgmPaused)) return;

        PlayBGM(first, false);
        sequenceA = first;
        sequenceB = second;
        sequencePlayingB = false;
    }

    private void Update()
    {
        bool loading = SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsTransitioning;
        if (loading || loadingAudioActive) SetLoadingAudioActive(loading);
        // Pausing must not be mistaken for a track reaching its end.
        if (sequenceA == null || sequenceB == null || bgmSource == null ||
            bgmPaused || bgmFading || (AudioListener.pause && !bgmSource.ignoreListenerPause) || bgmSource.isPlaying) return;
        if (bgmSource.clip == null ||
            bgmSource.clip.loadState != AudioDataLoadState.Loaded) return;

        sequencePlayingB = !sequencePlayingB;
        bgmSource.clip = sequencePlayingB ? sequenceB : sequenceA;
        ApplyMusicVolume(bgmSource.clip);
        bgmSource.loop = false;
        bgmSource.Play();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private float SoundGain(AudioClip clip) => uiLibrary != null ? uiLibrary.GetSoundGain(clip) : 1f;

    public void PlayUI(UISoundId id)
    {
        UIAudioLibrary.Entry entry = uiLibrary != null ? uiLibrary.Find(id) : null;
        if (entry == null || entry.clip == null || sfxSource == null) return;
        // Dropdown callbacks and keyboard navigation can report the same change in one frame.
        if (lastUISoundFrame == Time.frameCount && lastUISound == id) return;
        lastUISoundFrame = Time.frameCount;
        lastUISound = id;
        sfxSource.PlayOneShot(entry.clip, entry.volume * SoundGain(entry.clip));
    }

    public void PlayCombat(CombatSoundId id, int stage = 1)
    {
        int index = (int)id;
        if (index < 0 || index >= combatClips.Length || combatSource == null) return;
        AudioClip clip = combatClips[index];
        if (clip == null) return;
        // One swing can hit several colliders. Keep its sound compact.
        float cooldown = id == CombatSoundId.PlayerHurt ? 0.12f : 0.035f;
        if (Time.unscaledTime - lastCombatTimes[index] < cooldown) return;
        lastCombatTimes[index] = Time.unscaledTime;
        float volume = id == CombatSoundId.Critical ? 0.82f : id == CombatSoundId.PlayerDeath ? 0.40f :
            id == CombatSoundId.PlayerHurt ? 0.68f : id == CombatSoundId.EnemyDeath ? 0.65f : 0.50f;
        combatSource.PlayOneShot(clip, volume * SoundGain(clip));
    }

    public void PlayWorldSound(WorldSoundId id)
    {
        int index = (int)id;
        if (combatSource == null || index < 0 || index >= worldClips.Length || worldClips[index] == null) return;
        float volume = id == WorldSoundId.BoxBreak || id == WorldSoundId.JarBreak ? 0.70f : 0.65f;
        combatSource.PlayOneShot(worldClips[index], volume * SoundGain(worldClips[index]));
    }

    public void PlayStage2Rock(int index, int count)
    {
        int variant = count > 1 ? Mathf.RoundToInt(Mathf.Clamp01((float)index / (count - 1)) * 4f) : 4;
        PlayWorldSound((WorldSoundId)((int)WorldSoundId.Stage2Rock1 + variant));
    }

    public void PlayBossDoor()
    {
        // Gameplay SFX respects listener pause and the existing SFX mixer.
        if (combatSource != null && bossDoorClip != null)
            combatSource.PlayOneShot(bossDoorClip, 0.75f * SoundGain(bossDoorClip));
    }

    public void PlayWeaponSwing(WeaponType weapon)
    {
        int index;
        switch (weapon)
        {
            case WeaponType.Sword: index = 0; break;
            case WeaponType.Blunt: index = 1; break;
            case WeaponType.Dagger: index = 2; break; // Inventory Spear / Attack_SSword.
            case WeaponType.Scythe: index = 3; break; // Attack_Sythe.
            default: return;
        }
        if (combatSource == null || Time.unscaledTime - lastSwingTime < 0.025f) return;
        AudioClip clip = swingClips[index, swingVariants[index] % 3];
        if (clip == null) return;
        lastSwingTime = Time.unscaledTime;
        swingVariants[index]++;
        combatSource.PlayOneShot(clip, 0.60f * SoundGain(clip));
    }

    private void ApplyMusicVolume(AudioClip clip)
    {
        musicGainDb = uiLibrary != null ? uiLibrary.GetMusicGainDb(clip) : 0f;
        // Mixer gain can also raise quiet tracks; AudioSource.volume is limited to 1.
        if (audioMixer != null)
        {
            bgmSource.volume = 1f;
            float userVolume = GetBGMVolume();
            audioMixer.SetFloat("BGMVolume", userVolume <= 0f ? -80f :
                Mathf.Log10(Mathf.Clamp01(userVolume)) * 20f + musicGainDb);
        }
        else bgmSource.volume = Mathf.Clamp01(Mathf.Pow(10f, musicGainDb / 20f));
    }

    // BGM CONTROL
    public void PlayBGM(AudioClip clip, bool loop = true)
    {
        if (clip == null || bgmSource == null) return;

        if (bgmFadeRoutine != null) StopCoroutine(bgmFadeRoutine);
        bgmFadeRoutine = null;
        bgmFading = false;
        sequenceA = sequenceB = null;
        sceneBGMActive = false;
        bgmSource.loop = loop;
        ApplyMusicVolume(clip);
        // 동일 BGM 재생 중이면 무시
        if (bgmSource.clip == clip && bgmSource.isPlaying)
            return;

        bgmPaused = false;
        bgmSource.clip = clip;
        bgmSource.loop = loop;
        bgmSource.Play();
    }

    public void StopBGM()
    {
        sequenceA = sequenceB = null;
        sceneBGMActive = false;
        bgmPaused = false;
        if (bgmSource != null) bgmSource.Stop();
    }

    // ===== 페이드 아웃 =====
    private Coroutine bgmFadeRoutine;
    private bool bgmFading;
    private Coroutine sfxFadeRoutine;

    // BGM만 서서히 줄인 뒤 정지 (끝나면 사용자 볼륨으로 복구)
    public void FadeOutBGM(float duration)
    {
        if (bgmFadeRoutine != null) StopCoroutine(bgmFadeRoutine);

        // 진행 중인 BGM 교체(FadeOutBGMThenPlay)가 있으면 취소
        if (bgmSwapRoutine != null)
        {
            StopCoroutine(bgmSwapRoutine);
            bgmSwapRoutine = null;
        }

        bgmFading = true;

        bgmFadeRoutine = StartCoroutine(FadeOutRoutine("BGMVolume", duration, true));
    }

    // SFX만 서서히 줄인 뒤 정지 (끝나면 사용자 볼륨으로 복구)
    public void FadeOutSFX(float duration)
    {
        if (sfxFadeRoutine != null) StopCoroutine(sfxFadeRoutine);
        sfxFadeRoutine = StartCoroutine(FadeOutRoutine("SFXVolume", duration, false));
    }

    //============== 페이드 아웃 후 다음 BGM 재생 ==============
    // 현재 BGM을 fadeDuration 동안 줄이고 -> gap 만큼 무음 -> next를 재생
    // 중간에 씬이 바뀌면 교체를 취소하고 볼륨만 복구 (다음 씬 BGM을 덮어쓰지 않음)
    public void FadeOutBGMThenPlay(AudioClip next, float fadeDuration, float gap = 0f, bool loop = true)
    {
        if (next == null) return;
        if (bgmFadeRoutine != null) { StopCoroutine(bgmFadeRoutine); bgmFadeRoutine = null; }
        if (bgmSwapRoutine != null) StopCoroutine(bgmSwapRoutine);
        bgmSwapRoutine = StartCoroutine(FadeOutThenPlayRoutine(next, fadeDuration, gap, loop));
    }

    private System.Collections.IEnumerator FadeOutThenPlayRoutine(AudioClip next, float fadeDuration, float gap, bool loop)
    {
        int version = sceneLoadVersion;
        bgmFading = true;

        //============== 페이드 아웃 ==============
        if (audioMixer != null && fadeDuration > 0f && bgmSource != null && bgmSource.isPlaying)
        {
            audioMixer.GetFloat("BGMVolume", out float startDb);
            float t = 0f;
            while (t < fadeDuration)
            {
                if (version != sceneLoadVersion)
                {
                    SetBGMVolume(GetBGMVolume());
                    bgmSwapRoutine = null;
                    yield break;
                }
                t += Time.unscaledDeltaTime;
                float vol = 1f - Mathf.Clamp01(t / fadeDuration);
                float db = vol <= 0.0001f ? -80f : Mathf.Log10(vol) * 20f;
                audioMixer.SetFloat("BGMVolume", Mathf.Max(-80f, startDb + db));
                yield return null;
            }
        }
        StopBGM();

        //============== 무음 구간 ==============
        float g = 0f;
        while (g < gap)
        {
            if (version != sceneLoadVersion)
            {
                SetBGMVolume(GetBGMVolume());
                bgmSwapRoutine = null;
                yield break;
            }
            g += Time.unscaledDeltaTime;
            yield return null;
        }

        //============== 다음 BGM 재생 ==============
        if (version != sceneLoadVersion)
        {
            SetBGMVolume(GetBGMVolume());
            bgmSwapRoutine = null;
            yield break;
        }
        PlayBGM(next, loop);   // ApplyMusicVolume이 믹서 볼륨을 곡 기준으로 복구
        bgmSwapRoutine = null;
    }

    //============== BGM 교체 (이전 BGM 페이드 아웃 → 새 BGM 페이드 인) ==============
    // 기존 BGM을 fadeOut 동안 줄인 뒤 next를 재생하고, fadeIn 동안 서서히 키웁니다.
    public void SwapBGM(AudioClip next, float fadeOut, float fadeIn, bool loop = true)
    {
        if (next == null) return;
        StartBGMSwap(next, fadeOut, fadeIn, loop);
    }

    // 현재 씬에 지정된 원래 BGM으로 복귀 (기존 BGM 페이드 아웃 → 씬 BGM 페이드 인)
    public void RestoreSceneBGM(float fadeOut = 1f, float fadeIn = 1f)
    {
        StartBGMSwap(null, fadeOut, fadeIn, true);
    }

    private void StartBGMSwap(AudioClip next, float fadeOut, float fadeIn, bool loop)
    {
        if (bgmFadeRoutine != null) { StopCoroutine(bgmFadeRoutine); bgmFadeRoutine = null; }
        if (bgmSwapRoutine != null) StopCoroutine(bgmSwapRoutine);
        bgmSwapRoutine = StartCoroutine(BGMSwapRoutine(next, fadeOut, fadeIn, loop));
    }

    // next가 null이면 현재 씬의 원래 BGM(ApplySceneBGM)을 재생합니다.
    private System.Collections.IEnumerator BGMSwapRoutine(AudioClip next, float fadeOut, float fadeIn, bool loop)
    {
        int version = sceneLoadVersion;
        bgmFading = true;

        //============== 이전 BGM 페이드 아웃 ==============
        if (audioMixer != null && fadeOut > 0f && bgmSource != null && bgmSource.isPlaying)
        {
            audioMixer.GetFloat("BGMVolume", out float startDb);
            float t = 0f;
            while (t < fadeOut)
            {
                if (version != sceneLoadVersion)
                {
                    SetBGMVolume(GetBGMVolume());
                    bgmSwapRoutine = null;
                    yield break;
                }
                t += Time.unscaledDeltaTime;
                float vol = 1f - Mathf.Clamp01(t / fadeOut);
                float db = vol <= 0.0001f ? -80f : Mathf.Log10(vol) * 20f;
                audioMixer.SetFloat("BGMVolume", Mathf.Max(-80f, startDb + db));
                yield return null;
            }
        }

        // 페이드 중에 씬이 바뀌었다면 새 씬의 BGM을 덮어쓰지 않고 볼륨만 복구
        if (version != sceneLoadVersion)
        {
            SetBGMVolume(GetBGMVolume());
            bgmSwapRoutine = null;
            yield break;
        }

        StopBGM();

        //============== 새 BGM 재생 ==============
        if (next != null)
        {
            PlayBGM(next, loop);   // bgmFading 해제 + 믹서 볼륨을 곡 기준으로 설정
        }
        else
        {
            bgmFading = false;
            SetBGMVolume(GetBGMVolume());
            ApplySceneBGM(SceneManager.GetActiveScene().name);
        }

        //============== 새 BGM 페이드 인 ==============
        if (audioMixer != null && fadeIn > 0f && bgmSource != null && bgmSource.isPlaying)
        {
            float userVolume = GetBGMVolume();
            float targetDb = userVolume <= 0f
                ? -80f
                : Mathf.Log10(Mathf.Clamp01(userVolume)) * 20f + musicGainDb;

            audioMixer.SetFloat("BGMVolume", -80f);

            float t = 0f;
            while (t < fadeIn)
            {
                t += Time.unscaledDeltaTime;
                float vol = Mathf.Clamp01(t / fadeIn);
                float db = vol <= 0.0001f ? -80f : Mathf.Log10(vol) * 20f;
                audioMixer.SetFloat("BGMVolume", Mathf.Max(-80f, targetDb + db));
                yield return null;
            }

            audioMixer.SetFloat("BGMVolume", targetDb);
        }

        bgmSwapRoutine = null;
    }

    // 볼륨을 지정해서 재생하는 SFX (번개 소리 등)
    public void PlaySFX(AudioClip clip, float volume)
    {
        if (clip == null || sfxSource == null) return;
        sfxSource.PlayOneShot(clip, Mathf.Clamp01(volume));
    }

    private System.Collections.IEnumerator FadeOutRoutine(string param, float duration, bool isBGM)
    {
        if (audioMixer == null || duration <= 0f)
        {
            if (isBGM)
            {
                bgmFading = false;
                StopBGM();
            }
            else StopSFX();
            yield break;
        }

        audioMixer.GetFloat(param, out float startDb);

        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float vol = 1f - Mathf.Clamp01(t / duration);
            float db = vol <= 0.0001f ? -80f : Mathf.Log10(vol) * 20f;
            audioMixer.SetFloat(param, Mathf.Max(-80f, startDb + db));
            yield return null;
        }

        if (isBGM)
        {
            bgmFading = false;
            StopBGM();
            SetBGMVolume(GetBGMVolume());   // 다음 씬을 위해 복구
            bgmFadeRoutine = null;
        }
        else
        {
            StopSFX();
            SetSFXVolume(GetSFXVolume());   // 다음 씬을 위해 복구
            sfxFadeRoutine = null;
        }
    }

    public void PauseBGM()
    {
        bgmPaused = true;
        if (bgmSource != null) bgmSource.Pause();
    }

    public void ResumeBGM()
    {
        bgmPaused = false;
        if (bgmSource != null) bgmSource.UnPause();
    }

    // SFX CONTROL
    public void PlaySFX(AudioClip clip)
    {
        if (clip == null) return;

        sfxSource.PlayOneShot(clip, SoundGain(clip));
    }

    // SFX 즉시 정지 (PlayOneShot으로 재생 중인 소리 포함)
    public void StopSFX()
    {
        if (sfxSource != null) sfxSource.Stop();
        if (combatSource != null) combatSource.Stop();
    }

    // VOLUME CONTROL
    public void SetMasterVolume(float value) => SetVolume(MASTER_KEY, "MasterVolume", value);
    public void SetBGMVolume(float value) => SetVolume(BGM_KEY, "BGMVolume", value);
    public void SetSFXVolume(float value) => SetVolume(SFX_KEY, "SFXVolume", value);

    private void SetVolume(string prefKey, string mixerParam, float value)
    {
        value = Mathf.Clamp01(value);

        float db = value <= 0f ? -80f : Mathf.Log10(value) * 20f;
        if (value > 0f && mixerParam == "BGMVolume") db += musicGainDb;

        if (audioMixer != null) audioMixer.SetFloat(mixerParam, db);
        PlayerPrefs.SetFloat(prefKey, value);
    }

    // VOLUME GET
    public float GetMasterVolume() => PlayerPrefs.GetFloat(MASTER_KEY, 1f);
    public float GetBGMVolume() => PlayerPrefs.GetFloat(BGM_KEY, 1f);
    public float GetSFXVolume() => PlayerPrefs.GetFloat(SFX_KEY, 1f);

    // LOAD
    private void LoadVolume()
    {
        SetMasterVolume(GetMasterVolume());
        SetBGMVolume(GetBGMVolume());
        SetSFXVolume(GetSFXVolume());
    }
}
