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

    int Steps(int i) => travelerMove.IsCurve(i) ? segmentsPerCurve * 8 : segmentsPerCurve;

    void BuildLine()
    {
        if (lineRenderer == null || travelerMove == null || globeCenter == null) return;

        var list = travelerMove.waypointDataList;
        if (list == null || list.Count < 2) return;

        int segCount = list.Count - 1;
        int totalPoints = 1;
        for (int i = 0; i < segCount; i++) totalPoints += Steps(i);

        lineRenderer.positionCount = totalPoints;

        float radius = Vector3.Distance(list[0].point.position, globeCenter.position);

        int pointIndex = 0;
        for (int i = 0; i < segCount; i++)
        {
            Vector3 dirA = (list[i].point.position     - globeCenter.position).normalized;
            Vector3 dirB = (list[i + 1].point.position - globeCenter.position).normalized;

            int steps = (i == segCount - 1) ? Steps(i) + 1 : Steps(i);

            for (int s = 0; s < steps; s++)
            {
                float t   = (float)s / Steps(i);
                Vector3 slerpDir = travelerMove.IsCurve(i)
                    ? (travelerMove.PathPoint(i, t) - globeCenter.position).normalized
                    : Vector3.Slerp(dirA, dirB, t);
                lineRenderer.SetPosition(pointIndex++, globeCenter.position + slerpDir * radius);
            }
        }
    }
}
