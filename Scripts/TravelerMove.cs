using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using System.Collections;
using System.Collections.Generic;

public class TravelerMove : Interactable
{
    public UnityEvent onClickEvent;
    public UnityEvent onDragEvent;
    public UnityEvent onHoldEvent;
    public UnityEvent onReleaseEvent;

    [Header("Waypoint Data")]
    public List<WaypointData> waypointDataList;

    public float progress = 0f;
    float interpolatedProgress = 0f;        // 0 → 1
    private float smoothVelocity = 0f;

    [Header("Height")]
    public Transform globeCenter;
    public float globeRadius = 2.04f;
    public float heightFromSurface = 0.05f;

    [Header("Movement Settings")]
    public float dragSensitivity = 0.015f;
    public float smoothSpeed = 0.1f;
    [Tooltip("Speed on a long smooth curve. 1 = the same speed over the globe as everywhere else.")]
    public float curveDragSpeed = 0.5f;
    [Tooltip("Speed between two stops that are very close together. Lower = more dragging, so each word gets its time.")]
    public float shortHopDragSpeed = 0.45f;
    [Tooltip("On: one steady drag goes through the whole route, also where the route turns.")]
    public bool steadyDrag = false;
    [Tooltip("How far to drag from one stop to the next, as a part of the screen height.")]
    public float dragPerStop = 0.09f, dragPerPassThrough = 0.04f, dragPerCurve = 0.22f;
    [Tooltip("Seconds the word waits at each stop, so one fast drag cannot jump past it. 0 = no wait.")]
    public float waitAtStop = 0.65f;
    [Tooltip("The shortest time from one stop to the next, in seconds. A faster hand does not make the word faster.")]
    public float fastestHop = 0.3f;

    [Header("Change in the same place")]
    [Tooltip("Seconds for one word to turn into the next, at a stop marked 'Changes By Itself'.")]
    public float changeTime = 1.5f;
    [Tooltip("Seconds of silence between the sound of the old word and the change.")]
    public float pauseAfterSound = 0.2f;
    [Tooltip("Seconds to look at the new word before the camera moves away.")]
    public float lookTime = 0.9f;
    [Tooltip("Seconds to go back to the first word.")]
    public float backTime = 0.5f;

    public bool invertX = false;
    public bool invertY = false;

    public CameraManager cameraManager;
    public Transform target;

    void Start()
    {
        // Must be ClickAndDrag for the manager to call OnDrag()
        interactionType = InteractionType.ClickAndDrag;

        if (GetComponent<Rigidbody>() == null)
        {
            Debug.LogWarning("TravelerMove: This script requires a Rigidbody (set to Kinematic) to work with the Interaction Kit drag system.");
        }
    }

    void Update()
    {
        UpdatePosition();
    }

