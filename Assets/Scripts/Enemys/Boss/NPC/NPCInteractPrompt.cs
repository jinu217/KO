using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 보스 씬 NPC용 상호작용 표시.
/// NPCShopBase와 같은 방식(PlayerController 감지, Interact 액션, 머리 위 F 스프라이트)으로 동작하며
/// 상점 로직은 없다. F키를 누르면 OnInteracted 이벤트만 발생시킨다.
/// 플레이어가 범위 안에 있는 동안에는 NPC 말풍선(NPCProximitySpeech)을 꺼서 F 표시와 겹치지 않게 한다.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class NPCInteractPrompt : MonoBehaviour
{
    //============== 상호작용 표시 설정 ==============
    [Header("Interaction Prompt")]
    [Tooltip("머리 위에 표시할 F키 스프라이트 (키보드키 F.png)")]
    [SerializeField] private Sprite interactionPromptSprite;
    [SerializeField, Min(0.01f)] private float interactionPromptHeight = 0.6f;
    [SerializeField, Min(0f)] private float interactionPromptHeadGap = 0.2f;
    [Tooltip("머리 위 위치 기준이 될 NPC SpriteRenderer. 비워두면 자식 중 첫 번째 SpriteRenderer 사용")]
    [SerializeField] private SpriteRenderer npcRenderer;

    //============== 말풍선 연동 설정 ==============
    [Header("Speech")]
    [Tooltip("F 표시가 떠 있는 동안 숨길 NPC 말풍선 스크립트. 비워두면 연동하지 않음")]
    [SerializeField] private NPCProximitySpeech speech;

    [Header("Interaction")]
    [Tooltip("false면 F 표시가 사라지고 입력도 막힌다")]
    [SerializeField] private bool canInteract = true;

    //============== 내부 변수 ==============
    private const string InteractActionName = "Interact";

    private PlayerController playerController;
    private PlayerInput playerInput;
    private InputAction interactAction;
    private int playerColliderCount;
    private SpriteRenderer interactionPrompt;
    private bool speechSuppressed;

    //============== 외부에서 쓸 값 ==============
    public bool IsPlayerInRange => playerColliderCount > 0;
    public event Action OnInteracted;   // 범위 안에서 F(Interact)키를 눌렀을 때

    //============== 초기화 ==============
    private void Awake()
    {
        GetComponent<Collider2D>().isTrigger = true;
        CreateInteractionPrompt();
    }

    private void CreateInteractionPrompt()
    {
        if (interactionPromptSprite == null)
        {
            Debug.LogWarning("[NPCInteractPrompt] interactionPromptSprite가 비어 있습니다.", this);
            return;
        }

        if (npcRenderer == null)
            npcRenderer = GetComponentInChildren<SpriteRenderer>();

        var promptObject = new GameObject("NPC Interaction Prompt");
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

    //============== F 표시 위치/표시 여부 + 말풍선 연동 ==============
    private void LateUpdate()
    {
        SyncSpeech();

        if (interactionPrompt == null)
            return;

        bool visible = playerColliderCount > 0 && playerInput != null &&
            canInteract && !IsPlayerInventoryOpen();
        interactionPrompt.gameObject.SetActive(visible);
        if (!visible)
            return;

        // 월드 bounds 기준으로 배치해서 NPC 스케일/피벗 영향을 받지 않게 한다.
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
        // 피벗이 중앙이 아닌 스프라이트 보정
        position -= promptTransform.TransformVector(interactionPromptSprite.bounds.center);
        promptTransform.position = position;
    }

    //============== 말풍선 켜기/끄기 ==============
    // 플레이어가 범위 안에 있으면 말풍선 스크립트를 비활성화(OnDisable에서 말풍선이 숨겨짐),
    // 범위를 벗어나면 다시 활성화(OnEnable에서 대사 반복이 처음부터 다시 시작됨)
    private void SyncSpeech()
    {
        if (speech == null)
            return;

        bool shouldHide = playerColliderCount > 0 && playerInput != null && canInteract;
        if (shouldHide == speechSuppressed)
            return;

        speechSuppressed = shouldHide;
        speech.enabled = !shouldHide;
    }

    //============== F키 입력 ==============
    private void Update()
    {
        if (!canInteract || playerColliderCount <= 0 || playerInput == null)
            return;

        if (IsPlayerInventoryOpen())
            return;

        if (interactAction != null && interactAction.WasPressedThisFrame())
            OnInteracted?.Invoke();
    }

    //============== 외부 제어 ==============
    public void SetCanInteract(bool value)
    {
        canInteract = value;
    }

    private bool IsPlayerInventoryOpen()
    {
        return playerController != null && playerController.IsInventoryOpen;
    }

    //============== 플레이어 감지 (NPCShopBase와 동일) ==============
    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerController controller = other.GetComponentInParent<PlayerController>();
        if (controller == null)
            return;

        playerColliderCount++;
        playerController = controller;
        playerInput = controller.GetComponent<PlayerInput>();
        if (playerInput != null)
            interactAction = playerInput.actions.FindAction(InteractActionName, false);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerController>() != playerController)
            return;

        playerColliderCount = Mathf.Max(0, playerColliderCount - 1);
    }

    private void OnDisable()
    {
        playerColliderCount = 0;
        if (interactionPrompt != null)
            interactionPrompt.gameObject.SetActive(false);

        // 이 스크립트가 꺼질 때 말풍선이 계속 꺼진 채로 남지 않게 복구
        if (speech != null && speechSuppressed)
            speech.enabled = true;
        speechSuppressed = false;
    }
}