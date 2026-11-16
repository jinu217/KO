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
    CommonSelect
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
    public AudioClip stage1FieldBGM;
    public AudioClip stage1MidBossBGM;
    public AudioClip stage1MainBossBGM;
    public AudioClip stage2FieldBGM;
    public AudioClip stage2MidBossBGM;
    public AudioClip stage2MainBossBGM;
    public AudioClip stage3FieldBGM;
    public AudioClip stage3MidBossBGM;
    public AudioClip stage3MainBossBGM;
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
