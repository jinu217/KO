using UnityEngine;

public class PotionBag : MonoBehaviour
{
    public int healPotionCount;
    public int bpmPotionCount;

    public PlayerStatus playerStatus;

    // 포션 데이터 연결
    public ItemData healPotionData;
    public ItemData bpmPotionData;

    public void AddPotion(ItemData item)
    {
        // 체력 포션
        if (item.healAmount > 0)
        {
            healPotionCount++;
        }

        // BPM 포션
        if (item.bpmReduceAmount > 0)
        {
            bpmPotionCount++;
        }
    }

    // 체력 포션 사용 (p)
    public void UseHealPotion()
    {
        if (healPotionCount <= 0)
        {
            UISound.Play(UISoundId.PotionFail);
            return;
        }

        if (playerStatus == null || healPotionData == null)
        {
            Debug.LogWarning("PotionBag의 PlayerStatus 또는 Heal Potion Data 연결을 확인해 주세요.", this);
            return;
        }

        // 체력이 가득 차 있으면 포션을 소모하지 않음
        if (playerStatus.currentHp >= playerStatus.maxHp)
        {
            UISound.Play(UISoundId.PotionFail);
            return;
        }

        healPotionCount--;

        playerStatus.Heal(healPotionData.healAmount);
        UISound.Play(UISoundId.PotionUse);
    }

    //============== BPM 포션 사용 ==============
    public void UseBPMPotion()
    {
        if (bpmPotionCount <= 0)
        {
            UISound.Play(UISoundId.PotionFail);
            return;
        }

        if (playerStatus == null || bpmPotionData == null)
        {
            Debug.LogWarning("PotionBag의 PlayerStatus 또는 BPM Potion Data 연결을 확인해 주세요.", this);
            return;
        }

        // 탈진 중이거나 이미 최저 BPM이면 효과가 없으므로 소모하지 않음
        if (playerStatus.IsExhausted || playerStatus.currentBpm <= PlayerStatus.MinimumBpm)
        {
            UISound.Play(UISoundId.PotionFail);
            return;
        }

        bpmPotionCount--;
        UISound.Play(UISoundId.PotionUse);

        //============== BPM 포션 효과 ==============

        // 포션 사용 즉시 BPM 감소
        if (bpmPotionData.bpmReduceAmount > 0)
        {
            playerStatus.ReduceBPM(bpmPotionData.bpmReduceAmount);
        }

        Debug.Log(
            $"BPM 포션 사용! BPM -{bpmPotionData.bpmReduceAmount} / "
        );
    }
}
