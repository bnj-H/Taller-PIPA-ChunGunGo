using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Health))]
public sealed class WorldHealthBar : MonoBehaviour
{
    public enum IndicatorShape
    {
        Diamond,
        Circle
    }

    [Header("Indicador Visual")]
    [SerializeField] private IndicatorShape shape = IndicatorShape.Diamond;
    [SerializeField, Min(0.1f)] private float size = 0.42f;
    [SerializeField, Min(0f)] private float offsetAboveCharacter = 0.28f;
    [SerializeField, Min(0.001f)] private float canvasScale = 0.01f;

    [Header("Colores")]
    [SerializeField] private Color fullHealthColor = new Color(0.35f, 0.88f, 0.32f, 1f);
    [SerializeField] private Color lowHealthColor = new Color(0.96f, 0.20f, 0.16f, 1f);
    [SerializeField] private Color damageBgColor = new Color(0.85f, 0.16f, 0.12f, 0.95f);
    [SerializeField] private Color borderColor = new Color(0.06f, 0.08f, 0.10f, 0.95f);
    [SerializeField] private Color playerColor = new Color(0.18f, 0.88f, 0.73f, 1f);

    private Health health;
    private Camera targetCamera;
    private Canvas worldCanvas;
    private RectTransform canvasRect;
    private RectTransform containerRect;
    private Image damageBgImage;
    private Image fillImage;
    private Image borderImage;
    private float verticalPosition;
    private bool isPlayer;
    private float punchScale = 1f;

    private static Sprite diamondFillSprite;
    private static Sprite diamondBorderSprite;
    private static Sprite circleFillSprite;
    private static Sprite circleBorderSprite;

    private void Awake()
    {
        health = GetComponent<Health>();
        targetCamera = Camera.main;
        isPlayer = CompareTag("Player");

        LoadSprites();
        CreateIndicator();
        verticalPosition = FindCharacterTop() + offsetAboveCharacter;
        canvasRect.localPosition = new Vector3(0f, verticalPosition, 0f);
        UpdateFill(true);
    }

    private void OnEnable()
    {
        if (health != null)
            health.HealthChanged += OnHealthChanged;
    }

    private void OnDisable()
    {
        if (health != null)
            health.HealthChanged -= OnHealthChanged;
    }

    private void OnHealthChanged(Health h)
    {
        punchScale = 1.25f;
        UpdateFill(false);
    }

    private static void LoadSprites()
    {
        if (diamondFillSprite == null)
            diamondFillSprite = Resources.Load<Sprite>("UI/Diamond_Fill");
        if (diamondBorderSprite == null)
            diamondBorderSprite = Resources.Load<Sprite>("UI/Diamond_Border");
        if (circleFillSprite == null)
            circleFillSprite = Resources.Load<Sprite>("UI/Circle_Fill");
        if (circleBorderSprite == null)
            circleBorderSprite = Resources.Load<Sprite>("UI/Circle_Border");

#if UNITY_EDITOR
        if (diamondFillSprite == null)
            diamondFillSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/UI/Diamond_Fill.png");
        if (diamondBorderSprite == null)
            diamondBorderSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/UI/Diamond_Border.png");
        if (circleFillSprite == null)
            circleFillSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/UI/Circle_Fill.png");
        if (circleBorderSprite == null)
            circleBorderSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/UI/Circle_Border.png");
#endif
    }

