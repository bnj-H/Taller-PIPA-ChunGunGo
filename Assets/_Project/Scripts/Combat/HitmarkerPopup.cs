using System.Collections.Generic;
using UnityEngine;

public sealed class HitmarkerPopup : MonoBehaviour
{
    private static readonly Stack<HitmarkerPopup> Pool = new Stack<HitmarkerPopup>();
    private const int PoolLimit = 32;
    private const float Lifetime = 0.28f;
    private static Sprite sharedSprite;

    private SpriteRenderer spriteRenderer;
    private float elapsed;
    private Vector3 startPosition;
    private Camera targetCamera;
    private bool lethal;
    private float baseScale;

    public static void Show(Transform target, bool isLethal)
    {
        if (target == null) return;

        HitmarkerPopup popup = null;
        while (Pool.Count > 0 && popup == null)
            popup = Pool.Pop();

        if (popup == null)
        {
            GameObject go = new GameObject("HitmarkerPopup");
            popup = go.AddComponent<HitmarkerPopup>();
        }

        popup.Prepare(target, isLethal);
    }

    private void Awake()
    {
        spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
        if (sharedSprite == null)
            sharedSprite = Resources.Load<Sprite>("UI/Hitmarker");
#if UNITY_EDITOR
        if (sharedSprite == null)
            sharedSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/UI/Hitmarker.png");
#endif
        if (sharedSprite == null)
            sharedSprite = CreateFallbackSprite();

        spriteRenderer.sprite = sharedSprite;
        spriteRenderer.sortingOrder = 150;
        gameObject.SetActive(false);
    }

    private void Prepare(Transform target, bool isLethal)
    {
        lethal = isLethal;
        elapsed = 0f;
        targetCamera = Camera.main;

        Collider col = target.GetComponentInChildren<Collider>();
        Vector3 center = col != null ? col.bounds.center : target.position + Vector3.up * 1f;
        Vector3 jitter = new Vector3(Random.Range(-0.06f, 0.06f), Random.Range(-0.04f, 0.04f), Random.Range(-0.06f, 0.06f));
        startPosition = center + jitter;
        transform.position = startPosition;

        baseScale = lethal ? 0.72f : 0.52f;
        transform.localScale = Vector3.one * (baseScale * 1.35f);

        Color color = lethal ? new Color(1f, 0.20f, 0.12f, 1f) : new Color(1f, 0.95f, 0.82f, 1f);
        spriteRenderer.color = color;

        if (targetCamera != null)
            transform.rotation = targetCamera.transform.rotation;

        gameObject.SetActive(true);
    }

    private void LateUpdate()
    {
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / Lifetime);

        float pop = t < 0.22f ? Mathf.Lerp(1.35f, 1.0f, t / 0.22f) : 1.0f;
        transform.localScale = Vector3.one * (baseScale * pop);

        if (targetCamera == null) targetCamera = Camera.main;
        if (targetCamera != null)
            transform.rotation = targetCamera.transform.rotation;

        Color color = lethal ? new Color(1f, 0.20f, 0.12f, 1f) : new Color(1f, 0.95f, 0.82f, 1f);
        float alpha = t < 0.55f ? 1f : Mathf.SmoothStep(1f, 0f, (t - 0.55f) / 0.45f);
        color.a = alpha;
        spriteRenderer.color = color;

        if (elapsed >= Lifetime) Recycle();
    }

    private void Recycle()
    {
        gameObject.SetActive(false);
        if (Pool.Count < PoolLimit) Pool.Push(this);
        else Destroy(gameObject);
    }

    private static Sprite CreateFallbackSprite()
    {
        int s = 64;
        Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        Color[] cols = new Color[s * s];
        for (int i = 0; i < cols.Length; i++) cols[i] = Color.clear;
        for (int i = 8; i < s - 8; i++)
        {
            if (Mathf.Abs(i - s / 2) > 4)
            {
                cols[i * s + i] = Color.white;
                cols[i * s + (s - 1 - i)] = Color.white;
            }
        }
        tex.SetPixels(cols);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
    }
}
