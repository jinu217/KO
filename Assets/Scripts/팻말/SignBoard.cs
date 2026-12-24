using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 팻말에 가까이 가면 F키 표시가 뜨고, 상호작용하면 확대 이미지 패널이 열리고, ESC로 닫는다.
// NPCShopBase와 같은 방식(PlayerInput의 Interact / ESC 액션, PauseKeyboardControl)을 사용한다.
[RequireComponent(typeof(Collider2D))]
public class SignBoard : MonoBehaviour
{
    //============== Inspector 설정 ==============
    [Header("상호작용 키 표시 (팻말 위에 둘 F키 오브젝트)")]
    [SerializeField] private GameObject interactionPrompt;

    [Header("확대 이미지 패널")]
    [SerializeField] private GameObject signPanel;   // 반투명 검은 배경 패널
    [SerializeField] private Image signImage;        // 패널 안의 확대 이미지
    [SerializeField] private Sprite signSprite;      // 팻말 확대 이미지

    private const string InteractActionName = "Interact";
    private const string EscapeActionName = "ESC";

    //============== 상태 ==============
    private PlayerController playerController;
    private PlayerInput playerInput;
    private InputAction interactAction;
    private InputAction escapeAction;
    private int playerColliderCount;
    private bool isOpen;

    //============== 초기화 ==============
    private void Awake()
    {
        GetComponent<Collider2D>().isTrigger = true;

        if (interactionPrompt != null) interactionPrompt.SetActive(false);
        if (signPanel != null) signPanel.SetActive(false);

        if (signImage != null)
        {
            if (signSprite != null) signImage.sprite = signSprite;
            signImage.preserveAspect = true;
        }
    }

    private void OnDisable()
    {
        // 열린 상태에서 오브젝트가 꺼지거나 씬이 넘어가도 조작이 잠기지 않게 정리
        CloseSign();
        playerColliderCount = 0;
        if (interactionPrompt != null) interactionPrompt.SetActive(false);
    }

    //============== 입력 처리 / 키 표시 ==============
    private void Update()
    {
        if (playerColliderCount <= 0 || playerInput == null)
        {
            SetPromptVisible(false);
            return;
        }

        //============== 열려 있을 때: ESC로 닫기 ==============
        if (isOpen)
        {
            SetPromptVisible(false);
            if (Pressed(escapeAction))
                CloseSign();
            return;
        }

        //============== 닫혀 있을 때: 키 표시 + F키로 열기 ==============
        // 인벤토리/상점이 열려 있거나, 정지 메뉴가 열려 있거나 방금 닫혔으면 상호작용 차단
        // (정지 메뉴에서 누른 F가 같은 프레임에 팻말을 여는 문제 방지)
        bool blocked = playerController.IsInventoryOpen
                       || ShopInteractionState.IsOpen
                       || ShopInteractionState.BlockShopThisFrame;
        SetPromptVisible(!blocked);

        if (!blocked && Pressed(interactAction))
            OpenSign();
    }

    private static bool Pressed(InputAction action)
    {
        return action != null && action.WasPressedThisFrame();
    }

    private void SetPromptVisible(bool visible)
    {
        if (interactionPrompt != null && interactionPrompt.activeSelf != visible)
            interactionPrompt.SetActive(visible);
    }

    //============== 패널 열기 / 닫기 ==============
    private void OpenSign()
    {
        isOpen = true;
        ShopInteractionState.IsOpen = true;

        if (signPanel != null)
            signPanel.SetActive(true);

        // 표지판 열기 효과음
        UISound.Play(UISoundId.SignOpen);

        playerController?.PauseKeyboardControl();
    }

    private void CloseSign()
    {
        if (!isOpen) return;

        isOpen = false;
        ShopInteractionState.IsOpen = false;
        ShopInteractionState.LastClosedFrame = Time.frameCount;

        if (signPanel != null)
            signPanel.SetActive(false);

        // 표지판 닫기 효과음
        UISound.Play(UISoundId.SignClose);

        playerController?.ResumeKeyboardControl();
    }

    //============== 플레이어 범위 감지 ==============
    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerController controller = other.GetComponentInParent<PlayerController>();
        if (controller == null) return;

        playerColliderCount++;
        CachePlayer(controller);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerController>() != playerController) return;

        playerColliderCount = Mathf.Max(0, playerColliderCount - 1);
        if (playerColliderCount == 0)
        {
            CloseSign();
            SetPromptVisible(false);
        }
    }

    private void CachePlayer(PlayerController controller)
    {
        playerController = controller;
        playerInput = controller.GetComponent<PlayerInput>();
        if (playerInput == null) return;

        interactAction = playerInput.actions.FindAction(InteractActionName, false);
        escapeAction = playerInput.actions.FindAction(EscapeActionName, false);
    }
}