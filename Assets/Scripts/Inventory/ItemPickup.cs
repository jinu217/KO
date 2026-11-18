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

        if (itemManager == null || itemData == null)
            return;

        // 장비는 인벤토리 자리가 있을 때만 줍는다 (가득 차면 바닥에 그대로 둔다)
        if (itemData.itemType == ItemType.Equipment &&
            (itemManager.inventory == null || !itemManager.inventory.HasSpace))
            return;

        // 아이템 지급
        {
            int previousItems = itemManager.inventory != null ? itemManager.inventory.Count : 0;
            int previousPotions = itemManager.potionBag != null
                ? itemManager.potionBag.healPotionCount + itemManager.potionBag.bpmPotionCount : 0;
            itemManager.AddItem(itemData);
            bool gainedItem = itemManager.inventory != null && itemManager.inventory.Count > previousItems;
            bool gainedPotion = itemManager.potionBag != null
                && itemManager.potionBag.healPotionCount + itemManager.potionBag.bpmPotionCount > previousPotions;
            if (gainedItem || gainedPotion) UISound.Play(UISoundId.ItemPickup);

            // 실제로 획득한 경우에만 바닥 아이템 삭제 (재화는 항상 획득)
            if (gainedItem || gainedPotion || itemData.itemType == ItemType.Currency)
                Destroy(gameObject);
        }
    }
}