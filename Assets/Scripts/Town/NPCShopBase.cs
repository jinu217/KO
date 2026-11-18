using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Collider2D))]
public abstract class NPCShopBase : MonoBehaviour
{
    private static NPCShopBase activeShop;
    private bool saveRetryPending;

    [Header("Interaction Prompt")]
    [SerializeField] private Sprite interactionPromptSprite;
    [SerializeField, Min(0.01f)] private float interactionPromptHeight = 0.6f;
    [SerializeField, Min(0f)] private float interactionPromptHeadGap = 0.2f;
    private SpriteRenderer interactionPrompt;
    private SpriteRenderer npcRenderer;

    [Header("Common Shop UI")]
    [Tooltip("상점 패널")]
    [SerializeField] protected GameObject shopPanel;
    [Tooltip("구매 결과 및 오류 안내 텍스트")]
    [SerializeField] protected TMPro.TMP_Text feedbackText;

    [Header("Panel Open Animation")]
    [Tooltip("상점 패널이 아래에서 시작할 거리")]
    [SerializeField, Min(0f)] private float panelOpenOffsetY = 500f;
    [Tooltip("상점 패널이 원래 위치로 올라오는 시간")]
    [SerializeField, Min(0f)] private float panelOpenDuration = 0.35f;

    private const string InteractActionName = "Interact";
    private const string MoveActionName = "Move";
    private const string EscapeActionName = "ESC";

    protected PlayerController PlayerController { get; private set; }
    protected PlayerItemManager PlayerItemManager { get; private set; }
    protected CurrencyManager Currency { get; private set; }
    protected PlayerRuntimeState RuntimeState { get; private set; }

    private PlayerInput playerInput;
    private InputAction interactAction;
    private InputAction moveAction;
    private InputAction escapeAction;
    private int playerColliderCount;
    private bool verticalHeld;
    private bool horizontalHeld;
    private RectTransform[] animatedPanelChildren = System.Array.Empty<RectTransform>();
    private Vector2[] animatedChildrenOriginalPositions = System.Array.Empty<Vector2>();
    private Coroutine panelOpenRoutine;

    protected abstract CurrencyType PaymentCurrency { get; }
    protected abstract bool HasFirstSelection { get; }

    protected virtual void Awake()
    {
        GetComponent<Collider2D>().isTrigger = true;
        CreateInteractionPrompt();
        if (shopPanel != null)
        {
            CacheAnimatedPanelChildren();
            shopPanel.SetActive(false);
        }
    }

    private void CreateInteractionPrompt()
    {
        string sceneName = gameObject.scene.name;
        if (sceneName != "Town_0" && sceneName != "Town_N")
            return;

#if UNITY_EDITOR
        if (interactionPromptSprite == null)
        {
            foreach (var asset in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(
                "Assets/Sprites/설정창/키보드키/키보드키 F.png"))
            {
                if (asset is Sprite sprite)
                {
                    interactionPromptSprite = sprite;
                    break;
                }
            }
        }
#endif
        if (interactionPromptSprite == null)
            return;

        npcRenderer = GetComponentInChildren<SpriteRenderer>();
        var promptObject = new GameObject("Shop Interaction Prompt");
        promptObject.transform.SetParent(transform, false);
        interactionPrompt = promptObject.AddComponent<SpriteRenderer>();
        interactionPrompt.sprite = interactionPromptSprite;
        if (npcRenderer != null)
        {
            interactionPrompt.sortingLayerID = npcRenderer.sortingLayerID;
            interactionPrompt.sortingOrder = npcRenderer.sortingOrder + 10;
        }
        promptObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (interactionPrompt == null)
            return;

        bool visible = playerColliderCount > 0 && playerInput != null &&
            activeShop == null && !IsPlayerInventoryOpen() && !TutorialBookUI.IsAnyOpen;
        interactionPrompt.gameObject.SetActive(visible);
        if (!visible)
            return;

        // Use world bounds so NPC scale and sprite pivots do not affect head placement.
        Bounds bounds = npcRenderer != null ? npcRenderer.bounds : GetComponent<Collider2D>().bounds;
        Transform promptTransform = interactionPrompt.transform;
        promptTransform.rotation = Quaternion.identity;
        Vector3 parentScale = transform.lossyScale;
        float scale = interactionPromptHeight / interactionPromptSprite.bounds.size.y;
        promptTransform.localScale = new Vector3(
            scale / Mathf.Max(Mathf.Abs(parentScale.x), 0.0001f) * Mathf.Sign(parentScale.x),
            scale / Mathf.Max(Mathf.Abs(parentScale.y), 0.0001f) * Mathf.Sign(parentScale.y), 1f);
        Vector3 position = new Vector3(bounds.center.x,
            bounds.max.y + interactionPromptHeadGap + interactionPromptHeight * 0.5f,
            transform.position.z);
        // Account for sprites whose pivot is not centered.
        position -= promptTransform.TransformVector(interactionPromptSprite.bounds.center);
        promptTransform.position = position;
    }

