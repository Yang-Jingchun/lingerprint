using UnityEngine;

public class LineController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TravelerMove travelerMove;
    [SerializeField] private Transform globeCenter;
    [SerializeField] private LineRenderer lineRenderer;

    [Header("Settings")]
    [SerializeField] private int segmentsPerCurve = 12;

    void Start()
    {
        if (lineRenderer == null)
            lineRenderer = GetComponent<LineRenderer>();

        BuildLine();
    }

    void BuildLine()
    {
        if (lineRenderer == null || travelerMove == null || globeCenter == null) return;

        var list = travelerMove.waypointDataList;
        if (list == null || list.Count < 2) return;

        int segCount = list.Count - 1;
        int totalPoints = segCount * segmentsPerCurve + 1;

        lineRenderer.positionCount = totalPoints;

        float radius = Vector3.Distance(list[0].point.position, globeCenter.position);

        int pointIndex = 0;
        for (int i = 0; i < segCount; i++)
        {
            Vector3 dirA = (list[i].point.position     - globeCenter.position).normalized;
            Vector3 dirB = (list[i + 1].point.position - globeCenter.position).normalized;

            int steps = (i == segCount - 1) ? segmentsPerCurve + 1 : segmentsPerCurve;

            for (int s = 0; s < steps; s++)
            {
                float t   = (float)s / segmentsPerCurve;
                Vector3 slerpDir = Vector3.Slerp(dirA, dirB, t);
                lineRenderer.SetPosition(pointIndex++, globeCenter.position + slerpDir * radius);
            }
        }
    }
}
