using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Runtime endless roof spawner — clones the playable Roof + LaneWalls seamlessly along Z
public static class SetupCP1EndlessRoof
{
    [MenuItem("WireGhost/CP1/Enable Endless Roof Respawn")]
    public static void Setup()
    {
        var section = GameObject.Find("CP1_Section");
        if (section == null)
        {
            Debug.LogError("[CP1] Could not find 'CP1_Section'.");
            return;
        }

        var roofObj = section.transform.Find("Roof");
        if (roofObj == null)
        {
            Debug.LogError("[CP1] Could not find 'CP1_Section/Roof'.");
            return;
        }

        var old = GameObject.Find("CP1_EndlessRoofSpawner");
        if (old != null) Object.DestroyImmediate(old);

        var spawnerObj = new GameObject("CP1_EndlessRoofSpawner");
        var spawner = spawnerObj.AddComponent<CP1EndlessRoofSpawner>();

        var player = GameObject.Find("KyleRobot");
        if (player != null) spawner.player = player.transform;

        // Build a clean runtime template containing the Roof + its dusty LaneWalls (no obstacles)
        var template = new GameObject("CP1_RoofSegment_Template");
        template.transform.SetParent(spawnerObj.transform, false);

        var roofCopy = Object.Instantiate(roofObj.gameObject, template.transform, true);
        roofCopy.name = "Roof";

        var walls = section.transform.Find("LaneWalls");
        if (walls != null)
        {
            var wallsCopy = Object.Instantiate(walls.gameObject, template.transform, true);
            wallsCopy.name = "LaneWalls";
        }

        // Disable the template in edit/play mode? No—keep it active at Z start or hide it behind the original
        template.SetActive(false);

        spawner.roofTemplate = roofCopy; // uses original Roof's exact length & position as reference
        var renderers = roofObj.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds rb = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) rb.Encapsulate(renderers[i].bounds);
            spawner.segmentLength = Mathf.Max(20f, rb.size.z);
        }

        // Point template directly at the active combined segment so LaneWalls repeat too
        template.SetActive(true);
        spawner.roofTemplate = template;

        EditorSceneManager.MarkSceneDirty(section.scene);
        Debug.Log($"[CP1] Endless roof spawner enabled! Segment length: {spawner.segmentLength:F1}m.");
    }
}

