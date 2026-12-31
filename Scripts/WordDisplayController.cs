using UnityEngine;
using TMPro;

public class WordDisplayController : MonoBehaviour
{
    [SerializeField] private TravelerMove travelerMove;
    [SerializeField] private TextMeshPro wordText;
    [SerializeField] [Range(0.2f, 2f)] private float morphDuration = 0.6f;

    private int    lastIndex   = -1;
    private string currentWord = "";

    // Morph state — prepared by StartMorph(), applied every LateUpdate()
    private bool      morphActive;
    private float     morphElapsed;
    private Vector3[] morphFromVerts;
    private Vector3[] morphToVerts;
    private int       morphMaxCount;

    void Update()
    {
        if (travelerMove == null || wordText == null) return;

        var list = travelerMove.waypointDataList;
        if (list == null || list.Count == 0) return;

        float scaledProgress = travelerMove.progress * (list.Count - 1);
        int index = Mathf.Clamp(Mathf.FloorToInt(scaledProgress), 0, list.Count - 1);

        if (index == lastIndex) return;
        lastIndex = index;

        // Skip word morph for pass-through waypoints (no audio = just a route coordinate)
        if (list[index].IsPassThrough) return;

        string newWord = list[index].word ?? "";
        StartMorph(currentWord, newWord);
        currentWord = newWord;
    }

    // ── Vertex application ────────────────────────────────────────────────────
    // Runs in LateUpdate so TMP's own Update() cannot rebuild the mesh and
    // overwrite our changes in the same frame.

    void LateUpdate()
    {
        if (!morphActive || wordText == null) return;

        morphElapsed += Time.deltaTime;
        float t = Mathf.Clamp01(morphElapsed / morphDuration);

        // Re-read live TMP buffer reference every frame — guards against TMP
        // swapping its internal vertex array between frames.
        if (wordText.textInfo == null
            || wordText.textInfo.meshInfo == null
            || wordText.textInfo.meshInfo.Length == 0) return;

        Vector3[] buf  = wordText.textInfo.meshInfo[0].vertices;
        Mesh      mesh = wordText.textInfo.meshInfo[0].mesh;
        if (buf == null || mesh == null) return;

        int write = Mathf.Min(morphMaxCount, buf.Length);
        for (int i = 0; i < write; i++)
            buf[i] = Vector3.Lerp(morphFromVerts[i], morphToVerts[i], t);

        wordText.UpdateGeometry(mesh, 0);

        if (morphElapsed >= morphDuration)
        {
            // Restore a clean mesh for the final word
            wordText.text = currentWord;
            wordText.ForceMeshUpdate();
            morphActive = false;
        }
    }

    // ── Morph setup ───────────────────────────────────────────────────────────

    private void StartMorph(string fromWord, string toWord)
    {
        if (fromWord == toWord) return;

        // Capture fromWord vertex positions
        wordText.text = fromWord;
        wordText.ForceMeshUpdate();
        Vector3[] fromVerts = CopyUsedVertices(wordText.textInfo.meshInfo[0]);

        // Switch to toWord and capture its vertex positions
        wordText.text = toWord;
        wordText.ForceMeshUpdate();
        Vector3[] toVerts = CopyUsedVertices(wordText.textInfo.meshInfo[0]);

        int maxCount = Mathf.Max(fromVerts.Length, toVerts.Length);
        if (maxCount == 0) return;

        // UpdateGeometry only uploads textInfo.meshInfo[0].vertexCount vertices.
        // If fromWord is longer, its vertexCount > toWord's vertexCount, so the
        // "shrinking" characters would be silently dropped. Fix: restore the
        // longer word as active text so vertexCount == maxCount for the whole run.
        if (fromVerts.Length > toVerts.Length)
        {
            wordText.text = fromWord;
            wordText.ForceMeshUpdate();
        }
        // (If toWord is longer or equal, the mesh is already sized correctly.)

        // Pad shorter array: extra vertices collapse to the last quad's centre,
        // so extra letters appear to grow out of / shrink into the nearest char.
        morphFromVerts = PadToCenter(fromVerts, maxCount);
        morphToVerts   = PadToCenter(toVerts,   maxCount);
        morphMaxCount  = maxCount;

        morphElapsed = 0f;
        morphActive  = true;
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static Vector3[] CopyUsedVertices(TMP_MeshInfo meshInfo)
    {
        int count = meshInfo.vertexCount;
        if (count <= 0) return new Vector3[0];
        Vector3[] copy = new Vector3[count];
        System.Array.Copy(meshInfo.vertices, copy, count);
        return copy;
    }

    private static Vector3[] PadToCenter(Vector3[] verts, int targetLength)
    {
        if (verts.Length >= targetLength) return verts;

        // Anchor = centre of the last visible quad (4 verts per character)
        Vector3 anchor = Vector3.zero;
        if (verts.Length >= 4)
        {
            int end = verts.Length;
            anchor = (verts[end - 4] + verts[end - 3] + verts[end - 2] + verts[end - 1]) * 0.25f;
        }

        Vector3[] padded = new Vector3[targetLength];
        System.Array.Copy(verts, padded, verts.Length);
        for (int i = verts.Length; i < targetLength; i++)
            padded[i] = anchor;

        return padded;
    }
}
