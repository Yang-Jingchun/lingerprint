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

    [Header("Plate that answers to the mouse")]
    [Tooltip("On: the plate fits the word, and turns from the color of the globe to orange while the word is held.")]
    [SerializeField] private bool colorPlate = false;
    [SerializeField] private Color plateHover  = new Color(1f, 0.89f, 0.69f, 0.88f);
    [SerializeField] private Color plateHeld   = new Color(0.96f, 0.60f, 0.23f, 0.92f);
    [SerializeField] private Color labelHover  = new Color(1f, 0.93f, 0.79f, 0.85f);
    [SerializeField] private Color labelHeld   = new Color(1f, 0.78f, 0.49f, 0.92f);
    [SerializeField] private float plateFadeTime  = 0.14f;
    [SerializeField] private float plateColorTime = 0.22f;
    [Tooltip("Empty space around the word, in the units of the word image.")]
    [SerializeField] private Vector2 platePadding = new Vector2(1.7f, 0.95f);
    [Tooltip("One line for each word image: name, left end, right end. Measured from the letters you can see.")]
    [SerializeField] private TextAsset wordWidths;

    const float WordMiddle = -0.25f, WordHeight = 1.5f;   // same for all word images

    public bool  UsesPlate       => colorPlate;
    public float PlateHalfHeight { get; private set; }
    public Color LabelPlateColor => Color.Lerp(labelHover, labelHeld, held);

    private float shown, held, shownVelocity, heldVelocity;
    private Vector2 wordSpan;                               // left and right end of the word image
    private bool spanReady;
    private readonly System.Collections.Generic.Dictionary<Sprite, Vector2> spans = new();

    // ---------------------------------------------------------------------------------
    // Words that end in the same city are put above each other, so that all can be read.
    // ---------------------------------------------------------------------------------

    static readonly System.Collections.Generic.List<WordHover> all = new();
    static readonly System.Collections.Generic.List<System.Collections.Generic.List<WordHover>> groups = new();
    static int groupsFrame = -1;

    private Vector3 home;                 // where the word would be without the others
    private float   restWidth, lineHeight;
    private bool    homeReady;
    private float   shift, shiftVelocity;
    private bool    stacked, dimmed;
    private float   dim = 1f;
    private BoxCollider grab;
    private Collider    innerGrab;
    private Vector3     grabCenter, grabSize;
    private Quaternion  grabRotation;

    bool InUse => isDragging || (travelerMove != null && travelerMove.ChangingByItself);

    void OnEnable()  { all.Add(this); }
    void OnDisable() { all.Remove(this); homeReady = false; isHovered = false; }

    // All words that are not in use, split into groups. Two groups become one when they would
    // still touch after the words are put above each other.
    static void MakeGroups()
    {
        if (groupsFrame == Time.frameCount) return;
        groupsFrame = Time.frameCount;
        groups.Clear();
        foreach (var w in all)
            if (w.colorPlate && w.homeReady && !w.InUse) groups.Add(new System.Collections.Generic.List<WordHover> { w });

        for (int a = 0; a < groups.Count; a++)
            for (int b = a + 1; b < groups.Count; b++)
                if (Touch(groups[a], groups[b]))
                {
                    groups[a].AddRange(groups[b]);
                    groups.RemoveAt(b);
                    a = -1;                                 // look at all groups again
                    break;
                }
    }

    static bool Touch(System.Collections.Generic.List<WordHover> a, System.Collections.Generic.List<WordHover> b)
    {
        WordHover w = a[0];
        bool beside = false;
        foreach (var x in a)
            foreach (var y in b)
            {
                Vector3 d = y.home - x.home;
                if (Mathf.Abs(Vector3.Dot(d, w.wordSprite.right)) < (x.restWidth + y.restWidth) * 0.5f
                    && Mathf.Abs(Vector3.Dot(d, w.wordSprite.forward)) < w.lineHeight * 3f) beside = true;
            }
        return beside && Mathf.Abs(w.Middle(a) - w.Middle(b)) < (a.Count + b.Count) * 0.5f * w.lineHeight;
    }

    float Middle(System.Collections.Generic.List<WordHover> words)
    {
        float sum = 0f;
        foreach (var x in words) sum += Up(x);
        return sum / words.Count;
    }

    float Up(WordHover other) => Vector3.Dot(other.home - home, wordSprite.up);

    void Unstack(Vector3 middle)
    {
        if (travelerMove == null) return;

        float unit = wordSprite.lossyScale.y / Mathf.Max(wordSprite.localScale.y, 0.0001f) * minScale;
        float unitX = wordSprite.lossyScale.x / Mathf.Max(wordSprite.localScale.x, 0.0001f) * minScale;
        home       = middle - travelerMove.RestShift;
        restWidth  = (wordSpan.y - wordSpan.x) * unitX;
        lineHeight = WordHeight * 1.45f * unit;
        homeReady  = true;

        MakeGroups();
        var group = groups.Find(g => g.Contains(this));

        float target = 0f;
        bool  shared = group != null && group.Count > 1 && !InUse;
        dimmed = false;
        if (shared)
        {
            int below = 0;
            foreach (var other in group)
            {
                if (other == this) continue;
                float y = Up(other);
                if (y < -0.0005f || (y < 0.0005f && other.GetInstanceID() < GetInstanceID())) below++;
                if (other.isHovered && !isHovered) dimmed = true;
            }
            target = Middle(group) + (below - (group.Count - 1) * 0.5f) * lineHeight;
        }

        shift = Mathf.SmoothDamp(shift, target, ref shiftVelocity, 0.18f);
        travelerMove.RestShift = Mathf.Abs(shift) < 0.0002f ? Vector3.zero : wordSprite.up * shift;
        FitGrab(shared);
    }

    /// <summary>In a group, only the word itself can be grabbed, not the empty space around it.</summary>
    void FitGrab(bool on)
    {
        if (grab == null)
        {
            grab = travelerMove.GetComponent<BoxCollider>();
            if (grab == null) return;
            grabCenter   = grab.center;
            grabSize     = grab.size;
            grabRotation = travelerMove.transform.localRotation;
            foreach (var c in travelerMove.GetComponentsInChildren<Collider>(true)) if (c != grab) innerGrab = c;
        }
        if (on)
        {
            Transform t = travelerMove.transform;
            t.rotation  = wordSprite.rotation;
            Vector3 k   = t.lossyScale;
            grab.center = t.InverseTransformPoint(home + travelerMove.RestShift);
            grab.size   = new Vector3(restWidth * 1.12f / k.x, lineHeight / k.y, 0.02f / k.z);
        }
        else if (stacked)
        {
            travelerMove.transform.localRotation = grabRotation;
            grab.center = grabCenter;
            grab.size   = grabSize;
        }
        if (innerGrab != null && on != stacked) innerGrab.enabled = !on;
        stacked = on;
    }

    void LateUpdate()
    {
        if (!colorPlate || holderRenderer == null || wordSpriteRenderer == null || wordSprite == null) return;

        shown = Mathf.SmoothDamp(shown, IsActive   ? 1f : 0f, ref shownVelocity, plateFadeTime);
        held  = Mathf.SmoothDamp(held,  isDragging ? 1f : 0f, ref heldVelocity,  plateColorTime);

        // How wide is the word right now? It changes while one word turns into the next.
        Vector2 span = Span(wordSpriteRenderer.sprite);
        wordSpan  = spanReady ? Vector2.Lerp(wordSpan, span, 1f - Mathf.Exp(-14f * Time.deltaTime)) : span;
        spanReady = true;

        // Put the middle of the word exactly on its place on the map
        Vector3 scale = wordSprite.lossyScale;
        wordSprite.position -= wordSprite.right * ((wordSpan.x + wordSpan.y) * 0.5f * scale.x)
                             + wordSprite.up    * (WordMiddle * scale.y);

        Unstack(wordSprite.position + wordSprite.right * ((wordSpan.x + wordSpan.y) * 0.5f * scale.x)
                                    + wordSprite.up    * (WordMiddle * scale.y));

        float width  = (wordSpan.y - wordSpan.x + platePadding.x) * scale.x;
        float height = (WordHeight + platePadding.y) * scale.y;
        PlateHalfHeight = height * 0.5f;
        FitPlate(holderRenderer, width, height);
        holderRenderer.transform.position = wordSprite.position
                             + wordSprite.right * ((wordSpan.x + wordSpan.y) * 0.5f * scale.x)
                             + wordSprite.up    * (WordMiddle * scale.y)
                             + wordSprite.forward * 0.006f;

        Color c = Color.Lerp(plateHover, plateHeld, held);
        c.a *= shown;
        holderRenderer.color = c;
    }

    /// <summary>Give a plate a size in world units. The ends stay round at every size.</summary>
    public static void FitPlate(SpriteRenderer plate, float width, float height)
    {
        float full = plate.sprite.bounds.size.y;
        float k = height / full;
        Vector3 parent = plate.transform.parent.lossyScale;
        plate.drawMode = SpriteDrawMode.Sliced;
        plate.size = new Vector2(Mathf.Max(width / k, full), full);
        plate.transform.localScale = new Vector3(k / parent.x, k / parent.y, 1f);
    }

    private Vector2 Span(Sprite s)
    {
        if (s == null) return wordSpan;
        if (spans.TryGetValue(s, out var known)) return known;
        if (measured == null) ReadWidths();
        if (measured.TryGetValue(s.name, out var ends)) return spans[s] = ends;
        float min = float.MaxValue, max = float.MinValue;
        foreach (var v in s.vertices) { min = Mathf.Min(min, v.x); max = Mathf.Max(max, v.x); }
        return spans[s] = new Vector2(min, max);
    }

    private System.Collections.Generic.Dictionary<string, Vector2> measured;

    private void ReadWidths()
    {
        measured = new();
        if (wordWidths == null) return;
        var c = System.Globalization.CultureInfo.InvariantCulture;
        foreach (string line in wordWidths.text.Split('\n'))
        {
            string[] p = line.Trim().Split(' ');
            if (p.Length == 3) measured[p[0]] = new Vector2(float.Parse(p[1], c), float.Parse(p[2], c));
        }
    }

    /// <summary>True while the mouse is over the word, or the word is dragged or changes by itself.</summary>
    public bool IsActive => isHovered || InUse;

    /// <summary>How far the word stands from its real place, because of other words there.</summary>
    public Vector3 RestShift => travelerMove != null ? travelerMove.RestShift : Vector3.zero;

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
        bool active = IsActive;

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
                    float dist = travelerMove.DistanceToStop(nearest);
                    if (dist <= nearThreshold && !list[nearest].IsPassThrough)
                        destTarget = destinationScale;
                }
            }
            if (travelerMove != null && travelerMove.ChangingByItself) destTarget = destinationScale;   // stay big while the letters change
            currentDestScale = Mathf.Lerp(currentDestScale, destTarget, Time.deltaTime * destinationScaleSpeed);

            wordSprite.localScale = Vector3.one * (currentHoverScale * glowScale * currentDestScale);
        }

        // WordSprite color: blend toward white during glow
        if (wordSpriteRenderer != null)
        {
            Color ink = Color.Lerp(baseColor, Color.white, glowCurve * glowColorStrength);
            dim = Mathf.Lerp(dim, dimmed ? 0.12f : 1f, 1f - Mathf.Exp(-10f * Time.deltaTime));
            ink.a *= dim;
            wordSpriteRenderer.color = ink;
        }

        // Holder fade: hover alpha + subtle glow boost
        if (holderRenderer != null && !colorPlate)
        {
            Color c = holderRenderer.color;
            float hoverAlpha = active ? holderMaxAlpha : 0f;
            float targetAlpha = hoverAlpha + glowCurve * holderGlowAlphaBoost;
            c.a = Mathf.Lerp(c.a, targetAlpha, Time.deltaTime * fadeSpeed);
            holderRenderer.color = c;
        }
    }
}
