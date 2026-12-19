using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SnapBillboardsToRoofs
{
    const float Step = 0.75f;          // spacing of the roof sample grid (m)
    const float FlatNormalY = 0.9f;    // a surface counts as flat roof if it faces up this much
    const float LevelTolerance = 0.12f;
    const int MinRoofSamples = 10;     // a roof level needs this many grid hits (about 5 m2)
    const float Sink = 0.03f;          // billboard base goes this far into the roof
    const float FootprintFill = 0.75f; // share of the billboard footprint that must sit on the roof level

    class Roof
    {
        public Bounds b;
        public int nx, nz;
        public float level;
        public bool ok;
        public HashSet<Vector2Int> cells = new HashSet<Vector2Int>();
    }

    [MenuItem("WireGhost/CP1/Snap Billboards To Roofs")]
    public static void Run() { Snap(); }

    public static void Snap()
    {
        try { DoSnap(); }
        catch (System.Exception e) { Debug.LogException(e); }
    }

    static void DoSnap()
    {
        Transform buildingsRoot = FindInScene("LeftBuildings");
        Transform boardsRoot = FindInScene("LeftBillboards");
        if (buildingsRoot == null || boardsRoot == null)
        {
            Debug.LogError("[Snap] Could not find 'LeftBuildings' and 'LeftBillboards' in the open scene.");
            return;
        }

        var buildings = new List<Transform>();
        foreach (Transform c in buildingsRoot) buildings.Add(c);

        // buildings without colliders get temporary ones, removed again at the end
        var temp = new List<Component>();
        foreach (Transform bt in buildings)
        {
            if (bt.GetComponentsInChildren<Collider>(true).Length > 0) continue;
            foreach (MeshFilter mf in bt.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null) temp.Add(mf.gameObject.AddComponent<MeshCollider>());
        }
        Physics.SyncTransforms();

        var roofs = new Dictionary<Transform, Roof>();
        foreach (Transform bt in buildings) roofs[bt] = Analyze(bt);

        int moved = 0, skipped = 0;
        Undo.IncrementCurrentGroup();
        foreach (Transform board in boardsRoot)
        {
            Bounds bb = WorldBounds(board.gameObject);
            Transform bldg = PickBuilding(buildings, roofs, bb);
            Vector2 spot;
            if (bldg == null || !FindSpot(roofs[bldg], bb, out spot))
            {
                Debug.LogWarning("[Snap] No roof found for billboard '" + board.name + "' - left where it was.");
                skipped++;
                continue;
            }
            Roof r = roofs[bldg];
            Undo.RecordObject(board, "Snap billboard to roof");
            board.position += new Vector3(spot.x - bb.center.x, 0f, spot.y - bb.center.z);
            bb = WorldBounds(board.gameObject);
            board.position += Vector3.up * ((r.level - Sink) - bb.min.y);
            moved++;
        }

        foreach (Component c in temp)
            if (c != null) Object.DestroyImmediate(c);

        if (!boardsRoot.gameObject.activeSelf)
        {
            Undo.RecordObject(boardsRoot.gameObject, "Show billboards");
            boardsRoot.gameObject.SetActive(true);
            Debug.Log("[Snap] 'LeftBillboards' was switched off - switched it on.");
        }
        EditorSceneManager.MarkSceneDirty(boardsRoot.gameObject.scene);
        Debug.Log("[Snap] Billboards snapped to roofs: " + moved + "   skipped: " + skipped + "   buildings scanned: " + buildings.Count);
    }

    static Roof Analyze(Transform bldg)
    {
        var r = new Roof();
        r.b = WorldBounds(bldg.gameObject);
        if (r.b.size.sqrMagnitude < 0.01f) return r;
        r.nx = Mathf.CeilToInt(r.b.size.x / Step) + 1;
        r.nz = Mathf.CeilToInt(r.b.size.z / Step) + 1;
        float startY = r.b.max.y + 2f;
        float dist = r.b.size.y + 4f;

        var hitY = new Dictionary<Vector2Int, float>();
        var count = new Dictionary<int, int>();
        for (int ix = 0; ix < r.nx; ix++)
        {
            for (int iz = 0; iz < r.nz; iz++)
            {
                Vector3 o = new Vector3(r.b.min.x + ix * Step, startY, r.b.min.z + iz * Step);
                RaycastHit[] hits = Physics.RaycastAll(o, Vector3.down, dist, ~0, QueryTriggerInteraction.Ignore);
                bool found = false;
                float y = 0f, ny = 0f;
                for (int i = 0; i < hits.Length; i++)
                {
                    if (!hits[i].collider.transform.IsChildOf(bldg)) continue;
                    if (!found || hits[i].point.y > y) { found = true; y = hits[i].point.y; ny = hits[i].normal.y; }
                }
                if (!found || ny < FlatNormalY) continue;
                hitY[new Vector2Int(ix, iz)] = y;
                int key = Mathf.RoundToInt(y / 0.1f);
                int n;
                count.TryGetValue(key, out n);
                count[key] = n + 1;
            }
        }
        if (hitY.Count == 0) return r;

        // roof level = the HIGHEST level with enough flat area (skips antennas, tanks, parapet tops)
        int bestKey = int.MinValue, bestCount = -1, fallbackKey = 0, fallbackCount = -1;
        foreach (var kv in count)
        {
            int below, above;
            count.TryGetValue(kv.Key - 1, out below);
            count.TryGetValue(kv.Key + 1, out above);
            int merged = kv.Value + below + above;
            if (merged > fallbackCount) { fallbackCount = merged; fallbackKey = kv.Key; }
            if (merged >= MinRoofSamples && kv.Key > bestKey) { bestKey = kv.Key; bestCount = merged; }
        }
        int chosen = bestCount >= 0 ? bestKey : fallbackKey;
        float approx = chosen * 0.1f;
        float sum = 0f;
        int num = 0;
        foreach (var kv in hitY)
            if (Mathf.Abs(kv.Value - approx) <= LevelTolerance) { sum += kv.Value; num++; }
        r.level = num > 0 ? sum / num : approx;
        foreach (var kv in hitY)
            if (Mathf.Abs(kv.Value - r.level) <= LevelTolerance) r.cells.Add(kv.Key);
        r.ok = r.cells.Count > 0;
        return r;
    }

    static Transform PickBuilding(List<Transform> buildings, Dictionary<Transform, Roof> roofs, Bounds bb)
    {
        Transform best = null;
        float bestScore = float.MaxValue;
        Vector2 p = new Vector2(bb.center.x, bb.center.z);
        foreach (Transform t in buildings)
        {
            Roof r = roofs[t];
            if (!r.ok) continue;
            float dx = Mathf.Max(r.b.min.x - p.x, 0f, p.x - r.b.max.x);
            float dz = Mathf.Max(r.b.min.z - p.y, 0f, p.y - r.b.max.z);
            float score = (dx * dx + dz * dz) * 1000f + Mathf.Abs(bb.min.y - r.level);
            if (score < bestScore) { bestScore = score; best = t; }
        }
        return best;
    }

    static bool FindSpot(Roof r, Bounds bb, out Vector2 spot)
    {
        float hx = bb.extents.x, hz = bb.extents.z;
        Vector2 pref = new Vector2(bb.center.x, bb.center.z);
        float bestD = float.MaxValue, fbD = float.MaxValue;
        Vector2 best = pref, fb = pref;
        bool found = false, fbFound = false;
        foreach (Vector2Int c in r.cells)
        {
            Vector2 p = new Vector2(r.b.min.x + c.x * Step, r.b.min.z + c.y * Step);
            float d = (p - pref).sqrMagnitude;
            if (d < fbD) { fbD = d; fb = p; fbFound = true; }
            if (d >= bestD) continue;
            if (FootprintOnRoof(r, p, hx, hz)) { bestD = d; best = p; found = true; }
        }
        spot = found ? best : fb;
        return found || fbFound;
    }

    static bool FootprintOnRoof(Roof r, Vector2 p, float hx, float hz)
    {
        int ix0 = Mathf.CeilToInt((p.x - hx - r.b.min.x) / Step);
        int ix1 = Mathf.FloorToInt((p.x + hx - r.b.min.x) / Step);
        int iz0 = Mathf.CeilToInt((p.y - hz - r.b.min.z) / Step);
        int iz1 = Mathf.FloorToInt((p.y + hz - r.b.min.z) / Step);
        int total = 0, onRoof = 0;
        for (int ix = ix0; ix <= ix1; ix++)
        {
            for (int iz = iz0; iz <= iz1; iz++)
            {
                total++;
                if (r.cells.Contains(new Vector2Int(ix, iz))) onRoof++;
            }
        }
        return total == 0 || onRoof >= total * FootprintFill;
    }

    // works for switched-off objects too (Renderer.bounds does not)
    static Bounds WorldBounds(GameObject go)
    {
        bool has = false;
        Bounds b = new Bounds(go.transform.position, Vector3.zero);
        foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            Bounds lb = mf.sharedMesh.bounds;
            Matrix4x4 m = mf.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = lb.center + Vector3.Scale(lb.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector3 w = m.MultiplyPoint3x4(corner);
                if (!has) { b = new Bounds(w, Vector3.zero); has = true; } else b.Encapsulate(w);
            }
        }
        return b;
    }

    // GameObject.Find ignores switched-off objects, so search everything in the open scene
    static Transform FindInScene(string objName)
    {
        foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (t.name != objName) continue;
            if (EditorUtility.IsPersistent(t)) continue;
            if (!t.gameObject.scene.IsValid() || !t.gameObject.scene.isLoaded) continue;
            return t;
        }
        return null;
    }
}