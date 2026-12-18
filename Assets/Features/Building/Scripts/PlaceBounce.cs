using UnityEngine;

// The hop new art lands with: squashed flat, stretched up past its size, then settling. It scales about
// a point on the ground, so a building stays standing on its footprint.
public class PlaceBounce : MonoBehaviour
{
    private Vector3 baseScale;
    private Vector3 basePosition;
    private Vector3 anchor;
    private float amount;
    private float duration;
    private float time;

    // The art must stand where it rests when this is called. A second hop starts again from its resting size.
    public static void Play(Transform target, Vector3 groundAnchor, float amount, float duration)
    {
        if (target == null || duration <= 0f || amount <= 0f) return;
        PlaceBounce bounce = target.GetComponent<PlaceBounce>();
        if (bounce != null) target.localScale = bounce.baseScale;
        else bounce = target.gameObject.AddComponent<PlaceBounce>();

        bounce.baseScale = target.localScale;
        bounce.basePosition = target.position;
        bounce.anchor = groundAnchor;
        bounce.amount = amount;
        bounce.duration = duration;
        bounce.time = 0f;
        bounce.Apply(Height(0f, amount), Width(0f, amount));
    }

    // Height over the hop, t from 0 to 1: squashed first, then over its size, back to 1.
    public static float Height(float t, float amount)
    {
        t = Mathf.Clamp01(t);
        float fade = (1f - t) * (1f - t);
        return 1f - amount * Mathf.Cos(t * 3f * Mathf.PI) * fade;
    }

    // Width moves against the height, so the art keeps its volume.
    public static float Width(float t, float amount) => 1f - (Height(t, amount) - 1f) * .5f;

    private void Update()
    {
        time += Time.deltaTime;
        float t = time / duration;
        if (t >= 1f)
        {
            Apply(1f, 1f);
            Destroy(this);
            return;
        }
        Apply(Height(t, amount), Width(t, amount));
    }

    private void Apply(float height, float width)
    {
        transform.localScale = new Vector3(baseScale.x * width, baseScale.y * height, baseScale.z);
        Vector3 offset = basePosition - anchor;
        transform.position = anchor + new Vector3(offset.x * width, offset.y * height, offset.z);
    }
}
