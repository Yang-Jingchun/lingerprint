using UnityEngine;

public class PathRevealController : MonoBehaviour
{
    public Transform traveler;
    public Material pathMaterial;

    [Header("Length (only for the Route Line shader)")]
    [Tooltip("Optional. With it, the line is short at rest and a little longer while the word is used.")]
    [SerializeField] private WordHover wordHover;
    [SerializeField] private float restReach = 0.36f;
    [SerializeField] private float activeReach = 0.6f;
    private float reach;


    void Start()
    {
        // Create a material instance so each line can have its own _TravelerPos
        pathMaterial = new Material(pathMaterial);

        // Disable depth writing so the line never occludes the word/traveler
        pathMaterial.SetInt("_ZWrite", 0);
        pathMaterial.renderQueue = 2999;

        var lr = GetComponent<LineRenderer>();
        if (lr != null) lr.material = pathMaterial;

        pathMaterial.SetVector("_TravelerPos", traveler.position);

        reach = restReach;
        if (wordHover != null) pathMaterial.SetFloat("_Reach", reach);
    }

    void Update()
    {
        pathMaterial.SetVector("_TravelerPos", traveler.position);

        if (wordHover != null)
        {
            reach = Mathf.Lerp(reach, wordHover.IsActive ? activeReach : restReach, Time.deltaTime * 6f);
            pathMaterial.SetFloat("_Reach", reach);
        }
    }
}