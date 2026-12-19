using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class DumpCourseHierarchy
{
    [MenuItem("WireGhost/Debug/Dump Course Hierarchy")]
    public static void Run()
    {
        var sb = new StringBuilder();
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            Dump(root.transform, 0, sb);
        string path = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Desktop), "WG_hierarchy.txt");
        File.WriteAllText(path, sb.ToString());
        Debug.Log("[Dump] Hierarchy written to " + path);
    }

    static void Dump(Transform t, int depth, StringBuilder sb)
    {
        string comps = "";
        foreach (Component c in t.GetComponents<Component>())
        {
            if (c == null) { comps += " <<MISSING SCRIPT>>"; continue; }
            if (c is Transform || c is MeshFilter || c is MeshRenderer) continue;
            comps += " " + c.GetType().Name;
        }
        sb.AppendLine(new string(' ', depth * 2) + t.name + (t.gameObject.activeSelf ? "" : " (off)") +
                      "  pos=" + t.position.ToString("F1") + " scale=" + t.lossyScale.ToString("F1") + comps);
        if (depth >= 3)
        {
            if (t.childCount > 0) sb.AppendLine(new string(' ', depth * 2 + 2) + "... " + t.childCount + " children");
            return;
        }
        int shown = 0;
        foreach (Transform c in t)
        {
            if (shown++ >= 40) { sb.AppendLine(new string(' ', depth * 2 + 2) + "... more children"); break; }
            Dump(c, depth + 1, sb);
        }
    }
}