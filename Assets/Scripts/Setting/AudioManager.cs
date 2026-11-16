using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

// AudioManager
// - 게임 전체 오디오 시스템 관리
// - BGM / SFX 재생 처리
// - 볼륨 적용 (AudioMixer 연동)
// - 설정값 저장 / 로드

public enum WorldSoundId { EnemyProjectileLaunch, BoxHit, BoxBreak, TrapHurt, PortalUse, JarHit, JarBreak, RumHit, PlayerDash, PlayerLand, PlayerJump, SwordWaveBreak, SwordWaveLaunch, Stage2Rock1, Stage2Rock2, Stage2Rock3, Stage2Rock4, Stage2Rock5 }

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
    private readonly AudioClip[] worldClips = new AudioClip[18];
    private readonly AudioClip[] combatClips = new AudioClip[4];
    private readonly AudioClip[,,] impactClips = new AudioClip[5, 2, 3];
    private readonly AudioClip[,] swingClips = new AudioClip[4, 3];
    private readonly int[] swingVariants = new int[4];
    private float lastSwingTime = -100f;
    private readonly float[] lastCombatTimes = { -100f, -100f, -100f, -100f };
    private int lastUISoundFrame = -1;
    private UISoundId lastUISound;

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
                 i == (int)CombatSoundId.PlayerHurt ? "Impacts/Stage3_Hit_01" : ((CombatSoundId)i).ToString()));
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
        if (mode == LoadSceneMode.Single) ApplySceneBGM(scene.name);
    }

    private void ApplySceneBGM(string sceneName)
    {
        if (uiLibrary == null || bgmSource == null) return;

        AudioClip clip = null;
        switch (sceneName)
        {
            case "Tutorial_0":
            case "Tutorial_N":
                clip = uiLibrary.tutorialBGM;
                break;
            case "Town_0":
            case "Town_N":
                clip = uiLibrary.townBGM;
                break;
            case "Stage1-1":
            case "Stage1-2":
            case "Stage1-4":
            case "Stage1-5":
                clip = uiLibrary.stage1FieldBGM;
                break;
            case "Stage1-3":
                clip = uiLibrary.stage1MidBossBGM;
                break;
            case "Stage1-6":
                clip = uiLibrary.stage1MainBossBGM;
                break;
            case "Stage2-1":
            case "Stage2-2":
            case "Stage2-4":
            case "Stage2-5":
                clip = uiLibrary.stage2FieldBGM;
                break;
            case "Stage2-3":
                clip = uiLibrary.stage2MidBossBGM;
                break;
            case "Stage2-6":
                clip = uiLibrary.stage2MainBossBGM;
                break;
            case "Stage3-1":
            case "Stage3-2":
            case "Stage3-4":
            case "Stage3-5":
                clip = uiLibrary.stage3FieldBGM;
                break;
            case "Stage3-3":
                clip = uiLibrary.stage3MidBossBGM;
                break;
            case "Stage3-6":
                clip = uiLibrary.stage3MainBossBGM;
                break;
        }

        if (clip != null)
        {
            PlayBGM(clip);
        }
        else if (bgmSource.clip != null &&
                 (bgmSource.clip == uiLibrary.tutorialBGM || bgmSource.clip == uiLibrary.townBGM ||
                  bgmSource.clip == uiLibrary.stage1FieldBGM || bgmSource.clip == uiLibrary.stage1MidBossBGM ||
                  bgmSource.clip == uiLibrary.stage1MainBossBGM || bgmSource.clip == uiLibrary.stage2FieldBGM ||
                  bgmSource.clip == uiLibrary.stage2MidBossBGM || bgmSource.clip == uiLibrary.stage2MainBossBGM ||
                  bgmSource.clip == uiLibrary.stage3FieldBGM || bgmSource.clip == uiLibrary.stage3MidBossBGM ||
                  bgmSource.clip == uiLibrary.stage3MainBossBGM))
        {
            StopBGM();
            bgmSource.clip = null;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void PlayUI(UISoundId id)
    {
        UIAudioLibrary.Entry entry = uiLibrary != null ? uiLibrary.Find(id) : null;
        if (entry == null || entry.clip == null || sfxSource == null) return;
        // Dropdown callbacks and keyboard navigation can report the same change in one frame.
        if (lastUISoundFrame == Time.frameCount && lastUISound == id) return;
        lastUISoundFrame = Time.frameCount;
        lastUISound = id;
        sfxSource.PlayOneShot(entry.clip, entry.volume);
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
            id == CombatSoundId.PlayerHurt ? 0.68f : 0.50f;
        combatSource.PlayOneShot(clip, volume);
    }

    public void PlayWorldSound(WorldSoundId id)
    {
        int index = (int)id;
        if (combatSource == null || index < 0 || index >= worldClips.Length || worldClips[index] == null) return;
        float volume = id == WorldSoundId.BoxBreak || id == WorldSoundId.JarBreak ? 0.70f : 0.65f;
        combatSource.PlayOneShot(worldClips[index], volume);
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
            combatSource.PlayOneShot(bossDoorClip, 0.75f);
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
        combatSource.PlayOneShot(clip, 0.60f);
    }

    // BGM CONTROL
    public void PlayBGM(AudioClip clip, bool loop = true)
    {
        if (clip == null) return;

        // 동일 BGM 재생 중이면 무시
        if (bgmSource.clip == clip && bgmSource.isPlaying)
            return;

        bgmSource.clip = clip;
        bgmSource.loop = loop;
        bgmSource.Play();
    }

    public void StopBGM() => bgmSource.Stop();
    public void PauseBGM() => bgmSource.Pause();
    public void ResumeBGM() => bgmSource.UnPause();

    // SFX CONTROL
    public void PlaySFX(AudioClip clip)
    {
        if (clip == null) return;

        sfxSource.PlayOneShot(clip);
    }

    // VOLUME CONTROL
    public void SetMasterVolume(float value) => SetVolume(MASTER_KEY, "MasterVolume", value);
    public void SetBGMVolume(float value) => SetVolume(BGM_KEY, "BGMVolume", value);
    public void SetSFXVolume(float value) => SetVolume(SFX_KEY, "SFXVolume", value);

    private void SetVolume(string prefKey, string mixerParam, float value)
    {
        value = Mathf.Clamp01(value);

        float db = value <= 0f ? -80f : Mathf.Log10(value) * 20f;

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
