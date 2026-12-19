using UnityEditor;
using UnityEngine;

public static class BuildVaultBox
{
    private const string OutputPath = "Assets/_WireGhost/Prefabs/CP1_Obstacles/CP1_BuildingVaultBox.prefab";

    [MenuItem("WireGhost/CP1/Build Building Vault Box Prefab")]
    public static void Build()
    {
        var root = new GameObject("CP1_BuildingVaultBox");

        // Box visual (~1.1 m tall vault box between two connected roofs)
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = "VaultBoxMesh";
        box.transform.SetParent(root.transform, false);
        box.transform.localPosition = new Vector3(0f, 0.55f, 0f);
        box.transform.localScale = new Vector3(9.4f, 1.1f, 1.2f);
        Object.DestroyImmediate(box.GetComponent<Collider>());

        // Solid collider on the box
        var solidCol = root.AddComponent<BoxCollider>();
        solidCol.center = new Vector3(0f, 0.55f, 0f);
        solidCol.size = new Vector3(9.4f, 1.1f, 1.2f);

        // Trigger zone slightly in front of the box (for 11 m/s approach)
        var triggerGo = new GameObject("VaultTrigger");
        triggerGo.transform.SetParent(root.transform, false);
        triggerGo.transform.localPosition = new Vector3(0f, 0.8f, -1.6f);

        var triggerCol = triggerGo.AddComponent<BoxCollider>();
        triggerCol.isTrigger = true;
        triggerCol.size = new Vector3(9.4f, 1.6f, 1.2f);

        // Attach and configure ParkourZone on VaultTrigger
        var zone = triggerGo.AddComponent<ParkourZone>();
        zone.actionType = ParkourActionType.BarrierVault;
        zone.vaultBoostY = 6.5f;
        zone.vaultBoostZ = 6.0f;
        zone.vaultDuration = 0.55f;

        PrefabUtility.SaveAsPrefabAsset(root, OutputPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[CP1] Created {OutputPath} with ParkourZone (BarrierVault: Y=6.5, Z=6.0, Dur=0.55)");
    }
}
