using UnityEngine;

// - 게임 저장
// - 게임 불러오기
// - 저장 데이터 삭제

public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(transform.root.gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    //============== 저장 데이터 존재 여부 확인 ==================
    public bool HasSave(int slot)
    {
        return SaveSystem.HasSave(slot);
    }

    //============== 저장 ==================
    public bool Save(int slot)
    {
        SaveData.Instance.currentSlot = slot;

        SaveFile file = CreateSaveFile();

        if (!SaveSystem.Save(slot, file))
        {
            Debug.LogError($"슬롯 {slot} 저장 실패");
            return false;
        }

        Debug.Log($"슬롯 {slot} 저장 완료");
        return true;
    }

    private SaveFile CreateSaveFile()
    {
        SaveFile file = new SaveFile();

        // Persistent
        file.persistent.playTime = SaveData.Instance.persistent.playTime;
        file.persistent.deathCount = SaveData.Instance.persistent.deathCount;
        file.persistent.hasClearedGame = SaveData.Instance.persistent.hasClearedGame;
        file.persistent.lastCompletedEnding = SaveData.Instance.persistent.lastCompletedEnding;
        file.persistent.lastCompletedHeroineChoice = SaveData.Instance.persistent.lastCompletedHeroineChoice;
        file.persistent.lastCompletedBossChoice = SaveData.Instance.persistent.lastCompletedBossChoice;
        file.persistent.nextStage = SaveData.Instance.persistent.nextStage;
        file.persistent.soul = SaveData.Instance.persistent.soul;
        file.persistent.bonusAttackDamage = SaveData.Instance.persistent.bonusAttackDamage;
        file.persistent.bonusMaxHp = SaveData.Instance.persistent.bonusMaxHp;
        file.persistent.bonusAttackSpeed = SaveData.Instance.persistent.bonusAttackSpeed;
        file.persistent.bonusMoveSpeed = SaveData.Instance.persistent.bonusMoveSpeed;
        file.persistent.bonusDashCount = SaveData.Instance.persistent.bonusDashCount;
        file.persistent.dashCooldownReduction = SaveData.Instance.persistent.dashCooldownReduction;
        file.persistent.startingCoinBonus = SaveData.Instance.persistent.startingCoinBonus;
        file.persistent.attackDamageUpgradeCount = SaveData.Instance.persistent.attackDamageUpgradeCount;
        file.persistent.maxHpUpgradeCount = SaveData.Instance.persistent.maxHpUpgradeCount;
        file.persistent.attackSpeedUpgradeCount = SaveData.Instance.persistent.attackSpeedUpgradeCount;
        file.persistent.dashCountUpgradeCount = SaveData.Instance.persistent.dashCountUpgradeCount;
        file.persistent.dashCooldownUpgradeCount = SaveData.Instance.persistent.dashCooldownUpgradeCount;
        file.persistent.doubleJumpUpgradeCount = SaveData.Instance.persistent.doubleJumpUpgradeCount;
        file.persistent.startingCoinUpgradeCount = SaveData.Instance.persistent.startingCoinUpgradeCount;
        file.persistent.equipmentRerollBonus = SaveData.Instance.persistent.equipmentRerollBonus;
        file.persistent.equipmentRerollUpgradeCount = SaveData.Instance.persistent.equipmentRerollUpgradeCount;

        // Run
        file.run.hp = SaveData.Instance.run.hp;
        file.run.maxHp = SaveData.Instance.run.maxHp;
        file.run.sp = SaveData.Instance.run.sp;
        file.run.bpm = SaveData.Instance.run.bpm;
        file.run.exhausted = SaveData.Instance.run.exhausted;
        file.run.exhaustedElapsed = SaveData.Instance.run.exhaustedElapsed;
        
        file.run.killCount = SaveData.Instance.run.killCount;
        file.run.midBossKillCount = SaveData.Instance.run.midBossKillCount;
        file.run.mainBossKillCount = SaveData.Instance.run.mainBossKillCount;
        file.run.eliteKillCount = SaveData.Instance.run.eliteKillCount;

        file.run.highestReachedStage = SaveData.Instance.run.highestReachedStage;
        file.run.highestReachedSubStage = SaveData.Instance.run.highestReachedSubStage;
        
        file.run.initialized = SaveData.Instance.run.initialized;
        file.run.inventoryItemIds = SaveData.Instance.run.inventoryItemIds != null
            ? new System.Collections.Generic.List<int>(SaveData.Instance.run.inventoryItemIds)
            : new System.Collections.Generic.List<int>();
        file.run.weaponItemId = SaveData.Instance.run.weaponItemId;
        file.run.handItemId = SaveData.Instance.run.handItemId;
        file.run.headItemId = SaveData.Instance.run.headItemId;
        file.run.bodyItemId = SaveData.Instance.run.bodyItemId;
        file.run.footItemId = SaveData.Instance.run.footItemId;
        file.run.healPotionCount = SaveData.Instance.run.healPotionCount;
        file.run.bpmPotionCount = SaveData.Instance.run.bpmPotionCount;
        file.run.coin = SaveData.Instance.run.coin;
        file.run.blacksmithRound = SaveData.Instance.run.blacksmithRound;
        file.run.blacksmithPurchaseCount = SaveData.Instance.run.blacksmithPurchaseCount;
        file.run.equipmentShopRound = SaveData.Instance.run.equipmentShopRound;
        file.run.equipmentOffersInitialized = SaveData.Instance.run.equipmentOffersInitialized;
        file.run.offeredHeadItemId = SaveData.Instance.run.offeredHeadItemId;
        file.run.offeredBodyItemId = SaveData.Instance.run.offeredBodyItemId;
        file.run.offeredHandItemId = SaveData.Instance.run.offeredHandItemId;
        file.run.offeredFootItemId = SaveData.Instance.run.offeredFootItemId;
        file.run.offeredHeadSold = SaveData.Instance.run.offeredHeadSold;
        file.run.offeredBodySold = SaveData.Instance.run.offeredBodySold;
        file.run.offeredHandSold = SaveData.Instance.run.offeredHandSold;
        file.run.offeredFootSold = SaveData.Instance.run.offeredFootSold;
        file.run.equipmentRerollUsedCount = SaveData.Instance.run.equipmentRerollUsedCount;
        file.run.shamanPurchasedProductIds = SaveData.Instance.run.shamanPurchasedProductIds != null
            ? new System.Collections.Generic.List<int>(SaveData.Instance.run.shamanPurchasedProductIds)
            : new System.Collections.Generic.List<int>();
        file.run.shamanHpPotionPurchasedCount = SaveData.Instance.run.shamanHpPotionPurchasedCount;
        file.run.shamanBpmPotionPurchasedCount = SaveData.Instance.run.shamanBpmPotionPurchasedCount;
        file.run.currentScene = SaveData.Instance.run.currentScene;
        file.run.spawnId = SaveData.Instance.run.spawnId;
        file.run.inBossFight = SaveData.Instance.run.inBossFight;
        file.run.currentBossID = SaveData.Instance.run.currentBossID;

        // 시작 무기 지급 여부와 엔딩 분기 선택은 이어하기 후에도 유지되어야 한다.
        file.run.startWeaponGiven = SaveData.Instance.run.startWeaponGiven;
        file.run.machineEquipmentCount = SaveData.Instance.run.machineEquipmentCount;
        file.run.heroineChoice = SaveData.Instance.run.heroineChoice;
        file.run.lastBossChoice = SaveData.Instance.run.lastBossChoice;

        file.run.defeatedBossIds = SaveData.Instance.run.defeatedBossIds != null
            ? new System.Collections.Generic.List<string>(SaveData.Instance.run.defeatedBossIds)
            : new System.Collections.Generic.List<string>();
        file.run.chestSeed = SaveData.Instance.run.chestSeed;
        file.run.openedChestIds = SaveData.Instance.run.openedChestIds != null
            ? new System.Collections.Generic.List<string>(SaveData.Instance.run.openedChestIds)
            : new System.Collections.Generic.List<string>();

        return file;
    }

    //============== 사망 확정 저장 ==============
    // Preserve the pre-boss checkpoint while persisting completion and ending choices.
    // 엔딩 기록 저장에 실패했으면 타이틀로 돌아가기 전에 다시 시도할 수 있도록 남겨 둔다.
    public bool HasPendingEndingRecord { get; private set; }
    private EndingType pendingEnding;

    public bool RetryPendingEndingRecord()
    {
        return !HasPendingEndingRecord || SaveEndingRecord(pendingEnding);
    }

    public bool SaveEndingRecord(EndingType ending)
    {
        bool saved = WriteEndingRecord(ending);
        HasPendingEndingRecord = !saved && ending != EndingType.None;
        pendingEnding = ending;
        return saved;
    }

    private bool WriteEndingRecord(EndingType ending)
    {
        if (SaveData.Instance == null || ending == EndingType.None) return false;
        int slot = SaveData.Instance.currentSlot;
        var persistent = SaveData.Instance.persistent;
        persistent.hasClearedGame = true;
        persistent.lastCompletedEnding = ending;
        persistent.lastCompletedHeroineChoice = SaveData.Instance.run.heroineChoice;
        persistent.lastCompletedBossChoice = SaveData.Instance.run.lastBossChoice;
        if (slot <= 0) return true;
        SaveFile checkpoint = SaveSystem.Load(slot);
        if (checkpoint == null) { SaveFailureNotice.Show(); return false; }
        checkpoint.persistent.hasClearedGame = true;
        checkpoint.persistent.lastCompletedEnding = ending;
        checkpoint.persistent.lastCompletedHeroineChoice = persistent.lastCompletedHeroineChoice;
        checkpoint.persistent.lastCompletedBossChoice = persistent.lastCompletedBossChoice;
        checkpoint.persistent.playTime = persistent.playTime;
        bool saved = SaveSystem.Save(slot, checkpoint);
        if (!saved) SaveFailureNotice.Show();
        return saved;
    }

    // 사망 연출 도중 게임을 종료해도 사망 결과(사망 횟수, 소울 보상, 새 회차)가 남도록
    // 데스씬이 끝났을 때 저장될 상태를 미리 디스크에 기록한다. 메모리의 런 데이터는 건드리지 않는다.
    public bool SaveDeathCheckpoint(int slot, int rewardSoul)
    {
        if (SaveData.Instance == null || slot <= 0)
            return false;

        SaveFile file = CreateSaveFile();
        file.persistent.soul += Mathf.Max(0, rewardSoul);
        file.persistent.nextStage = "Tutorial_N";
        file.run = new RunData
        {
            coin = Mathf.Max(0, SaveData.Instance.persistent.startingCoinBonus)
        };

        bool saved = SaveSystem.Save(slot, file);
        if (!saved)
            Debug.LogError($"슬롯 {slot} 사망 결과 저장 실패");
        return saved;
    }

    //============== 불러오기 ==================
    // 본 파일과 백업을 모두 읽지 못하면 false를 반환하고 메모리 데이터를 바꾸지 않는다.
    public bool Load(int slot)
    {
        SaveFile file = SaveSystem.Load(slot);

        if (file == null)
        {
            Debug.LogWarning($"슬롯 {slot} 저장 데이터를 불러오지 못했습니다.");
            return false;
        }

        ApplySaveFile(file);

        SaveData.Instance.currentSlot = slot;
        SaveData.Instance.isLoaded = true;
        return true;
    }

    private void ApplySaveFile(SaveFile file)
    {
        // Persistent
        SaveData.Instance.persistent.playTime = file.persistent.playTime;
        SaveData.Instance.persistent.deathCount = file.persistent.deathCount;
        SaveData.Instance.persistent.hasClearedGame = file.persistent.hasClearedGame;
        SaveData.Instance.persistent.lastCompletedEnding = file.persistent.lastCompletedEnding;
        SaveData.Instance.persistent.lastCompletedHeroineChoice = file.persistent.lastCompletedHeroineChoice;
        SaveData.Instance.persistent.lastCompletedBossChoice = file.persistent.lastCompletedBossChoice;
        SaveData.Instance.persistent.nextStage = file.persistent.nextStage;
        SaveData.Instance.persistent.soul = file.persistent.soul;
        SaveData.Instance.persistent.bonusAttackDamage = file.persistent.bonusAttackDamage;
        SaveData.Instance.persistent.bonusMaxHp = file.persistent.bonusMaxHp;
        SaveData.Instance.persistent.bonusAttackSpeed = file.persistent.bonusAttackSpeed;
        SaveData.Instance.persistent.bonusMoveSpeed = file.persistent.bonusMoveSpeed;
        SaveData.Instance.persistent.bonusDashCount = file.persistent.bonusDashCount;
        SaveData.Instance.persistent.dashCooldownReduction = file.persistent.dashCooldownReduction;
        SaveData.Instance.persistent.startingCoinBonus = file.persistent.startingCoinBonus;
        SaveData.Instance.persistent.attackDamageUpgradeCount = file.persistent.attackDamageUpgradeCount;
        SaveData.Instance.persistent.maxHpUpgradeCount = file.persistent.maxHpUpgradeCount;
        SaveData.Instance.persistent.attackSpeedUpgradeCount = file.persistent.attackSpeedUpgradeCount;
        SaveData.Instance.persistent.dashCountUpgradeCount = file.persistent.dashCountUpgradeCount;
        SaveData.Instance.persistent.dashCooldownUpgradeCount = file.persistent.dashCooldownUpgradeCount;
        SaveData.Instance.persistent.doubleJumpUpgradeCount = file.persistent.doubleJumpUpgradeCount;
        SaveData.Instance.persistent.startingCoinUpgradeCount = file.persistent.startingCoinUpgradeCount;
        SaveData.Instance.persistent.equipmentRerollBonus = file.persistent.equipmentRerollBonus;
        SaveData.Instance.persistent.equipmentRerollUpgradeCount = file.persistent.equipmentRerollUpgradeCount;

        // Run
        SaveData.Instance.run = file.run ?? new RunData();
        SaveData.Instance.run.inventoryItemIds ??= new System.Collections.Generic.List<int>();
        SaveData.Instance.run.shamanPurchasedProductIds ??= new System.Collections.Generic.List<int>();
        SaveData.Instance.run.defeatedBossIds ??= new System.Collections.Generic.List<string>();
        SaveData.Instance.run.openedChestIds ??= new System.Collections.Generic.List<string>();
    }

    //============== 저장 삭제 ==================
    public void Delete(int slot)
    {
        SaveSystem.Delete(slot);

        Debug.Log($"슬롯 {slot} 삭제 완료");
    }
}
