using UnityEngine;
using TMPro;

public class WaypointLabelController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TravelerMove travelerMove;
    [SerializeField] private TextMeshPro label;
    [SerializeField] private TextMeshPro centuryLabel;
    [SerializeField] private Transform globeCenter;
    [SerializeField] private SpriteRenderer holderRenderer;

    [Tooltip("Parent transform grouping the location icon and name (positioned as a unit).")]
    [SerializeField] private Transform locationRow;

    [Tooltip("SpriteRenderer for the location icon (fades with the card).")]
    [SerializeField] private SpriteRenderer iconRenderer;

    [Header("Settings")]
    public float heightFromSurface = 0.15f;
    [SerializeField] private float fadeSpeed = 3f;
    [SerializeField] [Range(0f, 0.5f)] private float nearThreshold = 0.3f;

    [Tooltip("Arc distance 'north' on the globe surface (along the local up tangent).")]
    [SerializeField] private float northOffset = 0.2f;

    [Tooltip("Maximum alpha for the holder background (0 = fully transparent, 1 = fully opaque).")]
    [SerializeField] [Range(0f, 1f)] private float holderMaxAlpha = 0.5f;

    [Tooltip("How far the text floats above the holder, along the outward radial direction from globe center.")]
    [SerializeField] private float textLiftFromHolder = 0.01f;

    [Tooltip("Vertical spacing between LocationName and Century in local space.")]
    [SerializeField] private float verticalSpacing = 0.5f;

    [Tooltip("Vertical offset to shift both texts up or down on the holder.")]
    [SerializeField] private float verticalCenter = 0f;

    [Tooltip("Horizontal gap between the icon and the location name inside the location row.")]
    [SerializeField] private float iconTextGap = 0.09f;

    [Tooltip("Horizontal offset to nudge the location row left/right relative to the century text.")]
    [SerializeField] private float locationRowOffset = 0f;

    [Header("Show only when used")]
    [Tooltip("On: the place and the date appear only while the mouse is over the word or the word is dragged.")]
    [SerializeField] private bool onlyWhenActive = false;
    [SerializeField] private WordHover wordHover;

    [Header("Plate under the text (when the word uses a plate)")]
    [SerializeField] private float plateHeight = 0.105f;
    [SerializeField] private float plateGap = 0.014f;

    private float targetAlpha = 0f;
    private float currentAlpha = 0f;

    void Start()
    {
        // The label is only for reading. Without this, a label you cannot see blocks the mouse.
        foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = false;

        currentAlpha = 0f;
        SetAlpha(0f);
        PlaceAtWaypoint(0);
    }

    void Update()
    {
        if (travelerMove == null || label == null) return;

        var list = travelerMove.waypointDataList;
        if (list == null || list.Count == 0) return;

        float exactIndex = travelerMove.progress * (list.Count - 1);
        int   nearest    = Mathf.Clamp(Mathf.RoundToInt(exactIndex), 0, list.Count - 1);
        float dist       = travelerMove.DistanceToStop(nearest);

        // The word changes by itself: the year counts on, and the label stays with the word
        int   part  = Mathf.Clamp(Mathf.FloorToInt(exactIndex), 0, Mathf.Max(list.Count - 2, 0));
        float along = exactIndex - part;
        if (travelerMove.ChangingByItself && travelerMove.IsSelfPart(part) && along > 0.001f && along < 0.999f)
        {
            Place(travelerMove.PathPoint(part, along), list[along < 0.5f ? part : part + 1].locationName,
                  YearBetween(list[part].century, list[part + 1].century, along));
            targetAlpha = 1f;
        }
        else if (dist <= nearThreshold && !list[nearest].IsPassThrough)
        {
            PlaceAtWaypoint(nearest);
            targetAlpha = 1f;
        }
        else
        {
            targetAlpha = 0f;
        }

        if (onlyWhenActive && wordHover != null && !wordHover.IsActive)
            targetAlpha = 0f;

        // Single alpha drives all children
        currentAlpha = Mathf.MoveTowards(currentAlpha, targetAlpha, fadeSpeed * Time.deltaTime);
        SetAlpha(currentAlpha);
    }

    private void PlaceAtWaypoint(int index)
    {
        var list = travelerMove.waypointDataList;
        if (list == null || index < 0 || index >= list.Count) return;

        WaypointData data = list[index];
        Place(data.point.position, data.locationName, data.century);
    }

    /// <summary>1598 CE to c. 1652 CE at 0.5 gives 1625 CE.</summary>
    private static string YearBetween(string from, string to, float t)
    {
        if (!Year(from, out int a) || !Year(to, out int b)) return t < 0.5f ? from : to;
        int y = Mathf.RoundToInt(Mathf.Lerp(a, b, t));
        return y < 0 ? -y + " BCE" : y + " CE";
    }

    private static bool Year(string text, out int year)
    {
        var m = System.Text.RegularExpressions.Regex.Match(text ?? "", "[0-9]+");
        year = 0;
        if (!m.Success || !int.TryParse(m.Value, out year)) return false;
        if (text.Contains("BCE")) year = -year;
        return true;
    }

    private void Place(Vector3 wpPos, string place, string century)
    {
        label.text = place;
        label.ForceMeshUpdate();
        if (centuryLabel != null)
        {
            centuryLabel.text = century;
            centuryLabel.ForceMeshUpdate();
        }

        if (globeCenter == null) return;

        Vector3 radial = (wpPos - globeCenter.position);
        float   radius = radial.magnitude;
        Vector3 normal = radial / radius;

        // "North" on the globe surface: project world up onto the tangent plane
        Vector3 surfaceNorth = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
        if (surfaceNorth.sqrMagnitude < 0.001f)
            surfaceNorth = Vector3.ProjectOnPlane(Vector3.forward, normal).normalized;

        // Rotate the waypoint direction around the globe center toward north
        bool  plate  = wordHover != null && wordHover.UsesPlate && holderRenderer != null;
        float below  = plate ? wordHover.PlateHalfHeight + plateGap + plateHeight * 0.5f : northOffset;
        float angleDeg = (below / radius) * Mathf.Rad2Deg;
        Vector3 rotatedDir = Quaternion.AngleAxis(-angleDeg, Vector3.Cross(normal, surfaceNorth)) * normal;

        Vector3 newPos = globeCenter.position + rotatedDir * (radius + heightFromSurface);
        Vector3 newNormal = rotatedDir;

        if (wordHover != null) newPos += wordHover.RestShift;
        transform.position = newPos;

        // Face outward from globe
        Vector3 up = (Mathf.Abs(Vector3.Dot(newNormal, Vector3.up)) < 0.99f)
            ? Vector3.up
            : Vector3.forward;
        transform.rotation = Quaternion.LookRotation(-newNormal, up);

        // Vertical layout centered on holder (century on top, location row on bottom)
        float halfSpacing = verticalSpacing / 2f;

        // Position the location row (icon + name) or fall back to label directly
        Transform bottomTarget = (locationRow != null) ? locationRow : label.transform;
        bottomTarget.localPosition = new Vector3(0f, verticalCenter - halfSpacing, -textLiftFromHolder);

        // Century text center in parent local space
        float centuryCenterX = 0f;
        if (centuryLabel != null)
        {
            centuryLabel.transform.localPosition = new Vector3(0f, verticalCenter + halfSpacing, -textLiftFromHolder);
            centuryCenterX = centuryLabel.transform.localPosition.x;
        }

        // Lay out icon and text side by side within the row, centered under century
        if (locationRow != null && iconRenderer != null)
        {
            float iconWidth = (iconRenderer.sprite != null)
                ? iconRenderer.sprite.bounds.size.x * iconRenderer.transform.localScale.x
                : 0f;
            float textWidth = label.preferredWidth * label.transform.localScale.x;
            float totalWidth = iconWidth + iconTextGap + textWidth;
            float startX = -totalWidth / 2f;

            if (plate)
            {
                float yearWidth = centuryLabel != null ? centuryLabel.preferredWidth * centuryLabel.transform.localScale.x : 0f;
                WordHover.FitPlate(holderRenderer, Mathf.Max(totalWidth, yearWidth) * transform.lossyScale.x + plateHeight * 0.75f, plateHeight);
            }

            iconRenderer.transform.localPosition = new Vector3(startX + iconWidth / 2f, 0f, 0f);
            label.transform.localPosition = new Vector3(startX + iconWidth + iconTextGap + textWidth / 2f, 0f, 0f);

            // Align row with century text center, plus manual offset
            Vector3 rowPos = bottomTarget.localPosition;
            rowPos.x = centuryCenterX + locationRowOffset;
            bottomTarget.localPosition = rowPos;
        }
    }

    private void SetAlpha(float a)
    {
        byte a8 = (byte)(Mathf.Clamp01(a) * 255);

        label.alpha = a;
        label.faceColor = new Color32(label.faceColor.r, label.faceColor.g, label.faceColor.b, a8);

        if (centuryLabel != null)
        {
            centuryLabel.alpha = a;
            centuryLabel.faceColor = new Color32(centuryLabel.faceColor.r, centuryLabel.faceColor.g, centuryLabel.faceColor.b, a8);
        }

        if (iconRenderer != null)
        {
            Color ic = iconRenderer.color;
            ic.a = a;
            iconRenderer.color = ic;
        }

        if (holderRenderer != null)
        {
            bool  plate = wordHover != null && wordHover.UsesPlate;
            Color hc = plate ? wordHover.LabelPlateColor : holderRenderer.color;
            hc.a = a * (plate ? hc.a : holderMaxAlpha);
            holderRenderer.color = hc;
        }
    }
}
