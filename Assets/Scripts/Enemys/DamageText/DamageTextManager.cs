
using UnityEngine;

//============== DamageTextManager ==============
// - 데미지 텍스트 생성 관리
// - 월드 좌표를 UI 좌표로 변환
// - 데미지 텍스트 프리팹 생성
// - 크리티컬 여부 전달

public class DamageTextManager : MonoBehaviour
{
    public static DamageTextManager Instance;

    [Header("Damage Text")]
    public GameObject damagePrefab;

    [Header("Damage Canvas")]
    public Canvas canvas;

    void Awake()
    {
        Instance = this;
    }

    //============== 데미지 텍스트 생성 ==============

    public void ShowDamage(
        int damage,
        Vector3 worldPos,
        bool critical = false)
    {
        if (canvas == null || damagePrefab == null)
            return;

        // 월드 좌표 -> 화면 좌표
        Vector3 screenPos =
            Camera.main.WorldToScreenPoint(worldPos);

        // 카메라 뒤에 있는 경우 생성하지 않음
        if (screenPos.z < 0)
            return;

        // 데미지 텍스트 생성
        GameObject obj = Instantiate(
            damagePrefab,
            canvas.transform
        );

        // 위치 설정
        obj.transform.position = screenPos;

        // 데미지 및 크리티컬 전달
        DamageText text = obj.GetComponent<DamageText>();

        if (text != null)
        {
            text.SetDamage(damage, critical);
        }
    }
}
