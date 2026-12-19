using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

// =====================================================================================
//  WireGhost > Dump > Prefab Sizes (to Desktop)
//
//  PowerShell cannot read the size of a 3D model, so this runs inside Unity instead.
//  It measures every prefab in the packs we may use as obstacles, buildings and billboards
//  and writes  Desktop\WG_prefab_sizes.txt  with:
//      size (X x Y x Z in meters), how far the bottom sits below/above the pivot,
//      colliders, root components, triangle count and a suggested role.
//
//  Role rules (the runner jumps ~1.6 m high and slides under ~0.85 m):
//      JUMP        height 0.40 - 1.15 m   (can be hopped over)
//      LANE BLOCK  height 1.60 - 3.20 m   (player must change lane)
//      GRAY ZONE   height 1.15 - 1.60 m   (too tall to jump, too short to need a lane change)
//      DECOR       under 0.40 m or over 3.2 m (use as set dressing, not as an obstacle)
//  A SLIDE obstacle needs a gap to pass under, which a size cannot tell, so slide gates
//  are marked "check by eye" when the prefab is wide and has a thin top.
//
//  Put this file in:  Assets/_WireGhost/Editor/
// =====================================================================================
public static class DumpPrefabSizes
{
    static readonly string[] Folders =
    {
        "Assets/Industrial Props/Prefabs",
        "Assets/Low Poly Simple Urban City 3D Asset Pack/Prefabs/Props",
        "Assets/Low Poly Simple Urban City 3D Asset Pack/Prefabs/Buildings",
        "Assets/Low Poly Simple Urban City 3D Asset Pack/Prefabs/Vehicles",
        "Assets/ithappy/Cartoon_City_Free/Prefabs/Props",
        "Assets/ithappy/Cartoon_City_Free/Prefabs/Buildings",
        "Assets/ithappy/Cartoon_City_Free/Prefabs/Billboards",
        "Assets/ithappy/Cartoon_City_Free/Prefabs/Cars",
        "Assets/MarpaStudio/Built-In/Prefab",
        "Assets/Buildings Models/Prefabs",
        "Assets/Resources/Obstacles",
        "Assets/CornicheBillboards",
        "Assets/_WireGhost/Prefabs",
        "Assets/Police Car & Helicopter/Prefabs",
        "Assets/Low Poly Helicopters Pack Free/Prefabs",
    };

    [MenuItem("WireGhost/Dump/Prefab Sizes (to Desktop)")]
    public static void Run()
    {
        List<string> folders = new List<string>();
        for (int i = 0; i < Folders.Length; i++)
        {
            if (AssetDatabase.IsValidFolder(Folders[i])) folders.Add(Folders[i]);
            else Debug.LogWarning("[PrefabSizes] Folder not found, skipped: " + Folders[i]);
        }

        string[] guids = AssetDatabase.FindAssets("t:Prefab", folders.ToArray());
        List<string> paths = new List<string>();
        for (int i = 0; i < guids.Length; i++)
        {
            string p = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (p.Contains("Wheel")) continue;           // car wheels are separate prefabs
            paths.Add(p);
        }
        paths.Sort();

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("WireGhost prefab sizes   (" + paths.Count + " prefabs)");
        sb.AppendLine("columns: path | size X x Y x Z (m) | bottom offset from pivot (m) | colliders | root components | triangles | suggested role");
        sb.AppendLine();

        for (int i = 0; i < paths.Count; i++)
        {
            if (i % 25 == 0)
                EditorUtility.DisplayProgressBar("Measuring prefabs", paths[i], (float)i / paths.Count);

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
            if (prefab == null) continue;

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (inst == null) continue;
            inst.transform.position = Vector3.zero;
            inst.transform.rotation = Quaternion.identity;

            sb.AppendLine(Describe(paths[i], inst));
            Object.DestroyImmediate(inst);
        }
        EditorUtility.ClearProgressBar();

        string file = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Desktop), "WG_prefab_sizes.txt");
        File.WriteAllText(file, sb.ToString());
        Debug.Log("[PrefabSizes] Wrote " + paths.Count + " prefabs to " + file);
    }

    static string Describe(string path, GameObject inst)
    {
        Renderer[] rends = inst.GetComponentsInChildren<Renderer>(true);
        if (rends.Length == 0)
            return path + " | no renderers";

        Bounds b = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);

        // triangles
        int tris = 0;
        MeshFilter[] mfs = inst.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < mfs.Length; i++)
        {
            Mesh m = mfs[i].sharedMesh;
            if (m == null) continue;
            for (int s = 0; s < m.subMeshCount; s++) tris += (int)(m.GetIndexCount(s) / 3);
        }
        SkinnedMeshRenderer[] sks = inst.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < sks.Length; i++)
        {
            Mesh m = sks[i].sharedMesh;
            if (m == null) continue;
            for (int s = 0; s < m.subMeshCount; s++) tris += (int)(m.GetIndexCount(s) / 3);
        }

        // colliders
        Collider[] cols = inst.GetComponentsInChildren<Collider>(true);
        int box = 0, mesh = 0, cap = 0, sph = 0, trig = 0;
        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i] is BoxCollider) box++;
            else if (cols[i] is MeshCollider) mesh++;
            else if (cols[i] is CapsuleCollider) cap++;
            else if (cols[i] is SphereCollider) sph++;
            if (cols[i].isTrigger) trig++;
        }
        string colText = cols.Length == 0
            ? "none"
            : "box" + box + " mesh" + mesh + " capsule" + cap + " sphere" + sph + (trig > 0 ? " (trigger" + trig + ")" : "");

        // components on the root (besides Transform)
        Component[] comps = inst.GetComponents<Component>();
        List<string> names = new List<string>();
        for (int i = 0; i < comps.Length; i++)
        {
            if (comps[i] == null) { names.Add("MISSING-SCRIPT"); continue; }
            if (comps[i] is Transform) continue;
            names.Add(comps[i].GetType().Name);
        }
        string compText = names.Count == 0 ? "-" : string.Join(",", names.ToArray());

        return path
            + " | " + b.size.x.ToString("F2") + " x " + b.size.y.ToString("F2") + " x " + b.size.z.ToString("F2")
            + " | " + b.min.y.ToString("F2")
            + " | " + colText
            + " | " + compText
            + " | " + tris
            + " | " + Role(path, b.size);
    }

    static string Role(string path, Vector3 size)
    {
        string lower = path.ToLowerInvariant();
        if (lower.Contains("/roads/") || lower.Contains("sidewalk") || lower.Contains("/vegetation/")) return "DECOR (ground / plants)";
        if (lower.Contains("/buildings/") || lower.Contains("building") || lower.Contains("tower")) return "BUILDING (side city, height " + size.y.ToString("F1") + " m)";
        if (lower.Contains("billboard") || lower.Contains("signboard")) return "BILLBOARD (side city)";
        if (lower.Contains("/vehicles/") || lower.Contains("/cars/")) return "VEHICLE (right-side traffic, or a lane block if placed on a roof)";

        float h = size.y;
        float w = Mathf.Max(size.x, size.z);
        if (h < 0.40f) return "DECOR (too low)";
        if (h <= 1.15f)
        {
            if (w > 4.2f) return "JUMP (wide: needs a long hop)";
            return "JUMP";
        }
        if (h < 1.60f) return "GRAY ZONE (use as lane block only)";
        if (h <= 3.20f)
        {
            if (w >= 3.0f && h <= 2.4f) return "LANE BLOCK (wide) / SLIDE gate if there is a gap: check by eye";
            return "LANE BLOCK";
        }
        return "DECOR (too tall)";
    }
}
