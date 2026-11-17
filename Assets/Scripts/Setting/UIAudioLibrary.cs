using UnityEngine;
using UnityEngine.Audio;

public enum UISoundId
{
    TitleNavigate,
    SlotNavigate,
    SlotConfirm,
    Cancel,
    CategoryNavigate,
    DisplayAdjust,
    DeleteConfirm,
    DialogOpen,
    SettingsOpen,
    VolumeAdjust,
    InventoryClose,
    InventoryMove,
    TutorialBookOpen,
    InventoryOpen,
    InventorySelect,
    TutorialBookNavigate,
    TutorialBookPageTurn,
    MechanizedEquip,
    InventoryDiscard,
    PotionFail,
    PotionUse,
    CommonMove,
    ShopPurchaseFail,
    ShopClose,
    MerchantOpen,
    ShopPurchaseSuccess,
    BufferOpen,
    BlacksmithOpen,
    BlacksmithForge1,
    BlacksmithForge2,
    BlacksmithForge3,
    BufferSoulPurchase,
    CoinPickup,
    ItemPickup,
    SoulPickup,
    ChestOpen,
    ChestClose,
    CommonSelect,
    //============== Death Scene ==============
    DeathResultPanel,
    DeathCountTick,
    DeathCategoryComplete,
    DeathStageReveal,
    DeathContinueConfirm,
    DeathAttemptReveal,
    //표지판
    SignOpen,
    SignClose
}

[CreateAssetMenu(menuName = "Audio/UI Audio Library")]
public sealed class UIAudioLibrary : ScriptableObject
{
    [System.Serializable]
    public class Entry
    {
        public UISoundId id;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 0.75f;
    }

    public AudioClip titleBGM;
    public AudioClip tutorialBGM;
    public AudioClip townBGM;
    public AudioClip deathBGM;
    [System.Serializable]
    public class StageMusic
    {
        public AudioClip fieldA;
        public AudioClip fieldB;
        public AudioClip midBossA;
        public AudioClip midBossB;
        public AudioClip mainBossA;
        public AudioClip mainBossB;
    }

    // Index 0 is Stage 1. Boss tracks alternate A -> B -> A.
    public StageMusic[] stageMusic = new StageMusic[5];
    [System.Serializable]
    public class MusicVolume
    {
        public AudioClip clip;
        [Range(-24f, 12f)] public float gainDb;
    }

    [Tooltip("Per-track loudness correction, before the user's BGM mixer volume.")]
    public MusicVolume[] musicVolumes;

    public float GetMusicGainDb(AudioClip clip)
    {
        if (musicVolumes != null)
            foreach (MusicVolume entry in musicVolumes)
                if (entry != null && entry.clip == clip)
                    return Mathf.Clamp(entry.gainDb, -24f, 12f);
        return 0f;
    }

    [System.Serializable]
    public class SoundVolume
    {
        public AudioClip clip;
        [Range(-24f, 12f)] public float gainDb;
    }

    [Tooltip("Per-clip SFX loudness correction, before user volume and event volume.")]
    public SoundVolume[] soundVolumes;

    public float GetSoundGain(AudioClip clip)
    {
        if (soundVolumes != null)
            foreach (SoundVolume entry in soundVolumes)
                if (entry != null && entry.clip == clip)
                    return Mathf.Pow(10f, Mathf.Clamp(entry.gainDb, -24f, 12f) / 20f);
        return 1f;
    }

    public AudioMixer mixer;
    public AudioMixerGroup bgmGroup;
    public AudioMixerGroup sfxGroup;
    public Entry[] sounds;

    public Entry Find(UISoundId id)
    {
        if (sounds == null) return null;
        foreach (Entry entry in sounds)
            if (entry != null && entry.id == id) return entry;
        return null;
    }
}

public static class UISound
{
    private static float nextCoinPickupTime = float.NegativeInfinity;
    public static void Play(UISoundId id)
    {
        if (AudioManager.Instance == null) return;
        if (id == UISoundId.CoinPickup)
        {
            if (Time.unscaledTime < nextCoinPickupTime) return;
            nextCoinPickupTime = Time.unscaledTime + .06f;
        }
        AudioManager.Instance.PlayUI(id);
    }
}
