using UnityEngine;

// Keeps a panel at the top of the screen between what stands left and right of it. On a wide screen it stays
// as laid out, on a narrow one it first moves aside and then gets narrower. Needs a centered horizontal anchor.
[RequireComponent(typeof(RectTransform))]
public class FitBetween : MonoBehaviour
{
    //Room kept free from each edge of the parent, for what stands there
    [SerializeField, Min(0f)] private float leftReserve = 365f;
    [SerializeField, Min(0f)] private float rightReserve = 505f;

    private RectTransform rect;
    private float width;
    private float x;

    private void Awake()
    {
        rect = (RectTransform)transform;
        width = rect.sizeDelta.x;
        x = rect.anchoredPosition.x;
    }

    private void OnEnable() => Fit();

    private void LateUpdate() => Fit();

    private void Fit()
    {
        var parent = rect.parent as RectTransform;
        if (parent == null) return;

        Vector2 fitted = Fit(parent.rect.width, leftReserve, rightReserve, width, x);
        if (!Mathf.Approximately(rect.sizeDelta.x, fitted.x)) rect.sizeDelta = new Vector2(fitted.x, rect.sizeDelta.y);
        if (!Mathf.Approximately(rect.anchoredPosition.x, fitted.y)) rect.anchoredPosition = new Vector2(fitted.y, rect.anchoredPosition.y);
    }

    // Width and position from the parent's center, for a panel this wide that would like to stand at x.
    public static Vector2 Fit(float parentWidth, float left, float right, float width, float x)
    {
        float fitted = Mathf.Min(width, Mathf.Max(0f, parentWidth - left - right));
        float min = -parentWidth * .5f + left + fitted * .5f;
        float max = parentWidth * .5f - right - fitted * .5f;
        return new Vector2(fitted, Mathf.Clamp(x, min, Mathf.Max(min, max)));
    }
}