    private void Update()
    {
        if (playerColliderCount <= 0 || playerInput == null)
            return;

        if (activeShop != this)
        {
            //============== 인벤토리가 열려 있으면 NPC 상호작용 차단 ==============
            if (IsPlayerInventoryOpen())
                return;

            if (ShopInteractionState.BlockShopThisFrame)
                return;

            // 튜토리얼북·상자 보상 창이 열려 있으면 상점을 열지 않는다 (창 겹침/입력 중복 방지)
            if (TutorialBookUI.IsAnyOpen || ChestRewardPanel.IsAnyOpen)
                return;

            if (activeShop == null && Pressed(interactAction))
            {
                OpenShop();
            }

            return;
        }

        if (Pressed(escapeAction))
        {
            if (HasFirstSelection)
                CancelFirstSelection();
            else
                CloseShop();

            return;
        }

        Vector2 move = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;

        int vertical = ReadAxisStep(move.y, ref verticalHeld);
        int horizontal = ReadAxisStep(move.x, ref horizontalHeld);

        if (horizontal != 0)
        {
            if (OnHorizontalInput(horizontal))
                return;

            if (HasFirstSelection)
            {
                CancelFirstSelection();
                return;
            }
        }

        if (vertical != 0)
            OnVerticalInput(vertical);

        //============== NPC 선택 / 구매 ==============

        if (Pressed(interactAction))
            OnAttackInput();
    }

    private static bool Pressed(InputAction action)
    {
        return action != null && action.WasPressedThisFrame();
    }

    private static int ReadAxisStep(float value, ref bool held)
    {
        bool pressed = Mathf.Abs(value) >= 0.5f;
        int step = pressed && !held ? (value > 0f ? -1 : 1) : 0;
        held = pressed;
        return step;
    }

    private void OpenShop()
    {
        if (!CanOpenShop())
            return;

        activeShop = this;
        ShopInteractionState.IsOpen = true;
        verticalHeld = false;
        horizontalHeld = false;
        PlayerController?.PauseKeyboardControl();
        if (shopPanel != null)
        {
            shopPanel.SetActive(true);
            PlayPanelOpenAnimation();
        }
        SetFeedback(string.Empty);
        OnShopOpened();
        if (saveRetryPending) SaveRuntimeState();
    }

    public void CloseShop()
    {
        if (activeShop != this)
            return;

        OnShopClosed();
        UISound.Play(UISoundId.ShopClose);
        activeShop = null;
        ShopInteractionState.IsOpen = false;
        ShopInteractionState.LastClosedFrame = Time.frameCount;
        if (shopPanel != null)
        {
            StopPanelOpenAnimation();
            shopPanel.SetActive(false);
        }
        PlayerController?.ResumeKeyboardControl();
    }

    private void PlayPanelOpenAnimation()
    {
        if (animatedPanelChildren.Length == 0)
            return;

        StopPanelOpenAnimation();
        SetAnimatedChildrenProgress(0f);

        if (panelOpenDuration <= 0f)
        {
            SetAnimatedChildrenProgress(1f);
            return;
        }

        panelOpenRoutine = StartCoroutine(PanelOpenRoutine());
    }

    private IEnumerator PanelOpenRoutine()
    {
        float elapsed = 0f;

        while (elapsed < panelOpenDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.SmoothStep(
                0f,
                1f,
                Mathf.Clamp01(elapsed / panelOpenDuration));
            SetAnimatedChildrenProgress(progress);
            yield return null;
        }

        SetAnimatedChildrenProgress(1f);
        panelOpenRoutine = null;
    }

    private void StopPanelOpenAnimation()
    {
        if (panelOpenRoutine != null)
        {
            StopCoroutine(panelOpenRoutine);
            panelOpenRoutine = null;
        }

        SetAnimatedChildrenProgress(1f);
    }

