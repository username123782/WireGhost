using System.Collections.Generic;
using UnityEngine;

public class CP1FrontLineSpawner : MonoBehaviour
{
    public Transform player;
    public GameObject[] buildingPrefabs;
    public GameObject[] billboardPrefabs;

    public float roofMinX = -4.5f;
    public float roofTopY = 0f;
    public float spawnAheadZ = 180f;
    public float recycleBehindZ = 35f;
    public float buildingScale = 1.12f;
    public float billboardScale = 3.5f;
    public float billboardHeightMultiplier = 1.2f;  // taller than wide
    public float boardWidthMultiplier = 1.35f;      // sign/frame above the legs wider than the legs
    public float roofPadding = 1.2f;

    [Header("Roof contact")]
    public bool measureRoofWithRays = true;   // find the REAL roof with rays instead of guessing
    public float billboardSink = 0.03f;       // billboard base goes this far into the roof (m)

    private float nextZ = -20f;
    private int bIdx = 0;
    private int bbIdx = 0;
    private readonly List<(GameObject bldg, GameObject bb)> active = new List<(GameObject, GameObject)>();
    private static readonly RaycastHit[] hitBuf = new RaycastHit[24];

    private void Start()
    {
        if (player == null)
        {
            var p = GameObject.Find("KyleRobot");
            if (p != null) player = p.transform;
        }
        if (player != null)
            nextZ = player.position.z - 20f;

        FillAhead();
    }

    private void Update()
    {
        if (player == null) return;
        FillAhead();

        for (int i = active.Count - 1; i >= 0; i--)
        {
            var pair = active[i];
            if (pair.bldg != null && pair.bldg.transform.position.z < player.position.z - recycleBehindZ)
            {
                Destroy(pair.bldg);
                if (pair.bb != null) Destroy(pair.bb);
                active.RemoveAt(i);
            }
        }
    }

    private void FillAhead()
    {
        if (player == null || buildingPrefabs == null || buildingPrefabs.Length == 0) return;

        while (nextZ < player.position.z + spawnAheadZ)
        {
            // 1. Spawn the billboard first
            GameObject bb = null;
            Bounds bbBounds = new Bounds(Vector3.zero, new Vector3(4f, 4f, 2f));
            if (billboardPrefabs != null && billboardPrefabs.Length > 0)
            {
                var bbPrefab = billboardPrefabs[bbIdx % billboardPrefabs.Length];
                bb = Instantiate(bbPrefab, new Vector3(roofMinX - 5f, roofTopY + 1f, nextZ), Quaternion.Euler(0f, 0f, 0f), transform);
                bb.transform.localScale = new Vector3(
                    billboardScale,
                    billboardScale * billboardHeightMultiplier,
                    billboardScale
                );

                foreach (var c in bb.GetComponentsInChildren<Collider>()) Destroy(c);

                // Widen the part above the two legs (board/sign/frame) relative to the legs
                Bounds baseBounds = GetExactVertexBounds(bb);
                float midY = baseBounds.min.y + (baseBounds.size.y * 0.45f);
                foreach (var rend in bb.GetComponentsInChildren<Renderer>())
                {
                    if (rend.transform == bb.transform) continue;
                    string n = rend.name.ToLowerInvariant();
                    bool isLeg = n.Contains("leg") || n.Contains("pole") || n.Contains("pillar") || n.Contains("stand") || n.Contains("support");
                    bool isUpper = rend.bounds.center.y >= midY;

                    if (!isLeg && isUpper)
                    {
                        Vector3 ls = rend.transform.localScale;
                        rend.transform.localScale = new Vector3(ls.x * boardWidthMultiplier, ls.y, ls.z * boardWidthMultiplier);
                    }
                }

                // Double-sided URP/Unlit so artwork never turns black
                var unlit = Shader.Find("Universal Render Pipeline/Unlit");
                if (unlit != null)
                {
                    foreach (var rend in bb.GetComponentsInChildren<Renderer>())
                    {
                        var mats = rend.materials;
                        for (int m = 0; m < mats.Length; m++)
                        {
                            var mat = mats[m];
                            if (mat == null) continue;
                            Texture tex = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
                            if (tex == null && mat.HasProperty("_MainTex")) tex = mat.GetTexture("_MainTex");
                            if (tex != null)
                            {
                                mat.shader = unlit;
                                mat.SetTexture("_BaseMap", tex);
                                mat.SetColor("_BaseColor", Color.white);
                                mat.SetFloat("_Cull", 0f);
                            }
                        }
                        rend.materials = mats;
                    }
                }

                bbBounds = GetExactVertexBounds(bb);
                bbIdx++;
            }

            // 2. Spawn the building and scale its X/Z footprint to comfortably fit the billboard
            var bPrefab = buildingPrefabs[bIdx % buildingPrefabs.Length];
            var bldg = Instantiate(bPrefab, new Vector3(roofMinX - 15f, -12f, nextZ), Quaternion.Euler(0f, 90f, 0f), transform);
            bldg.transform.localScale = Vector3.one * buildingScale;

            Bounds bRaw = GetBounds(bldg);
            float targetWidthX = Mathf.Max(bRaw.size.x, bbBounds.size.x + roofPadding);
            float targetDepthZ = Mathf.Max(bRaw.size.z, bbBounds.size.z + roofPadding);

            // Building is rotated 90 deg on Y: local X maps to world Z and local Z maps to world X
            Vector3 s = bldg.transform.localScale;
            float scaleFactorX = targetWidthX / Mathf.Max(0.01f, bRaw.size.x);
            float scaleFactorZ = targetDepthZ / Mathf.Max(0.01f, bRaw.size.z);
            bldg.transform.localScale = new Vector3(s.x * scaleFactorZ, s.y, s.z * scaleFactorX);

            // Align building top level with your track and pull near edge 0.5 m from roofMinX
            Bounds b = GetBounds(bldg);
            float shiftY = (roofTopY + 1.0f) - b.max.y;
            float shiftX = (roofMinX - 0.5f) - b.max.x;
            float shiftZ = nextZ - b.min.z;
            bldg.transform.position += new Vector3(shiftX, shiftY, shiftZ);

            // 3. Put the billboard on the REAL roof
            b = GetBounds(bldg);
            float depthZ = Mathf.Max(4f, b.size.z);
            if (bb != null)
            {
                bbBounds = GetExactVertexBounds(bb);
                float roofY = MeasureRoofY(bldg, b.max.y - 0.35f);
                float bbShiftX = b.max.x - bbBounds.max.x - 0.1f;
                float bbShiftZ = b.center.z - bbBounds.center.z;
                float bbShiftY = (roofY - billboardSink) - bbBounds.min.y;
                bb.transform.position += new Vector3(bbShiftX, bbShiftY, bbShiftZ);
            }

            active.Add((bldg, bb));
            nextZ += depthZ;
            bIdx++;
        }
    }