    private void CreateIndicator()
    {
        // El nombre debe mantenerse como 'World Health Bar' para compatibilidad con EnemyAnimationDriver
        GameObject bar = new GameObject("World Health Bar", typeof(RectTransform), typeof(Canvas));
        bar.layer = LayerMask.NameToLayer("UI");
        bar.transform.SetParent(transform, false);

        worldCanvas = bar.GetComponent<Canvas>();
        worldCanvas.renderMode = RenderMode.WorldSpace;
        worldCanvas.worldCamera = targetCamera;
        worldCanvas.overrideSorting = true;
        worldCanvas.sortingOrder = 20;

        canvasRect = bar.GetComponent<RectTransform>();
        float safeScale = Mathf.Max(0.001f, canvasScale);
        float pixelSize = size / safeScale;
        canvasRect.sizeDelta = new Vector2(pixelSize, pixelSize);
        canvasRect.localScale = Vector3.one * safeScale;

        // Contenedor para aplicar animación de escala al recibir impacto
        GameObject container = new GameObject("IndicatorContainer", typeof(RectTransform));
        container.layer = bar.layer;
        container.transform.SetParent(bar.transform, false);
        containerRect = container.GetComponent<RectTransform>();
        Stretch(containerRect, 0f);

        Sprite fillSprite = (shape == IndicatorShape.Diamond) ? diamondFillSprite : circleFillSprite;
        Sprite borderSprite = (shape == IndicatorShape.Diamond) ? diamondBorderSprite : circleBorderSprite;

        // 1. Daño aplicado (fondo rojo que se revela al perder vida)
        damageBgImage = CreateImage("DamageBackground", containerRect);
        Stretch(damageBgImage.rectTransform, 0f);
        if (fillSprite != null) damageBgImage.sprite = fillSprite;
        damageBgImage.color = damageBgColor;

        // 2. Vida restante (relleno vertical/radial que disminuye según la vida actual)
        fillImage = CreateImage("HealthFill", containerRect);
        Stretch(fillImage.rectTransform, 0f);
        if (fillSprite != null) fillImage.sprite = fillSprite;
        fillImage.type = Image.Type.Filled;
        if (shape == IndicatorShape.Diamond)
        {
            fillImage.fillMethod = Image.FillMethod.Vertical;
            fillImage.fillOrigin = (int)Image.OriginVertical.Bottom;
        }
        else
        {
            fillImage.fillMethod = Image.FillMethod.Radial360;
            fillImage.fillOrigin = (int)Image.Origin360.Top;
            fillImage.fillClockwise = true;
        }

        // 3. Borde exterior (marco nítido de alto contraste)
        borderImage = CreateImage("Border", containerRect);
        Stretch(borderImage.rectTransform, 0f);
        if (borderSprite != null) borderImage.sprite = borderSprite;
        borderImage.color = borderColor;
    }

    private static Image CreateImage(string objectName, Transform parent)
    {
        GameObject imageObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        imageObject.layer = parent.gameObject.layer;
        imageObject.transform.SetParent(parent, false);
        Image image = imageObject.GetComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    private static void Stretch(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
        rect.localScale = Vector3.one;
    }

    private void LateUpdate()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
            if (worldCanvas != null)
                worldCanvas.worldCamera = targetCamera;
        }

        if (targetCamera != null && canvasRect != null)
        {
            Vector3 towardCamera = targetCamera.transform.position - canvasRect.position;
            if (towardCamera.sqrMagnitude > 0.001f)
                canvasRect.rotation = targetCamera.transform.rotation;
        }

        if (punchScale > 1f && containerRect != null)
        {
            punchScale = Mathf.MoveTowards(punchScale, 1f, Time.deltaTime * 3.5f);
            containerRect.localScale = Vector3.one * punchScale;
        }

        UpdateFill(false);
    }

    private void UpdateFill(bool force)
    {
        if (health == null || fillImage == null) return;

        float ratio = health.Max > 0f ? Mathf.Clamp01(health.Current / health.Max) : 0f;
        fillImage.fillAmount = ratio;
        fillImage.color = isPlayer ? playerColor : Color.Lerp(lowHealthColor, fullHealthColor, ratio);
    }

    private float FindCharacterTop()
    {
        float top = 0f;
        bool foundBounds = false;

        foreach (Collider col in GetComponentsInChildren<Collider>())
        {
            if (!col.enabled || col.isTrigger) continue;
            float colTop = 0f;
            if (col is BoxCollider box)
                colTop = box.center.y + box.size.y * 0.5f;
            else if (col is CapsuleCollider cap)
                colTop = cap.center.y + cap.height * 0.5f;
            else if (col is SphereCollider sphere)
                colTop = sphere.center.y + sphere.radius;
            else
                colTop = transform.InverseTransformPoint(col.bounds.max).y;

            if (col.transform != transform)
            {
                Vector3 worldColTop = col.transform.TransformPoint(new Vector3(0f, colTop, 0f));
                colTop = transform.InverseTransformPoint(worldColTop).y;
            }

            top = Mathf.Max(top, colTop);
            foundBounds = true;
        }

        foreach (Renderer characterRenderer in GetComponentsInChildren<Renderer>())
        {
            if (!characterRenderer.enabled || characterRenderer.gameObject.layer == LayerMask.NameToLayer("UI")) continue;
            top = Mathf.Max(top, transform.InverseTransformPoint(characterRenderer.bounds.max).y);
            foundBounds = true;
        }

        return foundBounds ? top : 1.5f;
    }
}
