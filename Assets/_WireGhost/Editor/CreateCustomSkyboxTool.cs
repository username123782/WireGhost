#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public static class CreateCustomSkyboxTool
{
    const string MatPath = "Assets/_WireGhost/Materials/WireGhost_Skybox.mat";

    [MenuItem("WireGhost/Tools/Create Custom Skybox")]
    public static void CreateAndApply()
    {
        Shader shader = Shader.Find("Skybox/Procedural");
        if (shader == null)
        {
            Debug.LogError("Could not find 'Skybox/Procedural' shader.");
            return;
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, MatPath);
        }

        // Clean sunset/golden-hour parkour sky (tweak in Inspector anytime)
        mat.SetFloat("_SunDisk", 2f); // High Quality sun
        mat.SetFloat("_SunSize", 0.045f);
        mat.SetFloat("_AtmosphereThickness", 1.35f);
        mat.SetColor("_SkyTint", new Color(0.32f, 0.52f, 0.85f));
        mat.SetColor("_GroundColor", new Color(0.28f, 0.25f, 0.24f));
        mat.SetFloat("_Exposure", 1.25f);

        RenderSettings.skybox = mat;
        DynamicGI.UpdateEnvironment();

        AssetDatabase.SaveAssets();
        Selection.activeObject = mat;
        Debug.Log("Created and applied custom procedural skybox at " + MatPath);
    }
}
#endif
