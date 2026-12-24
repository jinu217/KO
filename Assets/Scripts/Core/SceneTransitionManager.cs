using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneTransitionManager : MonoBehaviour
{
    //============== 로딩 화면 시간/진행 바 ==============
    // 패널 표시 → 현재 씬 최소 1초(그동안 다음 씬 미리 불러오기) → 다음 씬 최소 2초 → 패널 닫기
    private const float CurrentSceneMinDuration = 1f;     // 현재 씬에서 패널을 보여 주는 최소 시간
    private const float NextSceneMinDuration = 2f;        // 다음 씬 활성화 후 패널을 보여 주는 최소 시간
    private const float CompletedHoldDuration = 0.2f;     // 다음 씬 구간 중 마지막에 100%로 멈춰 있는 시간
    private const float CurrentSceneProgress = 0.5f;      // 현재 씬 구간이 끝날 때의 진행률
    private const float SlowLoadProgressCap = 0.65f;      // 로딩이 1초를 넘길 때 천천히 다가가는 상한
    private const float SlowLoadApproachRate = 1.5f;      // 상한에 다가가는 속도(초당 남은 거리 비율)
    private const float MaxProgressStep = 0.1f;           // 로딩 끊김으로 한 프레임이 길어도 시간이 한 번에 건너뛰지 않게 하는 상한

    private sealed class PendingTransition
    {
        public string TargetSceneName;
        public string TargetSpawnId;
        public bool SaveBeforeLoad;
    }

    public static SceneTransitionManager Instance { get; private set; }

    private PendingTransition pendingTransition;
    private SceneLoadingPanel loadingPanel;
    private bool isTransitioning;
    private float displayedProgress;
    private float previousTimeScale = 1f;

    public bool IsTransitioning => isTransitioning;
    public bool HasPendingTransition => pendingTransition != null;
    public float DisplayedProgress => displayedProgress;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        // 씬에 배치된 매니저가 다른 오브젝트의 자식이어도
        // DontDestroyOnLoad가 정상 작동하도록 독립된 루트로 분리한다.
        if (transform.parent != null)
            transform.SetParent(null, true);

        DontDestroyOnLoad(gameObject);
    }

    //============== 씬 로드 이벤트 등록 ==============
    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    //============== 현재 씬 도달 기록 ==============
    private void Start()
    {
        RecordStageFromSceneName(SceneManager.GetActiveScene().name);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public static SceneTransitionManager GetOrCreate()
    {
        if (Instance != null)
            return Instance;

        SceneTransitionManager found = FindFirstObjectByType<SceneTransitionManager>();
        if (found != null)
            return found;

        GameObject managerObject = new GameObject(nameof(SceneTransitionManager));
        return managerObject.AddComponent<SceneTransitionManager>();
    }

    public void PrepareAutoExit(
        PlayerController player,
        string targetSceneName,
        string targetSpawnId,
        bool saveBeforeLoad,
        float autoMoveSpeed)
    {
        if (player == null || isTransitioning)
            return;

        if (string.IsNullOrWhiteSpace(targetSceneName))
        {
            Debug.LogWarning("씬 전환 대상 이름이 비어 있어 자동 전진을 시작하지 않습니다.", this);
            return;
        }

        pendingTransition = new PendingTransition
        {
            TargetSceneName = targetSceneName,
            TargetSpawnId = targetSpawnId,
            SaveBeforeLoad = saveBeforeLoad
        };

        player.StartAutoMoveForward(autoMoveSpeed);
    }

    public bool TryLoadPendingTransition(PlayerController player)
    {
        if (isTransitioning || pendingTransition == null)
            return false;

        StartCoroutine(LoadPendingTransitionRoutine(player, pendingTransition));
        return true;
    }

    public void RegisterLoadingPanel(SceneLoadingPanel panel)
    {
        if (panel == null)
            return;

        loadingPanel = panel;
        loadingPanel.SetProgress(displayedProgress);

        if (isTransitioning)
            loadingPanel.Show();
        else
            loadingPanel.HideImmediate();
    }

    public void UnregisterLoadingPanel(SceneLoadingPanel panel)
    {
        if (loadingPanel == panel)
            loadingPanel = null;
    }

    private IEnumerator LoadPendingTransitionRoutine(
        PlayerController player,
        PendingTransition transition)
    {
        isTransitioning = true;
        // 히트 스탑(일시적인 슬로모션) 중에 전환이 시작돼도 그 값을 되돌리지 않도록 1 미만은 정상 속도로 본다.
        // 히트 스탑을 되돌릴 코루틴은 이전 씬과 함께 사라지므로, 그대로 두면 다음 씬이 느린 속도로 고정된다.
        previousTimeScale = Time.timeScale >= 1f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        AudioManager.Instance?.SetLoadingAudioActive(true);
        AudioManager.Instance?.PlayWorldSound(WorldSoundId.PortalUse);
        displayedProgress = 0f;
        ShowLoadingPanel();

        if (player != null)
            player.PauseKeyboardControl();

        // 다음 씬을 불러오기 전에 현재 상태를 저장한다. (불러오기를 시작한 뒤에는 취소할 수 없다)
        if (!SaveBeforeTransition(player, transition))
        {
            SaveFailureNotice.Show();
            AbortTransition(player, "저장에 실패하여 씬 이동을 취소했습니다. 출구를 벗어났다가 다시 진입해 재시도할 수 있습니다.");
            yield break;
        }

        AsyncOperation loadOperation = null;
        try { loadOperation = SceneManager.LoadSceneAsync(transition.TargetSceneName); }
        catch (System.Exception exception) { Debug.LogException(exception, this); }
        if (loadOperation == null)
        {
            AbortTransition(player, $"씬을 불러올 수 없습니다: {transition.TargetSceneName}");
            yield break;
        }

        loadOperation.allowSceneActivation = false;

        //============== ① 현재 씬: 최소 1초 (그동안 다음 씬을 미리 불러온다) ==============
        // 0 → 50%를 1초 동안 일정하게 채우고, 로딩이 더 걸리면 65%를 넘지 않게 천천히 다가간다.
        float elapsed = 0f;
        float progress = 0f;
        while (elapsed < CurrentSceneMinDuration || loadOperation.progress < 0.9f)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, MaxProgressStep);
            elapsed += dt;
            if (elapsed < CurrentSceneMinDuration)
                progress = CurrentSceneProgress * (elapsed / CurrentSceneMinDuration);
            else
                progress = Mathf.Max(CurrentSceneProgress,
                    progress + (SlowLoadProgressCap - progress) * (1f - Mathf.Exp(-SlowLoadApproachRate * dt)));
            SetProgress(progress);
            yield return null;
        }

        SetProgress(Mathf.Max(progress, CurrentSceneProgress));
        loadOperation.allowSceneActivation = true;

        while (!loadOperation.isDone)
            yield return null;

        //============== ② 다음 씬: 최소 2초 ==============
        // 현재 값 → 100%를 끝으로 갈수록 느려지게 채우고, 마지막 0.2초는 100%로 멈춰 있는다.
        // 새 씬의 Awake/Start와 로딩 패널 등록이 끝나도록 한 프레임 기다린 뒤 시작한다.
        yield return null;
        float fromProgress = displayedProgress;
        float fillDuration = NextSceneMinDuration - CompletedHoldDuration;
        elapsed = 0f;
        while (elapsed < NextSceneMinDuration)
        {
            elapsed += Mathf.Min(Time.unscaledDeltaTime, MaxProgressStep);
            float t = Mathf.Clamp01(elapsed / fillDuration);
            float eased = 1f - (1f - t) * (1f - t);
            SetProgress(Mathf.Lerp(fromProgress, 1f, eased));
            yield return null;
        }

        SetProgress(1f);

        loadingPanel?.Hide();
        pendingTransition = null;
        isTransitioning = false;
        Time.timeScale = previousTimeScale;
        AudioManager.Instance?.SetLoadingAudioActive(false);
    }

    private bool SaveBeforeTransition(PlayerController player, PendingTransition transition)
    {
        if (!transition.SaveBeforeLoad || SaveData.Instance == null)
            return true;

        player?.UpdateSaveData();
        string previousStage = SaveData.Instance.persistent.nextStage;
        string previousSpawn = SaveData.Instance.run.spawnId;
        SaveData.Instance.persistent.nextStage = transition.TargetSceneName;
        SaveData.Instance.run.spawnId = transition.TargetSpawnId;

        bool saved = SaveData.Instance.currentSlot <= 0 ||
            (SaveManager.Instance != null && SaveManager.Instance.Save(SaveData.Instance.currentSlot));
        if (!saved)
        {
            SaveData.Instance.persistent.nextStage = previousStage;
            SaveData.Instance.run.spawnId = previousSpawn;
        }
        return saved;
    }

    private void ShowLoadingPanel()
    {
        loadingPanel?.Show();
        loadingPanel?.SetProgress(0f);
    }

    private void SetProgress(float progress)
    {
        displayedProgress = Mathf.Clamp01(progress);
        loadingPanel?.SetProgress(displayedProgress);
    }

    private void AbortTransition(PlayerController player, string message)
    {
        Debug.LogError(message, this);
        loadingPanel?.Hide();
        player?.ResumeKeyboardControl();
        isTransitioning = false;
        Time.timeScale = previousTimeScale;
        AudioManager.Instance?.SetLoadingAudioActive(false);
        displayedProgress = 0f;
    }

    //============== 씬 로드 완료 ==============
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!isTransitioning) pendingTransition = null;
        RecordStageFromSceneName(scene.name);
    }


    //============== 씬 이름으로 도달 기록 ==============
    private void RecordStageFromSceneName(string sceneName)
    {
        if (SaveData.Instance == null) return;
        if (SaveData.Instance.run == null) return;

        if (!sceneName.StartsWith("Stage")) return;

        string stageInfo = sceneName.Substring(5);
        string[] parts = stageInfo.Split('-');

        if (parts.Length != 2) return;

        if (!int.TryParse(parts[0], out int stage)) return;
        if (!int.TryParse(parts[1], out int subStage)) return;

        SaveData.Instance.run.RecordReachedStage(stage, subStage);

        Debug.Log(
            $"최고 도달 스테이지: Stage " +
            $"{SaveData.Instance.run.highestReachedStage}-" +
            $"{SaveData.Instance.run.highestReachedSubStage}"
        );
    }
}
