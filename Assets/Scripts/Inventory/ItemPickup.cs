using UnityEngine;

public class ItemPickup : MonoBehaviour
{
    public ItemData itemData;

    private void OnTriggerEnter2D(Collider2D other)
    {
        // 플레이어만 가능
        if (!other.CompareTag("Player"))
            return;

        // PlayerItemManager 가져오기
        PlayerItemManager itemManager =
            other.GetComponent<PlayerItemManager>();

        // 아이템 지급
        if (itemManager != null)
        {
            int previousItems = itemManager.inventory != null ? itemManager.inventory.Count : 0;
            int previousPotions = itemManager.potionBag != null
                ? itemManager.potionBag.healPotionCount + itemManager.potionBag.bpmPotionCount : 0;
            itemManager.AddItem(itemData);
            bool gainedItem = itemManager.inventory != null && itemManager.inventory.Count > previousItems;
            bool gainedPotion = itemManager.potionBag != null
                && itemManager.potionBag.healPotionCount + itemManager.potionBag.bpmPotionCount > previousPotions;
            if (gainedItem || gainedPotion) UISound.Play(UISoundId.ItemPickup);
        }

        // 바닥 아이템 삭제
        Destroy(gameObject);
    }
}