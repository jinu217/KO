using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

//============== 인벤토리 표시 ==============

public class InventoryDisplay : MonoBehaviour
{
    public Inventory inventory;
    public ItemTooltipUI tooltip;
    [Tooltip("mechanization 장비가 장착된 부위의 교체를 시도할 때 표시할 패널")]
    [SerializeField] private GameObject mechanizationWarningPanel;

    private InventorySlotUI[] slots;

    private int selectedIndex = 0;
    private float warningShownAt;
    private int warningShownFrame;
    private bool warningOpen;

    private const int COLUMN_COUNT = 3;

    public int GetSlotCount()
    {
        return slots != null ? slots.Length : 0;
    }

    //============== 초기화 ==============

    private void Awake()
    {
        slots = GetComponentsInChildren<InventorySlotUI>(true);

        FindInventory();

        if (inventory != null)
            inventory.SetCapacity(slots.Length);
    }

    private void Start()
    {
        HideMechanizationWarning();
        FindInventory();

        if (inventory == null)
        {
            Debug.LogError("[InventoryDisplay] Player의 Inventory를 찾을 수 없습니다.");
            return;
        }

        inventory.SetCapacity(slots != null ? slots.Length : 0);

        inventory.onInventoryChanged -= UpdateInventory;
        inventory.onInventoryChanged += UpdateInventory;

        UpdateInventory();
        RefreshSelection();
    }

    private void Update()
    {
        if (!warningOpen || mechanizationWarningPanel == null)
            return;

        if (!mechanizationWarningPanel.activeSelf)
        {
            warningOpen = false;
            return;
        }

        if (Time.unscaledTime - warningShownAt >= 3f ||
            (Time.frameCount > warningShownFrame && IsDismissButtonPressed()))
            HideMechanizationWarning();
    }

    private static bool IsDismissButtonPressed()
    {
        if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
            return true;

        if (Mouse.current != null &&
            (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame))
            return true;

        if (Gamepad.current != null)
        {
            foreach (var control in Gamepad.current.allControls)
            {
                if (control is ButtonControl button && button.wasPressedThisFrame)
                    return true;
            }
        }

        return false;
    }

    //============== 현재 플레이어 Inventory 찾기 ==============

    private void FindInventory()
    {
        // Inspector에 직접 연결되어 있으면 우선 사용
        if (inventory != null)
            return;

        GameObject player = GameObject.FindGameObjectWithTag("Player");

        if (player != null)
        {
            inventory = player.GetComponent<Inventory>();

            if (inventory != null)
            {
                Debug.Log("[InventoryDisplay] Player의 Inventory 연결 완료");
                return;
            }
        }

        // Player 태그가 없거나 Inventory가 없는 경우
        Inventory foundInventory = FindFirstObjectByType<Inventory>();

        if (foundInventory != null)
        {
            inventory = foundInventory;

            Debug.Log("[InventoryDisplay] Inventory 자동 연결 완료");
        }
    }

    private void OnDestroy()
    {
        if (inventory != null)
            inventory.onInventoryChanged -= UpdateInventory;
    }

    //============== 인벤토리 갱신 ==============

    public void UpdateInventory()
    {
        if (slots == null)
            return;

        if (inventory == null)
        {
            FindInventory();

            if (inventory == null)
                return;
        }

        for (int i = 0; i < slots.Length; i++)
            slots[i].Setup(null);

        if (inventory.items != null)
        {
            for (int i = 0; i < inventory.items.Count && i < slots.Length; i++)
            {
                if (inventory.items[i] != null)
                    slots[i].Setup(inventory.items[i].item);
            }
        }

        RefreshSelection();
    }

    //============== 선택 ==============

    public void SetSelectedIndex(int index)
    {
        selectedIndex = index;
        RefreshSelection();
    }

    private void RefreshSelection()
    {
        if (slots == null || slots.Length == 0)
            return;

        selectedIndex = Mathf.Clamp(
            selectedIndex,
            0,
            slots.Length - 1
        );

        for (int i = 0; i < slots.Length; i++)
            slots[i].SetSelected(i == selectedIndex);

        if (tooltip == null)
            return;

        if (inventory == null ||
            inventory.items == null ||
            inventory.items.Count == 0)
        {
            tooltip.Hide();
            return;
        }

        if (selectedIndex < 0 ||
            selectedIndex >= inventory.items.Count)
        {
            tooltip.Hide();
            return;
        }

        InventorySlot slotData = inventory.items[selectedIndex];

        if (slotData == null || slotData.item == null)
        {
            tooltip.Hide();
            return;
        }

        ItemData item = slotData.item;

        RectTransform slotRect =
            slots[selectedIndex].GetComponent<RectTransform>();

        tooltip.Show(item, slotRect);
    }

