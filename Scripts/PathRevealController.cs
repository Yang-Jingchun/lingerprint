using UnityEngine;

public class PathRevealController : MonoBehaviour
{
    public Transform traveler;
    public Material pathMaterial;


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
    }

    void Update()
    {
        pathMaterial.SetVector("_TravelerPos", traveler.position);
    }
}