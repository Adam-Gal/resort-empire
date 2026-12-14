using UnityEngine;

// Scales a dialog down when it is taller than the space it is shown in, like a results panel that grows
// for extra rows on a short landscape screen. It is never scaled up.
[RequireComponent(typeof(RectTransform))]
public class FitInParent : MonoBehaviour
{
    //Space kept free above and below the dialog
    [SerializeField, Min(0f)] private float margin = 16f;

    private RectTransform rect;

    private void Awake() => rect = (RectTransform)transform;

    private void LateUpdate()
    {
        var parent = rect.parent as RectTransform;
        if (parent == null) return;

        // The dialog shrinks around its pivot, its center stays where it is.
        float half = parent.rect.height * .5f - margin;
        float center = rect.anchoredPosition.y + (.5f - rect.pivot.y) * rect.rect.height;
        float room = Mathf.Max(half - Mathf.Abs(center), 1f);
        float halfHeight = rect.rect.height * .5f;
        float scale = halfHeight > room ? room / halfHeight : 1f;
        if (!Mathf.Approximately(rect.localScale.x, scale)) rect.localScale = new Vector3(scale, scale, 1f);
    }
}