    void UpdatePosition()
    {
        progress = Mathf.SmoothDamp(progress, interpolatedProgress, ref smoothVelocity, smoothSpeed);

        if (waypointDataList == null || waypointDataList.Count < 2) return;

        float totalSegments = waypointDataList.Count - 1;
        float scaledProgress = progress * totalSegments;

        int index = Mathf.FloorToInt(scaledProgress);
        index = Mathf.Clamp(index, 0, waypointDataList.Count - 2);

        float t = scaledProgress - index;

        Vector3 pos = PathPoint(index, t) + RestShift;

        // Snap to constant height above the globe surface, ignoring waypoint distance
        if (globeCenter != null)
        {
            Vector3 dir = (pos - globeCenter.position).normalized;
            pos = globeCenter.position + dir * (globeRadius + heightFromSurface);
        }

        // Snap position every frame to override the Interaction Kit's direct movement
        transform.position = pos;

        // If there's a Rigidbody, keep it synced to prevent physics fighting
        if (rb != null)
        {
            rb.position = pos;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
    }

    public override void OnClick()
    {
        if (onClickEvent != null) onClickEvent.Invoke();
    }

    public override void OnDrag()
    {
        if (onDragEvent != null) onDragEvent.Invoke();

        if (Mouse.current == null) return;
        Vector2 at = Mouse.current.position.ReadValue();
        if (!held) { held = true; pressMoved = backMoved = 0f; handAt = at; waitUntil = 0f; }
        releaseWaiting = false;

        // Measure the hand by its place on the screen, as a part of the screen height. The mouse
        // delta counts half as much on a high resolution screen, so there the word felt heavy.
        Vector2 mouseDelta = steadyDrag ? (at - handAt) * (ScreenUnits / Screen.height) : Mouse.current.delta.ReadValue();
        handAt = at;
        if (mouseDelta.sqrMagnitude < 0.0001f) return;
        pressMoved += mouseDelta.magnitude;
        backMoved  += mouseDelta.magnitude;

        Camera cam = Camera.main;
        if (cam == null) return;

        if (steadyDrag)
        {
            if (change == null) SteadyDrag(mouseDelta, cam);
            if (cameraManager != null && cameraManager.starterCam != null)
                cameraManager.starterCam.EnableOrbit = false;
            return;
        }

        // Convert 2D mouse delta into a world-space direction using camera axes
        Vector3 mouseWorldDir = (cam.transform.right   * mouseDelta.x
                               + cam.transform.up      * mouseDelta.y).normalized;

        // Move along the current path segment, projected onto the mouse direction
        int   last   = waypointDataList.Count - 1;
        float s      = interpolatedProgress * last;
        int   seg    = Mathf.Clamp(Mathf.FloorToInt(s), 0, last - 1);
        int   corner = Mathf.RoundToInt(s);
        float amount = mouseDelta.magnitude * dragSensitivity * last;
        float move;

        if (IsSharpTurn(corner) && Mathf.Abs(s - corner) < CornerWindow * SegmentScale(seg))
        {
            // At a sharp turn (Canton), one drag direction can mean "back" and "on" at the
            // same time. Keep going the way the word was already travelling.
            float into = Vector3.Dot(mouseWorldDir, DragDir(corner - 1, 1f));   // + toward the turn, - back
            float away = Vector3.Dot(mouseWorldDir, DragDir(corner, 0f));       // + on after the turn, - back to it
            bool  useAway;

            if (s < corner - 0.001f)            // not at the turn yet
                useAway = !(into > 0f || away <= 0f || travelDir < 0);
            else if (s > corner + 0.001f)       // already past the turn
                useAway = away > 0f || into >= 0f || travelDir > 0;
            else
                useAway = away > 0f && (into >= 0f || travelDir > 0);

            move = useAway ? away : into;
            if (!useAway && Mathf.Abs(s - corner) <= 0.001f) move = Mathf.Min(move, 0f);
            seg = useAway ? corner : corner - 1;
        }
        else
        {
            move = Vector3.Dot(mouseWorldDir, DragDir(seg, s - seg));
            if (Mathf.Abs(move) > 0.05f) travelDir = move > 0f ? 1 : -1;
        }

        // Stop at a sharp turn instead of jumping past it on a fast drag
        float next = s + move * amount * SegmentScale(seg) * (IsCurve(seg) ? curveDragSpeed : IsShortHop(seg) ? shortHopDragSpeed : 1f);
        for (int k = 1; k < last; k++)
            if (IsSharpTurn(k) && ((s < k - 0.001f && next > k) || (s > k + 0.001f && next < k))) { next = k; break; }

        interpolatedProgress = next / last;

        interpolatedProgress  = Mathf.Clamp01(interpolatedProgress);

//interpolate progress overtime;
        //
        //Mathf.SmoothDamp

        // Debug visualization
        Debug.DrawRay(transform.position, mouseWorldDir, Color.cyan,   0.1f);
        Debug.DrawRay(transform.position, PathDir(seg, Mathf.Clamp01(s - seg)), Color.yellow, 0.1f);

        // Disable orbit on the globe camera so it doesn't fight with drag input
        if (cameraManager != null && cameraManager.starterCam != null)
            cameraManager.starterCam.EnableOrbit = false;
    }

    // ---------------------------------------------------------------------------------
    // Steady drag. The word keeps going forward (or back) for as long as the hand moves, also
    // when the hand or the route bends. Only a clear turn back of the hand can change the way.
    // ---------------------------------------------------------------------------------

    bool    dragging;
    Vector2 hand;       // the way the hand has been moving
    Vector2 pressed;    // the way of the hand at the start of this drag
    Vector2 chosen;     // the way of the hand when the word last chose on or back
    Vector2 recent;     // the last few pixels of the hand
    float   against;    // how far the hand has clearly moved against the way of the word
    float   opposite;   // how far the hand has moved straight against the route

    void SteadyDrag(Vector2 delta, Camera cam)
    {
        int   last  = waypointDataList.Count - 1;
        float s     = interpolatedProgress * last;
        float moved = delta.magnitude;
        recent = recent * Mathf.Exp(-moved / 25f) + delta;
        Vector2 now = recent.normalized;

        // The word has just arrived at a stop. Show it and play its sound before it can go on.
        if (Time.time < waitUntil) { against = opposite = 0f; return; }

        if (!dragging)
        {
            if (recent.magnitude < 3f) return;              // too little to know the direction
            dragging  = true;
            hand      = chosen = pressed = now;
            against   = opposite = 0f;
            travelDir = 1;
            travelDir = ChooseWay(now, s, cam, 0.25f, true);
        }
        else if (Vector2.Dot(now, hand) < -0.5f && recent.magnitude > 8f)
        {
            hand      = chosen = now;                       // the hand has turned back
            against   = 0f;
            travelDir = ChooseWay(now, s, cam, 0.25f * travelDir);
        }
        else
        {
            hand = Vector2.Lerp(hand, now, Mathf.Clamp01(moved / 60f)).normalized;

            // A hand that follows the route turns with it. Compare the next move with this one.
            int here = Mathf.Clamp(Mathf.FloorToInt(s), 0, last - 1);
            float along = Vector2.Dot(now, OnScreen(DragDir(here, Mathf.Clamp01(s - here)), cam)) * travelDir;
            if (along > 0.5f) chosen = now;
            opposite = along < -0.7f ? opposite + moved : 0f;

            // A hand can also turn back slowly. Then the word follows after a short way.
            against = Vector2.Dot(now, chosen) < 0f && ChooseWay(now, s, cam, 0.7f * travelDir) != travelDir ? against + moved : 0f;
            // One straight drag from the first place to the last can go against a bend for a while. Wait longer then.
            float enough = dragPerStop * ScreenUnits * (Vector2.Dot(now, pressed) > 0.7f ? 2f : 1f);
            if (against > 30f || opposite > enough) { travelDir = -travelDir; chosen = now; against = opposite = 0f; }
        }

        int seg = travelDir > 0 ? Mathf.Clamp(Mathf.FloorToInt(s + 0.0005f), 0, last - 1)
                                : Mathf.Clamp(Mathf.CeilToInt(s - 0.0005f) - 1, 0, last - 1);

        // Parts where the word changes in the same place are not dragged. They play by themselves.
        if (travelDir > 0 && s >= last - 0.0005f) return;
        if (IsSelfPart(seg))
        {
            if (travelDir > 0) StartChange(seg, false);
            else if (backMoved > 12f) GoBack(FirstOfGroup(seg), false);
            return;
        }

        float fit   = Vector2.Dot(delta / moved, OnScreen(DragDir(seg, Mathf.Clamp01(s - seg)), cam)) * travelDir;
        float speed = Mathf.Lerp(0.85f, 1f, Mathf.Clamp01(fit));

        // A very fast hand does not throw the word over the globe
        float most = fastestHop > 0f ? dragPerStop * ScreenUnits * Time.deltaTime / fastestHop : moved;
        float next = s + travelDir * Mathf.Min(moved, most) * speed / DragLength(seg);
        float edge = travelDir > 0 ? seg + 1 : seg;         // go on at the speed of the next part
        if ((next - edge) * travelDir > 0f) next = edge + travelDir * Mathf.Min(Mathf.Abs(next - edge), 0.1f);
        if (travelDir > 0 && IsSelfPart(seg + 1) && next > seg + 1f - 0.15f * SegmentScale(seg))
        {
            StartChange(seg + 1, false);
            return;
        }
        int arrive = travelDir > 0 ? seg + 1 : seg;
        if (waitAtStop > 0f && !waypointDataList[arrive].IsPassThrough && (next - arrive) * travelDir >= 0f)
        {
            next = arrive;
            waitUntil = Time.time + waitAtStop;
        }
        interpolatedProgress = Mathf.Clamp01(next / last);
    }

    float waitUntil;    // the word stays at the stop until this time

    // ---------------------------------------------------------------------------------
    // Change in the same place. Coffee was first "Chaoua" and then "Coffee" in London, so there
    // is no way to drag. The word stays, its sound plays, the letters and the year change by
    // themselves, and the new sound plays. A click on the word shows the change again.
    // ---------------------------------------------------------------------------------

    Coroutine change;           // runs while the word changes by itself
    bool  held;                 // the mouse button is down on the word
    bool  releaseWaiting;       // the hand let go during a change; the release is done at the end
    const float ScreenUnits = 860f;     // the screen height, in the units used for dragging
    Vector2 handAt;             // place of the mouse in the last frame
    float pressMoved;           // pixels moved since the mouse button went down
    float backMoved;            // the same, but counted again after each change
    TravelerWordController speaker;

    /// <summary>True from the arrival at the first word until the last word has been heard.</summary>
    public bool ChangingByItself => change != null;

    /// <summary>Moves the word a little to the side of its place, so that words in one city do not cover each other.</summary>
    public Vector3 RestShift { get; set; }

    /// <summary>True while the word goes back to the first word.</summary>
    public bool GoingBack { get; private set; }

    /// <summary>True when part i (from stop i to stop i + 1) plays by itself.</summary>
    public bool IsSelfPart(int i)
    {
        return steadyDrag && i >= 0 && i < waypointDataList.Count - 1 && waypointDataList[i + 1].changesByItself;
    }

    int FirstOfGroup(int i)
    {
        while (IsSelfPart(i - 1)) i--;
        return i;
    }

    void StartChange(int from, bool sayFirst)
    {
        if (change != null) StopCoroutine(change);
        change = StartCoroutine(Change(from, sayFirst));
    }

    void GoBack(int from, bool thenChange)
    {
        if (change != null) StopCoroutine(change);
        change = StartCoroutine(Back(from, thenChange));
    }

    IEnumerator Change(int from, bool sayFirst)
    {
        int last = waypointDataList.Count - 1;
        travelDir = 1;
        interpolatedProgress = from / (float)last;
        for (float w = 0f; w < 1.5f && Mathf.Abs(progress * last - from) > 0.01f; w += Time.deltaTime) yield return null;
        PutAt(from);

        if (speaker == null) speaker = GetComponent<TravelerWordController>();
        if (speaker != null && sayFirst) speaker.Say(from);
        yield return null;                                  // the sound script sees the arrival
        if (speaker != null && !speaker.HasSaid(from)) speaker.Say(from);

        for (int i = from; IsSelfPart(i); i++)
        {
            yield return Silence();
            for (float w = 0f; w < pauseAfterSound; w += Time.deltaTime) yield return null;
            for (float w = 0f; w < changeTime; w += Time.deltaTime)
            {
                PutAt(i + Mathf.SmoothStep(0f, 1f, w / changeTime));
                yield return null;
            }
            PutAt(i + 1);
        }
        yield return End();
    }

    IEnumerator Back(int from, bool thenChange)
    {
        int   last  = waypointDataList.Count - 1;
        float start = progress * last;
        GoingBack = true;
        for (float w = 0f; w < backTime; w += Time.deltaTime)
        {
            PutAt(Mathf.Lerp(start, from, Mathf.SmoothStep(0f, 1f, w / backTime)));
            yield return null;
        }
        PutAt(from);
        GoingBack = false;

        if (thenChange) { yield return Change(from, true); yield break; }

        if (speaker == null) speaker = GetComponent<TravelerWordController>();
        if (speaker != null) speaker.Say(from);
        travelDir = -1;
        if (!held) yield return End();
        else Stop();
    }

    /// <summary>Wait until the sound has been played.</summary>
    IEnumerator Silence()
    {
        for (float w = 0f; w < 4f && (w < 0.25f || (speaker != null && !speaker.IsQuiet)); w += Time.deltaTime) yield return null;
    }

    IEnumerator End()
    {
        yield return Silence();
        for (float w = 0f; w < lookTime && !held; w += Time.deltaTime) yield return null;
        Stop();
        if (releaseWaiting && !held) FinishRelease();
    }

    void Stop()
    {
        change = null;
        GoingBack = false;
        recent = Vector2.zero;
        if (!held) { dragging = false; hand = Vector2.zero; }   // a hand that is still down keeps its way
        backMoved = 0f;                                     // a new move is needed to go back
    }

    void PutAt(float stop)
    {
        progress = interpolatedProgress = stop / (waypointDataList.Count - 1);
        smoothVelocity = 0f;
    }

    /// <summary>The first word of the group the word stands on, or -1.</summary>
    int GroupHere()
    {
        if (!steadyDrag || waypointDataList == null || waypointDataList.Count < 2) return -1;
        int k = Mathf.RoundToInt(progress * (waypointDataList.Count - 1));
        if (DistanceToStop(k) > 0.05f) return -1;
        if (IsSelfPart(k - 1)) return FirstOfGroup(k - 1);
        return IsSelfPart(k) ? k : -1;
    }

    /// <summary>How far to drag along part i (ScreenUnits = the whole screen height).</summary>
    float DragLength(int i)
    {
        float part = IsCurve(i) ? Mathf.Max(dragPerStop, dragPerCurve * CurveAngle(i) / 90f)     // a short curve needs a short drag
                   : waypointDataList[i].IsPassThrough || waypointDataList[i + 1].IsPassThrough ? dragPerPassThrough
                   : dragPerStop;
        return Mathf.Max(10f, part * ScreenUnits);
    }

    /// <summary>1 when the hand fits the way on, -1 when it fits the way back.</summary>
    int ChooseWay(Vector2 dir, float s, Camera cam, float favourOn, bool newDrag = false)
    {
        int   last = waypointDataList.Count - 1;
        int   stop = Mathf.RoundToInt(s);
        bool  near = Mathf.Abs(s - stop) < 0.3f;
        int   seg  = Mathf.Clamp(Mathf.FloorToInt(s), 0, last - 1);
        float on, back;
        if (near)
        {
            on   = stop < last ? Vector2.Dot(dir, OnScreen(DragDir(stop, 0f), cam)) : -0.3f;
            back = stop > 0    ? -Vector2.Dot(dir, OnScreen(DragDir(stop - 1, 1f), cam)) : -0.6f;
            if (s < stop - 0.001f) on   = Mathf.Max(on,   Vector2.Dot(dir, OnScreen(DragDir(stop - 1, 1f), cam)));   // not there yet
            if (s > stop + 0.001f) back = Mathf.Max(back, -Vector2.Dot(dir, OnScreen(DragDir(stop, 0f), cam)));      // already past it
        }
        else
        {
            on   = Vector2.Dot(dir, OnScreen(DragDir(seg, s - seg), cam));
            back = -on;
        }

        // People also drag straight toward a place, not along the bend of the route
        int ahead  = Mathf.Min(near ? stop + 1 : seg + 1, last);
        int behind = Mathf.Max(near ? stop - 1 : seg, 0);
        if (s < last - 0.001f) on   = Mathf.Max(on, Vector2.Dot(dir, Toward(ahead, cam)));
        if (s < last - 0.001f && newDrag) on = Mathf.Max(on, Vector2.Dot(dir, Toward(last, cam)));
        // Not after a curve: in Canton, London and the start of the curve both lie to the left, so
        // only the curve itself, followed backwards, is the way back there.
        if (s > 0.001f && !(near && stop > 0 && IsCurve(stop - 1))) back = Mathf.Max(back, Vector2.Dot(dir, Toward(behind, cam)));
        if (near && stop >= FirstOfGroup(last)) back = Mathf.Max(back, Vector2.Dot(dir, Toward(0, cam)));   // at the end, straight to the start is also back
        on += favourOn;
        if (Mathf.Abs(on - back) < 0.1f) return travelDir;
        return on > back ? 1 : -1;
    }

    /// <summary>The way on the screen from the word to a stop, over the surface of the globe.</summary>
    Vector2 Toward(int stop, Camera cam)
    {
        Vector3 to = waypointDataList[stop].point.position - transform.position;
        if (globeCenter != null && Vector3.Angle(waypointDataList[stop].point.position - globeCenter.position, transform.position - globeCenter.position) < ShortHopAngle)
            return Vector2.zero;                            // too close to point at
        if (globeCenter != null) to = Vector3.ProjectOnPlane(to, (transform.position - globeCenter.position).normalized);
        return OnScreen(to, cam);
    }

    static Vector2 OnScreen(Vector3 world, Camera cam)
    {
        return new Vector2(Vector3.Dot(cam.transform.right, world), Vector3.Dot(cam.transform.up, world)).normalized;
    }

    const float CornerWindow = 0.15f;   // how close to a waypoint counts as "at" it, in segments
    int travelDir = 1;                  // 1 = toward the newest word, -1 = back in time

    bool IsSharpTurn(int i)
    {
        return i > 0 && i < waypointDataList.Count - 1 && Vector3.Dot(DragDir(i - 1, 1f), DragDir(i, 0f)) < 0f;
    }

    /// <summary>
    /// The way to drag on part i. Stops that are very close together (London, Brighton) keep the
    /// direction of the long part before them, so one steady drag goes through all of them.
    /// </summary>
    Vector3 DragDir(int i, float t)
    {
        int j = i;
        while (j > 0 && IsShortHop(j)) j--;
        return j == i ? PathDir(i, t) : PathDir(j, 1f);
    }

    const float ShortHopAngle = 5f;                  // degrees on the globe

    bool IsShortHop(int i)
    {
        if (globeCenter == null || i <= 0 || IsCurve(i)) return false;
        Vector3 c = globeCenter.position;
        return Vector3.Angle(waypointDataList[i].point.position - c, waypointDataList[i + 1].point.position - c) < ShortHopAngle;
    }

    // ---------------------------------------------------------------------------------
    // Path. Most parts go straight from one stop to the next. A stop with "shape" points is
    // reached in one smooth curve: the word glides along the globe and does not stop at them.
    // ---------------------------------------------------------------------------------

    const int   CurveSteps  = 160;
    const float NormalAngle = 25f;                   // typical length of one part, in degrees
    readonly Dictionary<int, Vector3[]> curves = new Dictionary<int, Vector3[]>();
    readonly Dictionary<int, float> curveAngles = new Dictionary<int, float>();

    /// <summary>True when part i (from stop i to stop i + 1) is one long smooth curve.</summary>
    public bool IsCurve(int i)
    {
        if (globeCenter == null || i < 0 || i >= waypointDataList.Count - 1) return false;
        var shape = waypointDataList[i + 1].shape;
        return shape != null && shape.Count > 0;
    }

    /// <summary>World position on part i, t from 0 to 1.</summary>
    public Vector3 PathPoint(int i, float t)
    {
        if (!IsCurve(i))
            return Vector3.Lerp(waypointDataList[i].point.position, waypointDataList[i + 1].point.position, t);

        Vector3[] c = Curve(i);
        float f = Mathf.Clamp01(t) * CurveSteps;
        int   k = Mathf.Min((int)f, CurveSteps - 1);
        float r = Vector3.Distance(waypointDataList[i].point.position, globeCenter.position);
        return globeCenter.position + Vector3.Slerp(c[k], c[k + 1], f - k) * r;
    }

    /// <summary>Direction of travel on part i at t.</summary>
    Vector3 PathDir(int i, float t)
    {
        if (!IsCurve(i))
            return (waypointDataList[i + 1].point.position - waypointDataList[i].point.position).normalized;

        Vector3[] c = Curve(i);
        int k = Mathf.Clamp((int)(Mathf.Clamp01(t) * CurveSteps), 0, CurveSteps - 1);
        return (c[k + 1] - c[k]).normalized;
    }

    /// <summary>1 for a normal part, smaller for a long curve, so that the word does not race along it.</summary>
    float SegmentScale(int i)
    {
        if (!IsCurve(i)) return 1f;
        Curve(i);
        return Mathf.Min(1f, NormalAngle / curveAngles[i]);
    }

    /// <summary>How far the word is from a stop. On a long curve this is measured by real distance.</summary>
    public float DistanceToStop(int stop)
    {
        float s = progress * (waypointDataList.Count - 1);
        return Mathf.Abs(s - stop) / SegmentScale(s >= stop ? stop : stop - 1);
    }

    float CurveAngle(int i)
    {
        Curve(i);
        return curveAngles[i];
    }

    Vector3[] Curve(int i)
    {
        if (curves.TryGetValue(i, out var done)) return done;

        var p = new List<Vector3> { waypointDataList[i].point.position };
        foreach (var x in waypointDataList[i + 1].shape) p.Add(x.position);
        p.Add(waypointDataList[i + 1].point.position);
        for (int k = 0; k < p.Count; k++) p[k] = (p[k] - globeCenter.position).normalized;

        // Smooth curve through all points, kept on the surface of the globe
        const int fine = 80;
        var raw = new List<Vector3>();
        for (int k = 0; k < p.Count - 1; k++)
        {
            float chord = Vector3.Distance(p[k], p[k + 1]);
            Vector3 ta = (p[k + 1] - p[Mathf.Max(k - 1, 0)]).normalized * chord;
            Vector3 tb = (p[Mathf.Min(k + 2, p.Count - 1)] - p[k]).normalized * chord;
            for (int j = 0; j < fine; j++) raw.Add(Hermite(p[k], p[k + 1], ta, tb, j / (float)fine));
        }
        raw.Add(p[p.Count - 1]);

        // Even steps, so that the word keeps one speed
        var len = new float[raw.Count];
        for (int k = 1; k < raw.Count; k++) len[k] = len[k - 1] + Vector3.Angle(raw[k - 1], raw[k]);
        float total = len[raw.Count - 1];
        var even = new Vector3[CurveSteps + 1];
        for (int n = 0, k = 1; n <= CurveSteps; n++)
        {
            float want = total * n / CurveSteps;
            while (k < raw.Count - 1 && len[k] < want) k++;
            even[n] = Vector3.Slerp(raw[k - 1], raw[k], Mathf.InverseLerp(len[k - 1], len[k], want));
        }

        curves[i] = even;
        curveAngles[i] = total;
        return even;
    }

    static Vector3 Hermite(Vector3 a, Vector3 b, Vector3 ta, Vector3 tb, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return ((2 * t3 - 3 * t2 + 1) * a + (t3 - 2 * t2 + t) * ta + (3 * t2 - 2 * t3) * b + (t3 - t2) * tb).normalized;
    }

    public override void OnHold()
    {
        if (onHoldEvent != null) onHoldEvent.Invoke();
    }

    public override void OnRelease()
    {
        bool clicked = held && pressMoved < 8f;
        held = false;
        dragging = false;
        hand = recent = Vector2.zero;

        // Let the word finish its change before the camera moves away
        if (change != null) { releaseWaiting = true; return; }

        int group = GroupHere();
        if (clicked && group >= 0)
        {
            releaseWaiting = true;
            if (progress * (waypointDataList.Count - 1) > group + 0.01f) GoBack(group, true);
            else StartChange(group, true);
            return;
        }

        // Let go just before the stop, after its sound has started: go on to the stop
        int near = waypointDataList != null && waypointDataList.Count > 1 ? Mathf.RoundToInt(progress * (waypointDataList.Count - 1)) : -1;
        if (!clicked && travelDir > 0 && IsSelfPart(near) && !IsSelfPart(near - 1) && DistanceToStop(near) <= 0.15f)
        {
            releaseWaiting = true;
            StartChange(near, false);
            return;
        }

        FinishRelease();
    }

    void FinishRelease()
    {
        releaseWaiting = false;
        if (onReleaseEvent != null) onReleaseEvent.Invoke();

        // Sync smoothing so there's no drift after release
        interpolatedProgress = progress;
        smoothVelocity = 0f;

        // Re-enable orbit on the globe camera
        if (cameraManager != null && cameraManager.starterCam != null)
            cameraManager.starterCam.EnableOrbit = true;
    }

    void OnEnable()
    {
        // Sync smoothing when re-enabled to prevent drift
        interpolatedProgress = progress;
        smoothVelocity = 0f;
    }

    void OnDisable()
    {
        // Unity stops the coroutine of a hidden object
        change = null;
        GoingBack = held = releaseWaiting = dragging = false;
    }
}

[System.Serializable]
public class WaypointData
{
    public Transform point;
    [Tooltip("Optional. Points that bend the way to this stop into one smooth curve. They are not stops.")]
    public List<Transform> shape;
    public AudioClip audio;
    public int frameIndex;
    public string locationName;
    public string century;
    public string word;
    public int backgroundFrameIndex;
    [Tooltip("On: this word appears in (almost) the same place as the word before it, so nobody has to drag. The word changes by itself.")]
    public bool changesByItself;

    /// <summary>True when this waypoint has no audio — just a pass-through coordinate.</summary>
    public bool IsPassThrough => audio == null;
}
