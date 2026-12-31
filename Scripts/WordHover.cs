using UnityEngine;
using System.Collections;

public class WordHover : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform wordSprite;
    [SerializeField] private SpriteRenderer holderRenderer;
    [SerializeField] private SpriteRenderer wordSpriteRenderer;

    [Header("Scale")]
    public float minScale = 1f;
    public float maxScale = 1.2f;
    public float scaleSpeed = 8f;

    [Header("Destination Scale")]
    [SerializeField] private TravelerMove travelerMove;
    public float destinationScale = 1.3f;
    public float destinationScaleSpeed = 6f;
    [Range(0f, 0.5f)] public float nearThreshold = 0.15f;

    [Header("Holder Fade")]
    public float fadeSpeed = 8f;
    [Range(0f, 1f)] public float holderMaxAlpha = 0.5f;

    [Header("Glow")]
    public Color baseColor = new Color(0.35f, 0.28f, 0.2f);
    public float glowScaleMultiplier = 1.15f;
    public float glowDuration = 0.4f;
    [Range(0f, 1f)] public float glowColorStrength = 0.5f;
    [Range(0f, 0.5f)] public float holderGlowAlphaBoost = 0.1f;

    private bool isHovered;
    private bool isDragging;
    private float currentHoverScale;
    private float currentDestScale;
    private float glowScale = 1f;
    private float glowCurve = 0f;
    private Coroutine glowRoutine;

    // Wire to TravelerMove's UnityEvents in Inspector:
    //   onDragEvent    → OnDragStart
    //   onReleaseEvent → OnDragEnd
    // Wire to UnityEventInteractable's hover events:
    //   OnHoverEnterEvent → HoverEnter
    //   OnHoverExitEvent  → HoverExit

    public void HoverEnter()  => isHovered  = true;
    public void HoverExit()   => isHovered  = false;
    public void OnDragStart() => isDragging = true;
    public void OnDragEnd()   => isDragging = false;

    public void PlayGlow()
    {
        if (glowRoutine != null)
            StopCoroutine(glowRoutine);
        glowRoutine = StartCoroutine(GlowCoroutine());
    }

    private IEnumerator GlowCoroutine()
    {
        float elapsed = 0f;
        while (elapsed < glowDuration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / glowDuration;
            glowCurve = Mathf.Sin(t * Mathf.PI);
            glowScale = Mathf.Lerp(1f, glowScaleMultiplier, glowCurve);
            yield return null;
        }
        glowCurve = 0f;
        glowScale = 1f;
        glowRoutine = null;
    }

    void Start()
    {
        currentHoverScale = minScale;
        currentDestScale = 1f;

        if (wordSprite != null)
            wordSprite.localScale = Vector3.one * minScale;

        if (holderRenderer != null)
        {
            Color c = holderRenderer.color;
            c.a = 0f;
            holderRenderer.color = c;
        }

        if (wordSpriteRenderer != null)
            wordSpriteRenderer.color = baseColor;
    }

    void Update()
    {
        bool active = isHovered || isDragging;

        // Hover scale (smooth) × glow scale (coroutine-driven) × destination scale
        if (wordSprite != null)
        {
            float hoverTarget = active ? maxScale : minScale;
            currentHoverScale = Mathf.Lerp(currentHoverScale, hoverTarget, Time.deltaTime * scaleSpeed);

            // Destination scale: only when dragging and near a non-pass-through waypoint
            float destTarget = 1f;
            if (isDragging && travelerMove != null)
            {
                var list = travelerMove.waypointDataList;
                if (list != null && list.Count >= 2)
                {
                    float scaledProgress = travelerMove.progress * (list.Count - 1);
                    int nearest = Mathf.Clamp(Mathf.RoundToInt(scaledProgress), 0, list.Count - 1);
                    float dist = Mathf.Abs(scaledProgress - nearest);
                    if (dist <= nearThreshold && !list[nearest].IsPassThrough)
                        destTarget = destinationScale;
                }
            }
            currentDestScale = Mathf.Lerp(currentDestScale, destTarget, Time.deltaTime * destinationScaleSpeed);

            wordSprite.localScale = Vector3.one * (currentHoverScale * glowScale * currentDestScale);
        }

        // WordSprite color: blend toward white during glow
        if (wordSpriteRenderer != null)
        {
            wordSpriteRenderer.color = Color.Lerp(baseColor, Color.white, glowCurve * glowColorStrength);
        }

        // Holder fade: hover alpha + subtle glow boost
        if (holderRenderer != null)
        {
            Color c = holderRenderer.color;
            float hoverAlpha = active ? holderMaxAlpha : 0f;
            float targetAlpha = hoverAlpha + glowCurve * holderGlowAlphaBoost;
            c.a = Mathf.Lerp(c.a, targetAlpha, Time.deltaTime * fadeSpeed);
            holderRenderer.color = c;
        }
    }
}
