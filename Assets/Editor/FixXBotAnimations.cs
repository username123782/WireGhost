using UnityEditor;
using UnityEngine;
using System.Linq;

public class FixXBotAnimations
{
    private static readonly string[] LoopClips = {
        "Fast Run", "Left Strafe", "Right Strafe", "Fighting Idle", "Standing Idle"
    };

    [MenuItem("WireGhost/Fix X Bot Animations")]
    public static void FixAll()
    {
        string[] guids = AssetDatabase.FindAssets("t:Model", new[] { "Assets" });
        int count = 0;

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.ToLower().Contains("x bot animations") || !path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
                continue;

            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) continue;

            importer.animationType = ModelImporterAnimationType.Human;
            var clips = importer.defaultClipAnimations;

            if (clips != null && clips.Length > 0)
            {
                bool shouldLoop = LoopClips.Any(name => path.IndexOf(name, System.StringComparison.OrdinalIgnoreCase) >= 0);

                for (int i = 0; i < clips.Length; i++)
                {
                    clips[i].lockRootRotation = true;
                    clips[i].lockRootHeightY = true;
                    clips[i].lockRootPositionXZ = true;
                    clips[i].keepOriginalOrientation = true;
                    clips[i].keepOriginalPositionY = true;
                    clips[i].keepOriginalPositionXZ = true;
                    clips[i].loopTime = shouldLoop;
                }

                importer.clipAnimations = clips;
            }

            importer.SaveAndReimport();
            count++;
        }

        Debug.Log($"[WireGhost] Fixed & baked pose on {count} X Bot FBX files!");
    }
}
