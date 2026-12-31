using UnityEngine;

public class PathSequenceController : MonoBehaviour
{
    [Header("Frames")]
    public Sprite[] frames;

    [Header("Display")]
    public float spriteScale = 1f;
    public Color spriteColor = Color.white;

    [Header("Position")]
    public Transform globeCenter;
    public float heightFromSurface = 0.05f;

    [Header("References")]
    public SpriteRenderer spriteRenderer;
    public TravelerMove traveler;

    void Update()
    {
        if (traveler == null || frames == null || frames.Length == 0) return;

        var list = traveler.waypointDataList;
        if (list == null || list.Count < 2) return;

        // Determine current segment and local t
        float totalSegments = list.Count - 1;
        float scaledProgress = traveler.progress * totalSegments;

        int segIndex = Mathf.FloorToInt(scaledProgress);
        segIndex = Mathf.Clamp(segIndex, 0, list.Count - 2);

        float localT = scaledProgress - segIndex;

        // Interpolate frame index between the two waypoint keyframes
        int startFrame = list[segIndex].frameIndex;
        int endFrame   = list[segIndex + 1].frameIndex;

        int frame = Mathf.RoundToInt(Mathf.Lerp(startFrame, endFrame, localT));
        frame = Mathf.Clamp(frame, 0, frames.Length - 1);

        spriteRenderer.sprite = frames[frame];

        // Place sprite above the globe surface
        if (globeCenter != null)
        {
            Vector3 dir    = (traveler.transform.position - globeCenter.position).normalized;
            float   radius = Vector3.Distance(traveler.transform.position, globeCenter.position);
            spriteRenderer.transform.position = globeCenter.position + dir * (radius + heightFromSurface);
        }

    }
}
