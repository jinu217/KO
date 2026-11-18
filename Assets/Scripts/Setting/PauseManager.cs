
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public static class ShopInteractionState
{
    public static bool IsOpen { get; set; }
    public static int LastClosedFrame { get; set; } = -1;
    public static bool BlockPauseThisFrame => IsOpen || Time.frameCount <= LastClosedFrame + 1;

    public static bool IsPauseMenuOpen { get; set; }
    public static int LastPauseClosedFrame { get; set; } = -1;
    public static bool BlockShopThisFrame => IsPauseMenuOpen || Time.frameCount <= LastPauseClosedFrame + 1 ||
        (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsTransitioning);
}

public class PauseManager : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject settingPanel;

    [Header("Confirm Panel")]
    [SerializeField] private GameObject confirmPanel;
    [SerializeField] private TMP_Text confirmText;

    [Header("Controller")]
    [SerializeField] private PauseController pauseController;
    [SerializeField] private SettingController settingController;
    [SerializeField] private PlayerController playerController;

    [Header("Inventory Pause")]
    [SerializeField] private InventoryUI inventoryUI;

    public bool IsPaused { get; private set; }
    public bool IsSettingOpen => settingPanel != null && settingPanel.activeSelf;

    // 확인 패널이 열려 있는지
    public bool IsConfirmOpen =>
        confirmPanel != null && confirmPanel.activeSelf;

    // 현재 확인 중인 작업
    private ConfirmType currentConfirmType;
    // 확인 패널이 열린 프레임 (같은 프레임의 F 입력이 바로 '확인'으로 처리되는 것 방지)
    private int confirmOpenedFrame = -1;

    private enum ConfirmType
    {
        None,
        Title,
        Quit
    }

    // =========================
    // 초기화
    // =========================
    private void Start()
    {
        if (pausePanel != null)
            pausePanel.SetActive(false);

        if (settingPanel != null)
            settingPanel.SetActive(false);

        if (confirmPanel != null)
            confirmPanel.SetActive(false);

        if (SceneTransitionManager.Instance == null || !SceneTransitionManager.Instance.IsTransitioning)
            Time.timeScale = 1f;
        IsPaused = false;
        ShopInteractionState.IsPauseMenuOpen = false;
        ShopInteractionState.LastPauseClosedFrame = Time.frameCount;
        currentConfirmType = ConfirmType.None;

        //============== 이전 씬에서 남은 정지 상태 초기화 ==============
        ShopInteractionState.IsPauseMenuOpen = false;
    }

    private void Update()
    {
        if (ShopInteractionState.BlockPauseThisFrame)
            return;

        // =========================
        // 확인 패널 입력 처리
        // =========================
        if (IsConfirmOpen)
        {
            HandleConfirmInput();
            return;
        }

        // =========================
        // 설정창이 열려 있을 때
        // =========================
        if (settingPanel != null && settingPanel.activeSelf)
            return;

        // =========================
        // ESC 입력
        // =========================
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            // 튜토리얼북이 열려 있으면 처리하지 않음
            if (TutorialBookUI.IsAnyOpen)
                return;

            // 튜토리얼북을 닫는 데 사용한 ESC라면 처리하지 않음
            if (TutorialBookUI.EscUsedToClose)
            {
                TutorialBookUI.ClearEscUsedToClose();
                return;
            }

            // 상자 보상 창이 열려 있으면 일시정지하지 않음 (재개 시 보상 창 뒤에서 게임이 움직이는 문제 방지)
            if (!IsPaused && ChestRewardPanel.IsAnyOpen)
                return;

            // 정지 / 재개
            if (IsPaused)
            {
                //============== 사운드: ESC로 정지 패널 닫기 ==============
                UISound.Play(UISoundId.Cancel);
                Resume();
            }
            else
            {
                Pause();
            }
        }
    }

    // =========================
    // 확인 패널 입력 처리
    // F = 확인
    // ESC = 취소
    // =========================
    private void HandleConfirmInput()
    {
        //============== 확인창을 연 같은 프레임의 입력은 무시 ==============
        if (Time.frameCount == confirmOpenedFrame)
            return;

        // F = 확인
        if (Input.GetKeyDown(KeyCode.F))
        {
            ConfirmAction();
            return;
        }

        // ESC = 취소
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            CancelConfirm();
        }
    }

    // =========================
    // 게임 일시정지
    // =========================
    public void Pause()
    {
        if (IsPaused || (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsTransitioning))
            return;

        // 사망 처리 중에는 일시정지하지 않는다 (데스씬 전환이 멈춘 시간으로 진행되는 문제 방지)
        if (playerController == null)
            playerController = FindFirstObjectByType<PlayerController>();
        if (playerController != null && playerController.IsGameOver)
            return;

        IsPaused = true;
        ShopInteractionState.IsPauseMenuOpen = true;

        //============== 사운드: 정지 패널 열기 ==============
        UISound.Play(UISoundId.DialogOpen);

        if (pausePanel != null)
            pausePanel.SetActive(true);

        // 메뉴를 첫 번째로 초기화
        pauseController?.ResetSelection();

        // 플레이어의 모든 게임플레이 입력 차단
        playerController?.SetPauseMenuInputBlocked(true);

        Time.timeScale = 0f;
    }

    // =========================
    // 게임 재개
    // =========================
    public void Resume()
    {
        IsPaused = false;
        ShopInteractionState.IsPauseMenuOpen = false;

        //============== 정지를 닫은 프레임 기록 (같은 프레임 F 입력 상호작용 방지) ==============
        ShopInteractionState.LastPauseClosedFrame = Time.frameCount;

        if (pausePanel != null)
            pausePanel.SetActive(false);

        if (settingPanel != null)
            settingPanel.SetActive(false);

        if (confirmPanel != null)
            confirmPanel.SetActive(false);

        currentConfirmType = ConfirmType.None;

        // 플레이어 입력 허용
        playerController?.SetPauseMenuInputBlocked(false);

        // 인벤토리나 상자 보상 창이 열려 있으면 계속 일시정지
        if ((inventoryUI != null && inventoryUI.IsOpen) || ChestRewardPanel.IsAnyOpen)
        {
            Time.timeScale = 0f;
        }
        else
        {
            Time.timeScale = 1f;
        }
    }

    // =========================
    // 설정창 열기
    // =========================
    public void OpenSetting()
    {
        if (pausePanel != null)
            pausePanel.SetActive(false);

        settingController.OpenPanel();
        settingController.ResetSelection();
    }

    // =========================
    // 설정창 닫기
    // =========================
    public void CloseSetting()
    {
        settingController.ClosePanel();

        if (pausePanel != null)
            pausePanel.SetActive(true);

        pauseController?.ResetSelection();
    }

    // =========================
    // 타이틀 확인 패널 열기
    // =========================
    public void OpenTitleConfirm()
    {
        currentConfirmType = ConfirmType.Title;
        confirmOpenedFrame = Time.frameCount;

        if (confirmText != null)
        {
            confirmText.text =
                "타이틀 화면으로 돌아가시겠습니까?\n\n확인 (F)  /  취소 (Esc)";
        }

        if (pausePanel != null)
            pausePanel.SetActive(false);

        if (confirmPanel != null)
            confirmPanel.SetActive(true);
    }

    // =========================
    // 게임 종료 확인 패널 열기
    // =========================
    public void OpenQuitConfirm()
    {
        currentConfirmType = ConfirmType.Quit;
        confirmOpenedFrame = Time.frameCount;

        if (confirmText != null)
        {
            confirmText.text =
                "게임을 종료하시겠습니까?\n\n확인 (F)  /  취소 (Esc)";
        }

        if (pausePanel != null)
            pausePanel.SetActive(false);

        if (confirmPanel != null)
            confirmPanel.SetActive(true);
    }

    // =========================
    // 확인 취소
    // =========================
    private void CancelConfirm()
    {
        //============== 사운드: 확인창 취소 ==============
        UISound.Play(UISoundId.Cancel);

        if (confirmPanel != null)
            confirmPanel.SetActive(false);

        currentConfirmType = ConfirmType.None;

        // 정지 패널로 복귀
        if (pausePanel != null)
            pausePanel.SetActive(true);

        pauseController?.ResetSelection();
    }

    // =========================
    // 확인 실행
    // =========================
    private void ConfirmAction()
    {
        if (currentConfirmType != ConfirmType.None) UISound.Play(UISoundId.CommonSelect);
        switch (currentConfirmType)
        {
            case ConfirmType.Title:
                ReturnToTitle();
                break;

            case ConfirmType.Quit:
                QuitGame();
                break;
        }
    }

    // =========================
    // 타이틀로 돌아가기
    // =========================
    private void ReturnToTitle()
    {
        Time.timeScale = 1f;
        IsPaused = false;
        ShopInteractionState.IsPauseMenuOpen = false;
        ShopInteractionState.LastPauseClosedFrame = Time.frameCount;

        if (confirmPanel != null)
            confirmPanel.SetActive(false);

        // 실제 타이틀 씬 이름과 일치해야 함
        SceneManager.LoadScene("Title Scene");
    }

    // =========================
    // 게임 종료
    // =========================
    private void QuitGame()
    {
        Time.timeScale = 1f;

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
