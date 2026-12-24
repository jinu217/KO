
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class DeathSceneController : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text countText;

    [SerializeField] private CanvasGroup titleGroup;
    [SerializeField] private CanvasGroup countGroup;

    [Header("Animation")]
    [SerializeField] private float fadeTime = 1.5f;
    [SerializeField] private float waitTime = 1.5f;

    [Header("Result UI")]
    [SerializeField] private GameObject resultPanel;

    // 결과창 목록
    [Header("결과창 텍스트")]
    [SerializeField] private TMP_Text killCountText;
    [SerializeField] private TMP_Text eliteKillCountText;
    [SerializeField] private TMP_Text midBossKillCountText;
    [SerializeField] private TMP_Text mainBossKillCountText;
    [SerializeField] private TMP_Text reachedStageText;
    [SerializeField] private TMP_Text soulRewardText;
    [SerializeField] private TMP_Text currentSoulText;

    // 숫자만 표시하는 Text
    [Header("결과창 수치")]
    [SerializeField] private TMP_Text killCountValueText;
    [SerializeField] private TMP_Text eliteKillCountValueText;
    [SerializeField] private TMP_Text midBossKillCountValueText;
    [SerializeField] private TMP_Text mainBossKillCountValueText;
    [SerializeField] private TMP_Text reachedStageValueText;
    [SerializeField] private TMP_Text soulRewardValueText;
    [SerializeField] private TMP_Text currentSoulValueText;

    [Header("결과창 이미지")]
    [SerializeField] private GameObject soulRewardIcon;
    [SerializeField] private GameObject currentSoulIcon;
    [SerializeField] private GameObject soulRewardTopBar;
    [SerializeField] private GameObject soulRewardBottomBar;

    [Header("아이콘 위치")]
    [SerializeField] private float iconSpacing = 10f;

    [Header("Result Animation")]
    [SerializeField] private float resultStartDelay = 1.5f;
    [SerializeField] private float countDuration = 1f;
    [SerializeField] private float countInterval = 0.5f;

    //============== Sound ==============

    [Header("Sound")]
    [SerializeField] private float countSoundInterval = 0.08f;
    [SerializeField] private float bgmFadeOutTime = 1.0f;
    [SerializeField] private float sfxFadeOutTime = 0.8f;

    private float nextCountSoundTime = 0f;

    [Header("Continue UI")]
    [SerializeField] private TMP_Text continueText;

    private int deathCount = 0;
    private bool canContinue = false;
    private bool isWaitingForContinue = false;
    private Coroutine continueBlinkCoroutine;


    // =========================================================
    // 초기화
    // =========================================================

    private void Start()
    {
        // 이전 씬에서 남은 일시정지 상태로 결과 연출이 멈추지 않게 한다.
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        ShopInteractionState.IsPauseMenuOpen = false;

        if (SaveData.Instance != null)
        {
            deathCount = SaveData.Instance.persistent.deathCount;
            Debug.Log("DeathScene에서 deathCount = " + deathCount);
        }
        else
        {
            Debug.Log("DeathScene에서 SaveData가 없습니다.");
        }

        if (resultPanel != null)
        {
            resultPanel.SetActive(false);
        }

        if (continueText != null)
        {
            continueText.gameObject.SetActive(false);
        }

        StartCoroutine(DeathRoutine());
    }


    // =========================================================
    // 입력 처리
    // =========================================================

    private void Update()
    {
        if (!isWaitingForContinue)
            return;

        if (Input.GetKeyDown(KeyCode.F))
        {
            // F 입력 확인음
            UISound.Play(UISoundId.DeathContinueConfirm);

            canContinue = true;
        }
    }


    // =========================================================
    // 현재 보유 Soul 아이콘 위치 갱신
    // =========================================================

    private void UpdateIconPosition(TMP_Text valueText, GameObject icon)
    {
        if (valueText == null || icon == null)
            return;

        valueText.ForceMeshUpdate();

        RectTransform textRect = valueText.rectTransform;
        RectTransform iconRect = icon.GetComponent<RectTransform>();

        if (iconRect == null)
            return;

        float rightLocalX = textRect.rect.xMax - valueText.margin.z;
        float rightWorldX = textRect.TransformPoint(
            new Vector3(rightLocalX, 0f, 0f)
        ).x;

        float textWidthWorld =
            valueText.preferredWidth * textRect.lossyScale.x;

        float textLeftWorldX = rightWorldX - textWidthWorld;

        float iconRightWorldX =
            textLeftWorldX - iconSpacing * textRect.lossyScale.x;

        float iconWidthWorld =
            iconRect.rect.width * iconRect.lossyScale.x;

        float iconPivotWorldX =
            iconRightWorldX - iconWidthWorld * (1f - iconRect.pivot.x);

        Vector3 pos = iconRect.position;
        pos.x = iconPivotWorldX;
        iconRect.position = pos;
    }

    // =========================================================
    // 회차 문구 진입 시 BGM 정지
    // =========================================================
    private void StopDeathBGM()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.FadeOutBGM(bgmFadeOutTime);
    }

    // =========================================================
    // 숫자 카운팅 효과음
    // =========================================================

    private void PlayCountTick()
    {
        if (Time.unscaledTime < nextCountSoundTime)
            return;

        UISound.Play(UISoundId.DeathCountTick);

        nextCountSoundTime =
            Time.unscaledTime + countSoundInterval;
    }

    // =========================================================
    // 결과창 연출
    // =========================================================

    private IEnumerator ShowResult()
    {
        RunData run = SaveData.Instance.run;

        //============== 처치 및 도달 기록 ==============

        int killCount = run.killCount;
        int eliteKillCount = run.eliteKillCount;
        int midBossKillCount = run.midBossKillCount;
        int mainBossKillCount = run.mainBossKillCount;

        int highestReachedStage = run.highestReachedStage;
        int highestReachedSubStage = run.highestReachedSubStage;


        //============== 보상 기준 ==============

        int rewardSoul = RunSoulReward.Calculate(run);


        //============== 현재 보유 Soul ==============

        int currentSoul = SaveData.Instance.persistent.soul;


        // =====================================================
        // 모든 결과 항목 숨김
        // =====================================================

        killCountText.gameObject.SetActive(false);
        eliteKillCountText.gameObject.SetActive(false);
        midBossKillCountText.gameObject.SetActive(false);
        mainBossKillCountText.gameObject.SetActive(false);
        reachedStageText.gameObject.SetActive(false);
        soulRewardText.gameObject.SetActive(false);
        currentSoulText.gameObject.SetActive(false);

        killCountValueText.gameObject.SetActive(false);
        eliteKillCountValueText.gameObject.SetActive(false);
        midBossKillCountValueText.gameObject.SetActive(false);
        mainBossKillCountValueText.gameObject.SetActive(false);
        reachedStageValueText.gameObject.SetActive(false);
        soulRewardValueText.gameObject.SetActive(false);
        currentSoulValueText.gameObject.SetActive(false);

        soulRewardIcon.SetActive(false);
        currentSoulIcon.SetActive(false);
        soulRewardTopBar.SetActive(false);
        soulRewardBottomBar.SetActive(false);


        // =====================================================
        // 씬 시작 후 대기
        // =====================================================

        yield return new WaitForSeconds(resultStartDelay);


        // =====================================================
        // 결과창 활성화
        // =====================================================

        resultPanel.SetActive(true);

        UISound.Play(UISoundId.DeathResultPanel);


        // =====================================================
        // 1. 일반 몬스터 처치
        // =====================================================

        killCountText.gameObject.SetActive(true);
        killCountValueText.gameObject.SetActive(true);

        killCountText.text = "일반 몬스터 처치";
        killCountValueText.text = "0";

        yield return CountNumber(
            0,
            killCount,
            countDuration,
            value =>
            {
                killCountValueText.text = value.ToString();
            }
        );

        UISound.Play(UISoundId.DeathCategoryComplete);

        yield return new WaitForSeconds(countInterval);


        // =====================================================
        // 2. 엘리트 몬스터 처치
        // =====================================================

        eliteKillCountText.gameObject.SetActive(true);
        eliteKillCountValueText.gameObject.SetActive(true);

        eliteKillCountText.text = "엘리트 몬스터 처치";
        eliteKillCountValueText.text = "0";

        yield return CountNumber(
            0,
            eliteKillCount,
            countDuration,
            value =>
            {
                eliteKillCountValueText.text = value.ToString();
            }
        );

        UISound.Play(UISoundId.DeathCategoryComplete);

        yield return new WaitForSeconds(countInterval);


        // =====================================================
        // 3. 미드보스 처치
        // =====================================================

        midBossKillCountText.gameObject.SetActive(true);
        midBossKillCountValueText.gameObject.SetActive(true);

        midBossKillCountText.text = "미드보스 처치";
        midBossKillCountValueText.text = "0";

        yield return CountNumber(
            0,
            midBossKillCount,
            countDuration,
            value =>
            {
                midBossKillCountValueText.text = value.ToString();
            }
        );

        UISound.Play(UISoundId.DeathCategoryComplete);

        yield return new WaitForSeconds(countInterval);


        // =====================================================
        // 4. 메인보스 처치
        // =====================================================

        mainBossKillCountText.gameObject.SetActive(true);
        mainBossKillCountValueText.gameObject.SetActive(true);

        mainBossKillCountText.text = "메인보스 처치";
        mainBossKillCountValueText.text = "0";

        yield return CountNumber(
            0,
            mainBossKillCount,
            countDuration,
            value =>
            {
                mainBossKillCountValueText.text = value.ToString();
            }
        );

        UISound.Play(UISoundId.DeathCategoryComplete);

        yield return new WaitForSeconds(countInterval);


        // =====================================================
        // 5. 최고 도달 스테이지
        // =====================================================

        reachedStageText.gameObject.SetActive(true);
        reachedStageValueText.gameObject.SetActive(true);

        reachedStageText.text = "도달 스테이지";

        if (highestReachedStage > 0)
        {
            reachedStageValueText.text =
                $"Stage {highestReachedStage}-{highestReachedSubStage}";
        }
        else
        {
            reachedStageValueText.text = "-";
        }

        UISound.Play(UISoundId.DeathStageReveal);
        yield return new WaitForSeconds(countInterval);
        yield return new WaitForSeconds(1f); // 획득소울 등장 대기


        // =====================================================
        // 6. 획득 Soul
        // =====================================================

        soulRewardTopBar.SetActive(true);
        soulRewardBottomBar.SetActive(true);

        soulRewardText.gameObject.SetActive(true);
        soulRewardValueText.gameObject.SetActive(true);
        soulRewardIcon.SetActive(true);

        soulRewardText.text = "획득 Soul";
        soulRewardValueText.text = "+ 0";

        yield return CountNumber(
            0,
            rewardSoul,
            countDuration,
            value =>
            {
                soulRewardValueText.text = "+ " + value.ToString();
            }
        );


        // =====================================================
        // 획득 Soul을 영구 재화에 추가
        // =====================================================

        SaveData.Instance.persistent.soul += rewardSoul;

        if (rewardSoul > 0)
            UISound.Play(UISoundId.DeathCategoryComplete);

        Debug.Log($"획득 Soul : {rewardSoul}");

        yield return new WaitForSeconds(countInterval);
        yield return new WaitForSeconds(0.8f); //현재보유소울 등장 대기


        // =====================================================
        // 7. 현재 보유 Soul
        // =====================================================

        int newCurrentSoul = SaveData.Instance.persistent.soul;

        currentSoulText.gameObject.SetActive(true);
        currentSoulValueText.gameObject.SetActive(true);
        currentSoulIcon.SetActive(true);

        currentSoulText.text = "현재 보유 Soul";
        currentSoulValueText.text = currentSoul.ToString();

        UpdateIconPosition(currentSoulValueText, currentSoulIcon);

        yield return CountNumber(
            currentSoul,
            newCurrentSoul,
            countDuration,
            value =>
            {
                currentSoulValueText.text = value.ToString();
                UpdateIconPosition(currentSoulValueText, currentSoulIcon);
            }
        );

        Debug.Log(
            $"현재 보유 Soul : {SaveData.Instance.persistent.soul}"
        );
    }


    // =========================================================
    // 숫자 카운팅
    // =========================================================

    private IEnumerator CountNumber(
        int startValue,
        int targetValue,
        float duration,
        System.Action<int> onValueChanged)
    {
        if (targetValue <= 0 || targetValue == startValue)
        {
            onValueChanged?.Invoke(targetValue);
            yield break;
        }

        float elapsed = 0f;

        int previousValue = startValue;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float progress =
                Mathf.Clamp01(elapsed / duration);

            int currentValue =
                Mathf.RoundToInt(
                    Mathf.Lerp(
                        startValue,
                        targetValue,
                        progress
                    )
                );

            if (currentValue != previousValue)
            {
                onValueChanged?.Invoke(currentValue);

                // 숫자가 실제로 바뀔 때만 틱 재생
                PlayCountTick();

                previousValue = currentValue;
            }

            yield return null;
        }

        // 마지막에는 정확한 값 표시
        onValueChanged?.Invoke(targetValue);
    }


    // =========================================================
    // 계속하기 텍스트 깜빡임
    // =========================================================

    private IEnumerator BlinkContinueText()
    {
        while (isWaitingForContinue)
        {
            yield return FadeTextAlpha(continueText, 0f, 1f, 0.5f);

            yield return new WaitForSeconds(0.3f);

            yield return FadeTextAlpha(continueText, 1f, 0f, 0.5f);

            yield return new WaitForSeconds(0.3f);
        }
    }


    private IEnumerator FadeTextAlpha(
        TMP_Text text,
        float from,
        float to,
        float duration)
    {
        float elapsed = 0f;

        Color color = text.color;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float alpha =
                Mathf.Lerp(
                    from,
                    to,
                    elapsed / duration
                );

            color.a = alpha;
            text.color = color;

            yield return null;
        }

        color.a = to;
        text.color = color;
    }


    // =========================================================
    // 데스씬 전체 진행
    // =========================================================

    private IEnumerator DeathRoutine()
    {
        //================== 로드로 진입한 경우 ====================

        if (SaveData.Instance.isLoadIntro)
        {
            resultPanel.SetActive(false);

            titleText.text = "영애님을 구하는";
            countText.text = $"{deathCount + 1}번째 시도";

            titleGroup.alpha = 0;
            countGroup.alpha = 0;

            yield return new WaitForSeconds(0.5f);

            StopDeathBGM();  
            UISound.Play(UISoundId.DeathAttemptReveal);
            yield return Fade(titleGroup, 0, 1);

            yield return new WaitForSeconds(0.5f);

            yield return Fade(countGroup, 0, 1);

            yield return new WaitForSeconds(waitTime);

            StartCoroutine(Fade(titleGroup, 1, 0));
            StartCoroutine(Fade(countGroup, 1, 0));

            yield return new WaitForSeconds(fadeTime);

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.FadeOutSFX(sfxFadeOutTime);
                yield return new WaitForSecondsRealtime(sfxFadeOutTime);
            }

            SaveData.Instance.isLoadIntro = false;

            SceneManager.LoadScene(
                SaveData.Instance.persistent.nextStage
            );

            yield break;
        }


        //================== 사망으로 진입한 경우 ====================

        continueText.gameObject.SetActive(false);


        //================== 결과창 순차 표시 ====================

        yield return StartCoroutine(ShowResult());


        //================== F key 입력 대기 ====================

        continueText.text = "\" F \" Key를 눌러 계속..";

        canContinue = false;
        isWaitingForContinue = true;

        continueText.gameObject.SetActive(true);

        continueBlinkCoroutine =
            StartCoroutine(BlinkContinueText());

        while (!canContinue)
        {
            yield return null;
        }

        isWaitingForContinue = false;


        // 깜빡임 종료
        if (continueBlinkCoroutine != null)
        {
            StopCoroutine(continueBlinkCoroutine);
            continueBlinkCoroutine = null;
        }

        // 텍스트 알파 복구
        Color color = continueText.color;
        color.a = 1f;
        continueText.color = color;

        continueText.gameObject.SetActive(false);

        resultPanel.SetActive(false);


        //================== 사망 문구 ====================

        titleText.text = "영애님을 구하는";
        countText.text = $"{deathCount + 1}번째 시도";

        titleGroup.alpha = 0;
        countGroup.alpha = 0;

        yield return new WaitForSeconds(0.5f);

        StopDeathBGM();
        UISound.Play(UISoundId.DeathAttemptReveal);
        yield return Fade(titleGroup, 0, 1);

        yield return new WaitForSeconds(0.5f);

        yield return Fade(countGroup, 0, 1);

        yield return new WaitForSeconds(waitTime);

        StartCoroutine(Fade(titleGroup, 1, 0));
        StartCoroutine(Fade(countGroup, 1, 0));

        yield return new WaitForSeconds(fadeTime);


        //================== 다음 회차 시작 ====================

        SaveData.Instance.persistent.nextStage = "Tutorial_N";

        SaveData.Instance.ResetRun();

        // 사망 결과(사망 횟수, 소울, 새 회차)는 반드시 남아야 하므로 실패하면 몇 번 더 시도하고 안내한다.
        // 그래도 실패하면 메모리 상태는 유지되어 다음 방 이동 저장에서 다시 기록된다.
        bool saved = false;
        for (int attempt = 0; attempt < 3 && !saved; attempt++)
        {
            if (attempt > 0)
                yield return new WaitForSecondsRealtime(0.5f);
            saved = SaveManager.Instance.Save(SaveData.Instance.currentSlot);
        }
        if (!saved && SaveData.Instance.currentSlot > 0)
            SaveFailureNotice.Show();

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.FadeOutSFX(sfxFadeOutTime);
            yield return new WaitForSecondsRealtime(sfxFadeOutTime);
        }

        SceneManager.LoadScene("Tutorial_N");
    }


    // =========================================================
    // 페이드
    // =========================================================

    private IEnumerator Fade(
        CanvasGroup group,
        float from,
        float to)
    {
        float t = 0f;

        while (t < fadeTime)
        {
            t += Time.deltaTime;

            group.alpha =
                Mathf.Lerp(
                    from,
                    to,
                    t / fadeTime
                );

            yield return null;
        }

        group.alpha = to;
    }
}
