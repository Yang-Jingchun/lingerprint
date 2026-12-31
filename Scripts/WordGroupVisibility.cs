using UnityEngine;
using System.Collections.Generic;

public class WordGroupVisibility : MonoBehaviour
{
    private static List<WordGroupVisibility> allInstances = new List<WordGroupVisibility>();

    private GameObject rootGroup;

    void Awake()
    {
        // Walk up to the root parent — this is the group to show/hide
        Transform t = transform;
        while (t.parent != null) t = t.parent;
        rootGroup = t.gameObject;

        if (!allInstances.Contains(this))
            allInstances.Add(this);
    }

    void OnDestroy()
    {
        allInstances.Remove(this);
    }

    /// <summary>Wire to TravelerMove.onDragEvent — hides every other word group.</summary>
    public void HideOthers()
    {
        foreach (var instance in allInstances)
        {
            if (instance != this && instance.rootGroup != null)
                instance.rootGroup.SetActive(false);
        }
    }

    /// <summary>Wire to TravelerMove.onReleaseEvent — shows all word groups.</summary>
    public void ShowAll()
    {
        foreach (var instance in allInstances)
        {
            if (instance.rootGroup != null)
                instance.rootGroup.SetActive(true);
        }
    }
}
