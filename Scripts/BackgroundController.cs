using UnityEngine;
using System.Collections;

public class BackgroundController : MonoBehaviour
{
    public enum State { Idle, Active }

    [Header("Frames")]
    public Sprite[] frames;

    [Header("Display")]
    public float spriteScale = 1f;
    public Color spriteColor = Color.white;

    [Header("References")]
    public SpriteRenderer spriteRenderer;
    public TravelerMove traveler;

    [Header("Position")]
    [SerializeField] private Transform globe;
    [SerializeField] private float distanceBehindGlobe = 5f;

    [Header("Fade")]
    [SerializeField] private float fadeDuration = 0.5f;

    public State CurrentState { get; private set; } = State.Idle;

    private float alpha = 0f;
    private Coroutine fadeCoroutine;

    void Start()
    {
        alpha = 0f;
        CurrentState = State.Idle;
        ApplyColor();
    }

    void Update()
    {
        UpdatePosition();
        UpdateFrame();
    }

    // --- Frame Selection ---

    private void UpdateFrame()
    {
        if (traveler == null || frames == null || frames.Length == 0) return;

        var list = traveler.waypointDataList;
        if (list == null || list.Count < 2) return;

        float totalSegments = list.Count - 1;
        float scaledProgress = traveler.progress * totalSegments;

        int segIndex = Mathf.FloorToInt(scaledProgress);
        segIndex = Mathf.Clamp(segIndex, 0, list.Count - 2);

        float localT = scaledProgress - segIndex;

        int startFrame = list[segIndex].backgroundFrameIndex;
        int endFrame = list[segIndex + 1].backgroundFrameIndex;

        int frame = Mathf.RoundToInt(Mathf.Lerp(startFrame, endFrame, localT));
        frame = Mathf.Clamp(frame, 0, frames.Length - 1);

        spriteRenderer.sprite = frames[frame];
        ApplyColor();
        spriteRenderer.transform.localScale = Vector3.one * spriteScale;
    }

    // --- Positioning ---

    private void UpdatePosition()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        // Lock to camera's forward so the background never shakes
        float camToGlobe = globe != null
            ? Vector3.Distance(cam.transform.position, globe.position)
            : 10f;
        float totalDist = camToGlobe + distanceBehindGlobe;

        transform.position = cam.transform.position + cam.transform.forward * totalDist;
        transform.rotation = cam.transform.rotation * Quaternion.Euler(0, 180, 0);
    }

    // --- Fade Visibility ---

    public void Activate()
    {
        if (CurrentState == State.Active) return;
        CurrentState = State.Active;
        FadeTo(1f);
    }

    public void Deactivate()
    {
        if (CurrentState == State.Idle) return;
        CurrentState = State.Idle;
        FadeTo(0f);
    }

    private void FadeTo(float targetAlpha)
    {
        if (fadeCoroutine != null)
            StopCoroutine(fadeCoroutine);
        fadeCoroutine = StartCoroutine(FadeCoroutine(targetAlpha));
    }

    private IEnumerator FadeCoroutine(float targetAlpha)
    {
        float startAlpha = alpha;
        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            alpha = Mathf.Lerp(startAlpha, targetAlpha, Mathf.Clamp01(elapsed / fadeDuration));
            yield return null;
        }

        alpha = targetAlpha;
        fadeCoroutine = null;
    }

    private void ApplyColor()
    {
        Color c = spriteColor;
        c.a = alpha;
        spriteRenderer.color = c;
    }
}
