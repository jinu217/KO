using System.Collections.Generic;

[System.Serializable]
public class RunData
{
    public bool initialized;

    public float hp = 60f;
    public float maxHp = 60f;
    public float sp = 100f;
    public float bpm = 91f;

    public List<int> inventoryItemIds = new List<int>();

    public int weaponItemId = -1;
    public int handItemId = -1;
    public int headItemId = -1;
    public int bodyItemId = -1;
    public int footItemId = -1;

    public bool startWeaponGiven;   // 시작 무기 지급 여부

    public int healPotionCount = 1;
    public int bpmPotionCount;
    public int coin;

    public int blacksmithRound = -1;
    public int blacksmithPurchaseCount;

    public int equipmentShopRound = -1;
    public bool equipmentOffersInitialized;
    public int offeredHeadItemId = -1;
    public int offeredBodyItemId = -1;
    public int offeredHandItemId = -1;
    public int offeredFootItemId = -1;
    public bool offeredHeadSold;
    public bool offeredBodySold;
    public bool offeredHandSold;
    public bool offeredFootSold;
    public int equipmentRerollUsedCount;

    public List<int> shamanPurchasedProductIds = new List<int>();
    public int shamanHpPotionPurchasedCount;
    public int shamanBpmPotionPurchasedCount;

    public string currentScene;
    public string spawnId;

    public bool inBossFight;
    public string currentBossID;

    //============= 이번 회차 기록 ==============
    public int killCount;
    public int midBossKillCount;
    public int mainBossKillCount;
    public int eliteKillCount = 0;
    public int highestReachedStage = 0;     // 최고 도달 메인 스테이지 (1~5)
    public int highestReachedSubStage = 0;  // 최고 도달 세부 스테이지 (1~6)

    //============== 엔딩 관련 ==============
    public int machineEquipmentCount = 0;   // 기계장비 갯수
    public HeroineEndingChoice heroineChoice = HeroineEndingChoice.None;    // 영애 목숨 선택
    public LastBossEndingChoice lastBossChoice = LastBossEndingChoice.None; // 라스트보스 목숨 선택

    //============== 스테이지 도달 기록 ==============
    public void RecordReachedStage(int stage, int subStage)
    {
        if (stage < 1 || stage > 5) return;
        if (subStage < 1 || subStage > 6) return;

        if (stage > highestReachedStage)
        {
            highestReachedStage = stage;
            highestReachedSubStage = subStage;
        }
        else if (stage == highestReachedStage &&
                subStage > highestReachedSubStage)
        {
            highestReachedSubStage = subStage;
        }
    }
}
