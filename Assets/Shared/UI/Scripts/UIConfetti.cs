using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// A burst of confetti and little stars for a celebration in the UI. Particle systems do not draw in an overlay
// canvas, so these are plain images moved in code: they shoot up and out from a point, then flutter down,
// spinning, and fade away. Runs on unscaled time, so it plays the same whatever the game speed.
// Put it on a full size RectTransform drawn above what it celebrates.
public class UIConfetti : MonoBehaviour
{
    //Drawn for the stars among the pieces, the rest are plain strips of paper
    [SerializeField] private Sprite starSprite;
    [SerializeField] private Color[] colors =
    {
        new Color(1f, .72f, .11f), new Color(.15f, .56f, .54f), new Color(1f, .48f, .35f),
        new Color(.45f, .78f, .95f), new Color(.98f, .45f, .62f)
    };

    [SerializeField, Min(1)] private int pieces = 120;

    //Share of the pieces drawn as stars
    [SerializeField, Range(0f, 1f)] private float starShare = .3f;

    [Header("Motion, in canvas units per second")]
    [SerializeField] private Vector2 launchSpeed = new Vector2(600f, 1500f);
    [SerializeField, Range(0f, 180f)] private float spreadDegrees = 85f;
    [SerializeField] private float gravity = 1300f;
    [SerializeField] private float drag = 1.6f;
    [SerializeField] private Vector2 lifetime = new Vector2(2.2f, 3.4f);
    [SerializeField] private Vector2 pieceSize = new Vector2(14f, 26f);

    private class Piece
    {
        public RectTransform rect;
        public Image image;
        public Vector2 velocity;
        public float spin;
        public float flutter;
        public float age;
        public float life;
        public Color color;
    }

    private readonly List<Piece> live = new List<Piece>();
    private readonly List<Piece> pool = new List<Piece>();
    private RectTransform area;

    private void Awake()
    {
        area = (RectTransform)transform;
    }

    // Bursts the confetti from the middle of the given rect, or from the middle of this area without one.
    public void Play(RectTransform from = null)
    {
        Vector2 origin = Vector2.zero;
        if (from != null)
            origin = area.InverseTransformPoint(from.TransformPoint(from.rect.center));

        for (int i = 0; i < pieces; i++) Launch(origin);
        enabled = true;
    }

    // Removes every piece right away.
    public void Clear()
    {
        foreach (Piece piece in live) Return(piece);
        live.Clear();
    }

    private void Launch(Vector2 origin)
    {
        Piece piece = Take();
        bool star = starSprite != null && Random.value < starShare;
        piece.image.sprite = star ? starSprite : null;
        float size = Random.Range(pieceSize.x, pieceSize.y);
        piece.rect.sizeDelta = star ? new Vector2(size * 1.4f, size * 1.4f) : new Vector2(size * .55f, size);
        piece.color = colors.Length > 0 ? colors[Random.Range(0, colors.Length)] : Color.white;
        piece.image.color = piece.color;

        // Upwards within the spread, a little off the centre so the burst is not a point.
        float angle = (90f + Random.Range(-spreadDegrees, spreadDegrees)) * Mathf.Deg2Rad;
        float speed = Random.Range(launchSpeed.x, launchSpeed.y);
        piece.velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
        piece.rect.anchoredPosition = origin + Random.insideUnitCircle * 20f;
        piece.rect.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        piece.spin = Random.Range(-540f, 540f);
        piece.flutter = Random.Range(0f, 10f);
        piece.age = 0f;
        piece.life = Random.Range(lifetime.x, lifetime.y);
        live.Add(piece);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        for (int i = live.Count - 1; i >= 0; i--)
        {
            Piece piece = live[i];
            piece.age += dt;
            if (piece.age >= piece.life)
            {
                Return(piece);
                live.RemoveAt(i);
                continue;
            }

            // Air slows the burst, gravity pulls it down, and paper sways side to side as it falls.
            piece.velocity *= Mathf.Exp(-drag * dt);
            piece.velocity.y -= gravity * dt;
            float sway = Mathf.Sin((piece.age + piece.flutter) * 7f) * 60f;
            piece.rect.anchoredPosition += (piece.velocity + new Vector2(sway, 0f)) * dt;
            piece.rect.localRotation *= Quaternion.Euler(0f, 0f, piece.spin * dt);

            // Paper strips seem to turn over: their width breathes. Everything fades out at the end of its life.
            float turn = piece.image.sprite == null ? Mathf.Abs(Mathf.Cos((piece.age + piece.flutter) * 9f)) : 1f;
            piece.rect.localScale = new Vector3(Mathf.Max(.15f, turn), 1f, 1f);
            Color color = piece.color;
            color.a *= Mathf.Clamp01((piece.life - piece.age) / .5f);
            piece.image.color = color;
        }

        if (live.Count == 0) enabled = false;
    }

    private Piece Take()
    {
        Piece piece;
        if (pool.Count > 0)
        {
            piece = pool[pool.Count - 1];
            pool.RemoveAt(pool.Count - 1);
            piece.rect.gameObject.SetActive(true);
            return piece;
        }

        var go = new GameObject("Confetti", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(transform, false);
        piece = new Piece { rect = (RectTransform)go.transform, image = go.GetComponent<Image>() };
        piece.image.raycastTarget = false;
        piece.image.preserveAspect = true;
        piece.rect.anchorMin = piece.rect.anchorMax = new Vector2(.5f, .5f);
        return piece;
    }

    private void Return(Piece piece)
    {
        piece.rect.gameObject.SetActive(false);
        pool.Add(piece);
    }
}
