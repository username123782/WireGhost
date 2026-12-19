using System.Text;
using UnityEditor;
using UnityEngine;

public static class DumpObstaclesSettings
{
    [MenuItem("WireGhost/CP1/Dump Obstacles Settings")]
    public static void Dump()
    {
        var obstacles = GameObject.Find("Obstacles");
        if (obstacles == null)
        {
            Debug.LogError("[Dump] Could not find 'Obstacles' GameObject in the active scene.");
            return;
        }

        var sb = new StringBuilder();
        sb.AppendLine($"=== Obstacles Hierarchy ({obstacles.transform.childCount} children) ===");

        foreach (Transform child in obstacles.transform)
        {
            sb.AppendLine($"\n[{child.name}] active={child.gameObject.activeSelf} tag={child.tag} layer={LayerMask.LayerToName(child.gameObject.layer)}");
            sb.AppendLine($"  Transform: pos={child.localPosition} | rot={child.localEulerAngles} | scale={child.localScale}");

            var col = child.GetComponent<Collider>();
            if (col != null)
            {
                string extra = "";
                if (col is BoxCollider bc) extra = $" center={bc.center} size={bc.size}";
                else if (col is CapsuleCollider cc) extra = $" center={cc.center} r={cc.radius} h={cc.height}";
                else if (col is SphereCollider sc) extra = $" center={sc.center} r={sc.radius}";
                sb.AppendLine($"  Collider ({col.GetType().Name}): isTrigger={col.isTrigger} enabled={col.enabled}{extra}");
            }

            var obs = child.GetComponent<Obstacle>();
            if (obs != null)
                sb.AppendLine($"  Obstacle: damage={obs.damage}");

            var pz = child.GetComponent<ParkourZone>();
            if (pz != null)
                sb.AppendLine($"  ParkourZone: actionType={pz.actionType} useQTE={pz.useQTE}");
        }

        Debug.Log(sb.ToString());
    }
}
