using UnityEngine;

public class TravelerWordController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TravelerMove travelerMove;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private WordHover wordHover;

    [Header("Settings")]
    [Range(0.01f, 0.5f)]
    [SerializeField] private float arrivalThreshold = 0.15f;

    private int lastWaypointIndex = -1;
    private int pendingAudioIndex = -1;
    private int startingWaypointIndex = -1;
    private float initialProgress = -1f;
    private bool hasUserInteracted = false;

    private int saidIndex = -1;

    /// <summary>True when no sound is playing or waiting.</summary>
    public bool IsQuiet => pendingAudioIndex < 0 && (audioSource == null || !audioSource.isPlaying);

    /// <summary>True when the sound of this stop has been played, or is next, since the word got here.</summary>
    public bool HasSaid(int index) => saidIndex == index || pendingAudioIndex == index;

    /// <summary>Play the sound of a stop now, also when the word was already there.</summary>
    public void Say(int index)
    {
        hasUserInteracted = true;
        lastWaypointIndex = index;
        pendingAudioIndex = index;
    }

    /// <summary>Reset to initial idle state. Wire to onReleaseEvent.</summary>
    public void ResetState()
    {
        hasUserInteracted = false;
        lastWaypointIndex = -1;
        pendingAudioIndex = -1;
        startingWaypointIndex = -1;
        initialProgress = -1f;
        saidIndex = -1;
    }

    void OnEnable()
    {
        ResetState();

        // When re-enabled after being hidden, kill any leftover audio
        if (audioSource != null)
        {
            audioSource.Stop();
            audioSource.clip = null;
        }
    }

    void Update()
    {
        if (travelerMove == null) return;

        var list = travelerMove.waypointDataList;
        if (list == null || list.Count == 0) return;

        // No sounds on the way back to the first word
        if (travelerMove.GoingBack)
        {
            lastWaypointIndex = pendingAudioIndex = saidIndex = -1;
            return;
        }

        // Detect first user interaction by watching progress change
        if (!hasUserInteracted)
        {
            if (initialProgress < 0f)
                initialProgress = travelerMove.progress;
            else if (Mathf.Abs(travelerMove.progress - initialProgress) > 0.001f)
            {
                hasUserInteracted = true;
                // Queue the starting waypoint audio
                if (startingWaypointIndex >= 0)
                    pendingAudioIndex = startingWaypointIndex;
            }
        }

        int count = list.Count;
        float exactIndex = travelerMove.progress * (count - 1);

        // Detect arrival at whichever waypoint is nearest
        int nearest = Mathf.Clamp(Mathf.RoundToInt(exactIndex), 0, count - 1);
        float dist = travelerMove.DistanceToStop(nearest);

        int arrivedAt = (dist <= arrivalThreshold) ? nearest : -1;

        if (arrivedAt >= 0)
        {
            arrivedAt = Mathf.Clamp(arrivedAt, 0, count - 1);

            // Record starting waypoint (before user has interacted)
            if (startingWaypointIndex < 0)
                startingWaypointIndex = arrivedAt;

            if (arrivedAt != lastWaypointIndex)
            {
                lastWaypointIndex = arrivedAt;

                if (hasUserInteracted && !list[arrivedAt].IsPassThrough)
                {
                    pendingAudioIndex = arrivedAt;
                }
            }
        }
        else
        {
            // Between waypoints — reset so re-entering any waypoint zone triggers again
            lastWaypointIndex = -1;
            if (pendingAudioIndex < 0) saidIndex = -1;
        }

        // Always retry pending audio, even when between waypoints
        if (hasUserInteracted && pendingAudioIndex >= 0)
            TryPlayAudio(pendingAudioIndex);
    }

    private void TryPlayAudio(int waypointIndex)
    {
        if (audioSource == null) return;
        if (audioSource.isPlaying) return;

        var list = travelerMove.waypointDataList;
        if (list == null || waypointIndex < 0 || waypointIndex >= list.Count) return;

        AudioClip clip = list[waypointIndex].audio;
        if (clip == null) return;

        pendingAudioIndex = -1;
        saidIndex = waypointIndex;
        audioSource.clip = clip;
        audioSource.Play();
    }
}
