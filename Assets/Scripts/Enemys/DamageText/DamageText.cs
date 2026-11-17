
using TMPro;
using UnityEngine;

//============== 데미지 텍스트 표시 ==============
// - 데미지 수치 표시
// - 일반 / 크리티컬 색상 구분
// - 랜덤 위치에서 생성
// - 위로 이동
// - 생성 시 확대 후 원래 크기로 복귀
// - 시간에 따라 투명해진 후 자동 삭제

public class DamageText : MonoBehaviour
{
    public TMP_Text damageText;

    [Header("Movement")]
    [SerializeField] float moveSpeed = 1.5f;

    [Header("Lifetime")]
    [SerializeField] float lifeTime = 1f;

    [Header("Scale")]
    [SerializeField] float startScale = 1.3f;
    [SerializeField] float scaleSpeed = 10f;

    //============== Damage Color ==============

    [Header("Damage Color")]
    [SerializeField] Color normalDamageColor = Color.white;
    [SerializeField] Color criticalDamageColor =
        new Color(1f, 0.7f, 0.28f);

    //============== Damage Size ==============

    [Header("Damage Font Size")]
    [SerializeField] float normalFontSize = 40f;
    [SerializeField] float criticalFontSize = 60f;

    Color color;

    //============== 데미지 설정 ==============

    public void SetDamage(int damage, bool critical = false)
    {
        damageText.text = damage.ToString();

        // 크리티컬 여부에 따른 색상 / 크기
        if (critical)
        {
            color = criticalDamageColor;
            damageText.fontSize = criticalFontSize;
        }
        else
        {
            color = normalDamageColor;
            damageText.fontSize = normalFontSize;
        }

        damageText.color = color;

        // 랜덤 위치
        transform.position += new Vector3(
            Random.Range(-20f, 20f),
            Random.Range(-5f, 10f),
            0f
        );

        // 생성 시 확대
        transform.localScale = Vector3.one * startScale;
    }

    //============== Update ==============

    void Update()
    {
        // 위로 이동
        transform.position +=
            Vector3.up * moveSpeed * Time.deltaTime;

        // 크기 복귀
        transform.localScale = Vector3.Lerp(
            transform.localScale,
            Vector3.one,
            scaleSpeed * Time.deltaTime
        );

        // 투명도 감소
        color.a -= Time.deltaTime / lifeTime;
        damageText.color = color;

        // 자동 삭제
        if (color.a <= 0f)
        {
            Destroy(gameObject);
        }
    }
}