    private void CacheAnimatedPanelChildren()
    {
        if (shopPanel == null)
            return;

        Transform panelTransform = shopPanel.transform;
        int childCount = panelTransform.childCount;
        animatedPanelChildren = new RectTransform[childCount];
        animatedChildrenOriginalPositions = new Vector2[childCount];

        for (int i = 0; i < childCount; i++)
        {
            RectTransform child = panelTransform.GetChild(i) as RectTransform;
            animatedPanelChildren[i] = child;
            if (child != null)
                animatedChildrenOriginalPositions[i] = child.anchoredPosition;
        }
    }

    private void SetAnimatedChildrenProgress(float progress)
    {
        float clampedProgress = Mathf.Clamp01(progress);
        Vector2 startOffset = Vector2.down * panelOpenOffsetY;

        for (int i = 0; i < animatedPanelChildren.Length; i++)
        {
            RectTransform child = animatedPanelChildren[i];
            if (child == null)
                continue;

            child.anchoredPosition = animatedChildrenOriginalPositions[i] +
                Vector2.LerpUnclamped(startOffset, Vector2.zero, clampedProgress);
        }
    }

    protected bool TryPay(int amount)
    {
        return TryPay(PaymentCurrency, amount);
    }

    protected bool TryPay(CurrencyType currencyType, int amount)
    {
        if (Currency != null && Currency.TrySpend(currencyType, amount))
        {
            if (currencyType == global::CurrencyType.Coin) UISound.Play(UISoundId.ShopPurchaseSuccess);
            return true;
        }

        UISound.Play(UISoundId.ShopPurchaseFail);
        SetFeedback(currencyType == global::CurrencyType.Coin ? "코인이 부족합니다." : "소울이 부족합니다.");
        return false;
    }

    // 저장 성공 여부를 반환한다. 저장 슬롯이 없는 테스트 실행은 저장할 대상이 없으므로 성공으로 본다.
    protected bool SaveRuntimeState()
    {
        RuntimeState?.Capture();

        if (SaveManager.Instance == null || SaveData.Instance == null || SaveData.Instance.currentSlot <= 0)
            return true;

        bool saved = SaveManager.Instance.Save(SaveData.Instance.currentSlot);
        saveRetryPending = !saved;
        if (!saved)
        {
            SaveFailureNotice.Show();
            SetFeedback("저장 실패: 구매는 적용됐지만 재실행 시 사라질 수 있습니다. 상점을 닫았다 다시 열어 저장을 재시도하세요.");
            Debug.LogError($"[{name}] 구매 후 저장에 실패했습니다. 재실행하면 이번 구매가 되돌아갈 수 있습니다.", this);
        }
        return saved;
    }

    protected void SetFeedback(string message)
    {
        if (feedbackText != null)
            feedbackText.text = message;
    }

    protected static int WrapIndex(int index, int count)
    {
        return count <= 0 ? 0 : (index % count + count) % count;
    }

    protected abstract bool CanOpenShop();
    protected abstract void OnShopOpened();
    protected abstract void OnVerticalInput(int direction);
    protected virtual bool OnHorizontalInput(int direction) { return false; }
    protected abstract void OnAttackInput();
    protected abstract void CancelFirstSelection();
    protected virtual void OnShopClosed() { }

    private void CachePlayer(PlayerController controller)
    {
        PlayerController = controller;
        GameObject player = controller.gameObject;
        playerInput = player.GetComponent<PlayerInput>();
        PlayerItemManager = player.GetComponent<PlayerItemManager>();
        Currency = player.GetComponent<CurrencyManager>();
        RuntimeState = player.GetComponent<PlayerRuntimeState>();

        if (playerInput == null)
            return;
        interactAction = playerInput.actions.FindAction(InteractActionName, false);
        moveAction = playerInput.actions.FindAction(MoveActionName, false);
        escapeAction = playerInput.actions.FindAction(EscapeActionName, false);
    }

    private bool IsPlayerInventoryOpen()
    {
        if (PlayerController == null)
            return false;

        return PlayerController.IsInventoryOpen;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerController controller = other.GetComponentInParent<PlayerController>();
        if (controller == null)
            return;
        playerColliderCount++;
        CachePlayer(controller);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerController>() != PlayerController)
            return;
        playerColliderCount = Mathf.Max(0, playerColliderCount - 1);
        if (playerColliderCount == 0)
            CloseShop();
    }

    protected virtual void OnDisable()
    {
        CloseShop();
        playerColliderCount = 0;
        if (interactionPrompt != null)
            interactionPrompt.gameObject.SetActive(false);
    }
}