    //============== 장비 장착 ==============
    public void EquipSelected(int index)
    {
        if (inventory == null)
            return;

        if (index < 0 || index >= inventory.items.Count)
            return;

        ItemData item = inventory.items[index].item;

        if (item == null)
            return;

        // Confirming a nonempty item is separate from whether equipping succeeds.
        UISound.Play(UISoundId.InventorySelect);

        //============== 이미 같은 장비가 장착되어 있는지 확인 ==============

        if (inventory.equipmentManager != null)
        {
            ItemData equippedItem = null;

            switch (item.equipType)
            {
                case EquipmentType.Weapon:
                    if (inventory.equipmentManager.weaponSlot != null)
                        equippedItem = inventory.equipmentManager.weaponSlot.GetItem();
                    break;

                case EquipmentType.Hand:
                    if (inventory.equipmentManager.handSlot != null)
                        equippedItem = inventory.equipmentManager.handSlot.GetItem();
                    break;

                case EquipmentType.Head:
                    if (inventory.equipmentManager.headSlot != null)
                        equippedItem = inventory.equipmentManager.headSlot.GetItem();
                    break;

                case EquipmentType.Body:
                    if (inventory.equipmentManager.bodySlot != null)
                        equippedItem = inventory.equipmentManager.bodySlot.GetItem();
                    break;

                case EquipmentType.Foot:
                    if (inventory.equipmentManager.footSlot != null)
                        equippedItem = inventory.equipmentManager.footSlot.GetItem();
                    break;
            }

            // 이미 같은 장비가 장착되어 있으면 아무것도 하지 않음
            if (equippedItem == item)
            {
                Debug.Log($"[InventoryDisplay] 이미 장착 중인 장비입니다 : {item.itemName}");
                return;
            }

            if (equippedItem != null && equippedItem.rarity == ItemRarity.Mechanization &&
                item.rarity != ItemRarity.Mechanization)
            {
                if (mechanizationWarningPanel != null)
                {
                    var warningText = mechanizationWarningPanel.GetComponentInChildren<TMPro.TMP_Text>(true);
                    if (warningText != null)
                        warningText.text = "기계화 장비는\n다른 기계화 장비로만 교체할 수 있습니다.";
                    mechanizationWarningPanel.SetActive(true);
                    warningShownAt = Time.unscaledTime;
                    warningShownFrame = Time.frameCount;
                    warningOpen = true;
                }
                return;
            }
        }

        // 장착할 아이템을 먼저 빼서 자리를 만든다.
        // 인벤토리가 가득 차 있어도 기존 장비가 그 자리로 들어가므로 교체 중 장비가 사라지지 않는다.
        inventory.RemoveItem(index);

        // 장비 장착 (실패하면 원래 자리로 되돌림)
        if (!inventory.EquipItem(item))
        {
            inventory.InsertItem(index, item);
            return;
        }

        if (item.rarity == ItemRarity.Mechanization)
            UISound.Play(UISoundId.MechanizedEquip);
    }

    public void HideMechanizationWarning()
    {
        warningOpen = false;
        if (mechanizationWarningPanel != null)
            mechanizationWarningPanel.SetActive(false);
    }

    //============== 아이템 버리기 ==============

    public void DropSelected(int index)
    {
        Debug.Log($"DropSelected 호출 : {index}");

        if (inventory == null)
            return;

        if (index < 0 || index >= inventory.items.Count || inventory.items[index]?.item == null)
            return;

        int previousCount = inventory.Count;
        inventory.RemoveItem(index);
        if (inventory.Count < previousCount) UISound.Play(UISoundId.InventoryDiscard);

        selectedIndex = Mathf.Clamp(
            selectedIndex,
            0,
            Mathf.Max(inventory.items.Count - 1, 0)
        );

        RefreshSelection();
    }
}
