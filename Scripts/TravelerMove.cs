using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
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

        Vector3 pos = Vector3.Lerp(
            waypointDataList[index].point.position,
            waypointDataList[index + 1].point.position,
            t
        );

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
        Vector2 mouseDelta = Mouse.current.delta.ReadValue();
        if (mouseDelta.sqrMagnitude < 0.0001f) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        // Convert 2D mouse delta into a world-space direction using camera axes
        Vector3 mouseWorldDir = (cam.transform.right   * mouseDelta.x
                               + cam.transform.up      * mouseDelta.y).normalized;

        // Move along the current path segment, projected onto the mouse direction
        int   last   = waypointDataList.Count - 1;
        float s      = interpolatedProgress * last;
        int   corner = Mathf.RoundToInt(s);
        float amount = mouseDelta.magnitude * dragSensitivity * last;
        float move;

        if (Mathf.Abs(s - corner) < CornerWindow && IsSharpTurn(corner))
        {
            // At a sharp turn (Canton), "back to India" and "on to London" are both
            // a drag to the left. Keep going the way the word was already travelling.
            float forward  = Vector3.Dot(mouseWorldDir, SegmentDir(corner));
            float backward = Vector3.Dot(mouseWorldDir, -SegmentDir(corner - 1));
            if (forward > 0f && (backward <= 0f || travelDir > 0)) move = forward;
            else if (backward > 0f) move = -backward;
            else move = 0f;
        }
        else
        {
            move = Vector3.Dot(mouseWorldDir, SegmentDir(Mathf.Clamp(Mathf.FloorToInt(s), 0, last - 1)));
            if (Mathf.Abs(move) > 0.05f) travelDir = move > 0f ? 1 : -1;
        }

        // Stop at a sharp turn instead of jumping past it on a fast drag
        float next = s + move * amount;
        for (int k = 1; k < last; k++)
            if (IsSharpTurn(k) && ((s < k - 0.001f && next > k) || (s > k + 0.001f && next < k))) { next = k; break; }

        interpolatedProgress = next / last;

        interpolatedProgress  = Mathf.Clamp01(interpolatedProgress);

//interpolate progress overtime;
        //
        //Mathf.SmoothDamp

        // Debug visualization
        Debug.DrawRay(transform.position, mouseWorldDir, Color.cyan,   0.1f);
        Debug.DrawRay(transform.position, SegmentDir(Mathf.Clamp(Mathf.FloorToInt(s), 0, last - 1)), Color.yellow, 0.1f);

        // Disable orbit on the globe camera so it doesn't fight with drag input
        if (cameraManager != null && cameraManager.starterCam != null)
            cameraManager.starterCam.EnableOrbit = false;
    }

    const float CornerWindow = 0.15f;   // how close to a waypoint counts as "at" it, in segments
    int travelDir = 1;                  // 1 = toward the newest word, -1 = back in time

    Vector3 SegmentDir(int i)
    {
        return (waypointDataList[i + 1].point.position - waypointDataList[i].point.position).normalized;
    }

    bool IsSharpTurn(int i)
    {
        return i > 0 && i < waypointDataList.Count - 1 && Vector3.Dot(SegmentDir(i - 1), SegmentDir(i)) < 0f;
    }

    public override void OnHold()
    {
        if (onHoldEvent != null) onHoldEvent.Invoke();
    }

    public override void OnRelease()
    {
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
}

[System.Serializable]
public class WaypointData
{
    public Transform point;
    public AudioClip audio;
    public int frameIndex;
    public string locationName;
    public string century;
    public string word;
    public int backgroundFrameIndex;

    /// <summary>True when this waypoint has no audio — just a pass-through coordinate.</summary>
    public bool IsPassThrough => audio == null;
}
