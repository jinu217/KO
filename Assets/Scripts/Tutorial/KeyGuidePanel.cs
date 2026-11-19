using UnityEngine;
using UnityEngine.InputSystem;

// [키 안내 패널]
// - 설정 > Controls에 있는 조작키를 화면 오른쪽 아래에 표시한다.
// - 숫자 0(상단 숫자키 또는 키패드)으로 켜고 끈다.
// - 켜짐/꺼짐 상태는 모든 씬이 공유하고 PlayerPrefs에 저장한다.
//   (한 씬에서 끄면 다음 씬에서도, 게임을 다시 켜도 꺼진 상태가 유지된다)
// - 이 컴포넌트는 항상 켜져 있는 오브젝트에 두고, 실제로 보이는 부분은 panelRoot로 연결한다.
public class KeyGuidePanel : MonoBehaviour
{
    private const string VisiblePrefKey = "KeyGuideVisible";

    [Tooltip("켜고 끌 패널 (이미지·텍스트 묶음)")]
    [SerializeField] private GameObject panelRoot;
    [Tooltip("저장된 값이 없을 때(처음 실행) 패널을 보여 줄지 여부")]
    [SerializeField] private bool visibleOnStart = true;

    private void Start()
    {
        ApplyVisible(PlayerPrefs.GetInt(VisiblePrefKey, visibleOnStart ? 1 : 0) == 1);
    }

    private void Update()
    {
        if (panelRoot == null || Keyboard.current == null)
            return;

        if (Keyboard.current.digit0Key.wasPressedThisFrame || Keyboard.current.numpad0Key.wasPressedThisFrame)
        {
            bool visible = !panelRoot.activeSelf;
            ApplyVisible(visible);
            PlayerPrefs.SetInt(VisiblePrefKey, visible ? 1 : 0);
        }
    }

    private void ApplyVisible(bool visible)
    {
        if (panelRoot != null)
            panelRoot.SetActive(visible);
    }
}
