using System.Collections.Generic;
using UnityEngine;

public class CP1EndlessRoofSpawner : MonoBehaviour
{
    public Transform player;
    public GameObject roofTemplate;
    public float segmentLength = 230f;
    public float spawnAheadZ = 220f;
    public float recycleBehindZ = 60f;

    private float nextZ = 0f;
    private readonly List<GameObject> activeSegments = new List<GameObject>();

    private void Start()
    {
        if (player == null)
        {
            var p = GameObject.Find("KyleRobot");
            if (p != null) player = p.transform;
        }
        if (roofTemplate == null) return;

        // Measure the template's exact end Z while active, then turn it OFF so it never spawns under you
        bool wasActive = roofTemplate.activeSelf;
        roofTemplate.SetActive(true);
        Bounds tb = GetBounds(roofTemplate);
        segmentLength = Mathf.Max(20f, tb.size.z);
        nextZ = tb.max.z;
        roofTemplate.SetActive(false);

        FillAhead();
    }

    private void Update()
    {
        if (player == null || roofTemplate == null) return;
        FillAhead();

        for (int i = activeSegments.Count - 1; i >= 0; i--)
        {
            var seg = activeSegments[i];
            if (seg == null)
            {
                activeSegments.RemoveAt(i);
                continue;
            }
            if (GetBounds(seg).max.z < player.position.z - recycleBehindZ)
            {
                Destroy(seg);
                activeSegments.RemoveAt(i);
            }
        }
    }

    private void FillAhead()
    {
        while (nextZ < player.position.z + spawnAheadZ)
        {
            var seg = Instantiate(roofTemplate, transform);
            seg.SetActive(true);
            seg.name = $"EndlessRoof_{Mathf.RoundToInt(nextZ)}";

            Bounds sb = GetBounds(seg);
            seg.transform.position += Vector3.forward * (nextZ - sb.min.z);

            activeSegments.Add(seg);
            nextZ += segmentLength;
        }
    }

    private static Bounds GetBounds(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one);
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b;
    }
}