    // Shoots rays straight down over the building and returns the height of the highest FLAT area
    // that is big enough to be a roof (so antennas, tanks and chimneys are ignored).
    private float MeasureRoofY(GameObject bldg, float fallback)
    {
        if (!measureRoofWithRays) return fallback;

        var temp = new List<Collider>();
        if (bldg.GetComponentsInChildren<Collider>().Length == 0)
        {
            foreach (var mf in bldg.GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh != null) temp.Add(mf.gameObject.AddComponent<MeshCollider>());
        }
        Physics.SyncTransforms();

        Bounds b = GetBounds(bldg);
        const float step = 1.25f;
        int nx = Mathf.CeilToInt(b.size.x / step) + 1;
        int nz = Mathf.CeilToInt(b.size.z / step) + 1;
        float startY = b.max.y + 2f;
        float dist = b.size.y + 4f;

        var counts = new Dictionary<int, int>();
        var sums = new Dictionary<int, float>();
        for (int ix = 0; ix < nx; ix++)
        {
            for (int iz = 0; iz < nz; iz++)
            {
                Vector3 o = new Vector3(b.min.x + ix * step, startY, b.min.z + iz * step);
                int n = Physics.RaycastNonAlloc(o, Vector3.down, hitBuf, dist, ~0, QueryTriggerInteraction.Ignore);
                bool found = false;
                float y = 0f, ny = 0f;
                for (int i = 0; i < n; i++)
                {
                    if (!hitBuf[i].collider.transform.IsChildOf(bldg.transform)) continue;
                    if (!found || hitBuf[i].point.y > y) { found = true; y = hitBuf[i].point.y; ny = hitBuf[i].normal.y; }
                }
                if (!found || ny < 0.9f) continue;
                int key = Mathf.RoundToInt(y / 0.1f);
                int c; counts.TryGetValue(key, out c); counts[key] = c + 1;
                float sm; sums.TryGetValue(key, out sm); sums[key] = sm + y;
            }
        }

        foreach (var c in temp) if (c != null) Destroy(c);

        int bestKey = int.MinValue;
        foreach (var kv in counts)
        {
            int lo, hi;
            counts.TryGetValue(kv.Key - 1, out lo);
            counts.TryGetValue(kv.Key + 1, out hi);
            if (kv.Value + lo + hi >= 6 && kv.Key > bestKey) bestKey = kv.Key;
        }
        if (bestKey == int.MinValue) return fallback;

        float total = 0f; int num = 0;
        for (int k = bestKey - 1; k <= bestKey + 1; k++)
        {
            int c; float sm;
            if (counts.TryGetValue(k, out c)) { counts.TryGetValue(k, out c); sums.TryGetValue(k, out sm); total += sm; num += c; }
        }
        return num > 0 ? total / num : fallback;
    }

    private static Bounds GetExactVertexBounds(GameObject go)
    {
        Bounds b = new Bounds();
        bool hasAny = false;
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
        {
            var mesh = mf.sharedMesh;
            if (mesh == null || !mesh.isReadable) continue;
            var verts = mesh.vertices;
            Transform t = mf.transform;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 wp = t.TransformPoint(verts[i]);
                if (!hasAny) { b = new Bounds(wp, Vector3.zero); hasAny = true; }
                else b.Encapsulate(wp);
            }
        }
        return hasAny ? b : GetBounds(go);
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