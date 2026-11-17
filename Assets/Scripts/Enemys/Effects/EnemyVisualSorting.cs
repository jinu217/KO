using UnityEngine;
using UnityEngine.Rendering;

// Sort a whole enemy as one unit; keep authored limb and weapon layers inside it.
[DisallowMultipleComponent]
public sealed class EnemyVisualSorting : MonoBehaviour
{
    private SortingGroup group;
    private float footOffset;

    public static void Install(GameObject owner)
    {
        if (owner.GetComponent<EnemyVisualSorting>() == null)
            owner.AddComponent<EnemyVisualSorting>();
    }

    private void Awake()
    {
        group = GetComponent<SortingGroup>();
        if (group == null) group = gameObject.AddComponent<SortingGroup>();
        group.sortingLayerName = "Front";
        var body = GetComponent<Collider2D>();
        footOffset = body != null && body.enabled ? body.bounds.min.y - transform.position.y : 0f;
        UpdateOrder();
    }

    private void LateUpdate() => UpdateOrder();

    private void UpdateOrder()
    {
        if (group == null) return;
        // Lower feet appear in front. Reserve 999/1000 for player dust/player.
        // Use the cached foot offset so disabling a dying collider cannot reorder it.
        group.sortingOrder = Mathf.Clamp(Mathf.RoundToInt(-(transform.position.y + footOffset) * 10f), -900, 900);
    }
}
