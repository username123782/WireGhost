using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RebuildSwatSetup
{
    [MenuItem("WireGhost/Rebuild SWAT Character & Scene")]
    public static void RebuildAll()
    {
        const string swatFolder = "Assets/Low Poly Character Series 1_SWAT/Prefabs/Characters";
        const string animSearchFolder = "Assets";
        const string outputFolder = "Assets/_WireGhost/Prefabs";
        const string controllerPath = "Assets/_WireGhost/Prefabs/SwatCopController.controller";
        const string prefabPath = "Assets/_WireGhost/Prefabs/SwatCop.prefab";
        const string scenePath = "Assets/_WireGhost/Scenes/Level1.unity";

        if (!Directory.Exists(outputFolder))
            Directory.CreateDirectory(outputFolder);

        // 1. Load SWAT character prefab
        string[] swatGuids = AssetDatabase.FindAssets("t:Prefab", new[] { swatFolder });
        if (swatGuids.Length == 0)
        {
            Debug.LogError("[RebuildSwatSetup] No SWAT prefabs found in " + swatFolder);
            return;
        }
        string chosenSwatPath = swatGuids
            .Select(AssetDatabase.GUIDToAssetPath)
            .OrderBy(p => p)
            .First();
        GameObject baseSwatPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(chosenSwatPath);

        // 2. Locate Mixamo AnimationClips (Run, Idle, Fall/Jump)
        AnimationClip runClip = FindClipByKeywords(animSearchFolder, new[] { "run", "sprint", "jog" });
        AnimationClip idleClip = FindClipByKeywords(animSearchFolder, new[] { "idle", "breathing", "stand" });
        AnimationClip fallClip = FindClipByKeywords(animSearchFolder, new[] { "fall", "jump", "air" });

        // 3. Build AnimatorController matching DroppedCop.cs ("Speed", "Grounded")
        if (File.Exists(controllerPath))
            AssetDatabase.DeleteAsset(controllerPath);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("Grounded", AnimatorControllerParameterType.Bool);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState fallState = sm.AddState("DropFall");
        fallState.motion = fallClip != null ? fallClip : (idleClip != null ? idleClip : runClip);

        AnimatorState runState = sm.AddState("ChargeRun");
        runState.motion = runClip != null ? runClip : idleClip;

        sm.defaultState = fallState;

        AnimatorStateTransition toRun = fallState.AddTransition(runState);
        toRun.AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
        toRun.hasExitTime = false;
        toRun.duration = 0.12f;

        // 4. Instantiate SWAT, configure Animator, CapsuleCollider, DroppedCop, and URP materials
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(baseSwatPrefab);
        instance.name = "SwatCop";

        Animator anim = instance.GetComponentInChildren<Animator>();
        if (anim == null)
            anim = instance.AddComponent<Animator>();
        anim.runtimeAnimatorController = controller;
        anim.applyRootMotion = false;

        CapsuleCollider col = instance.GetComponent<CapsuleCollider>();
        if (col == null)
            col = instance.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 0.9f, 0f);
        col.radius = 0.35f;
        col.height = 1.8f;
        col.isTrigger = true;

        DroppedCop copScript = instance.GetComponent<DroppedCop>();
        if (copScript == null)
            copScript = instance.AddComponent<DroppedCop>();
        copScript.runTowardPlayerSpeed = 5.5f;
        copScript.hitRadius = 0.9f;
        copScript.contactDamage = 1;

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit != null)
        {
            foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material m in r.sharedMaterials)
                {
                    if (m != null && m.shader != null && m.shader.name == "Standard")
                    {
                        Texture mainTex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                        Color colVal = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                        m.shader = urpLit;
                        if (mainTex != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", mainTex);
                        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", colVal);
                    }
                }
            }
        }

        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
        Object.DestroyImmediate(instance);

        // 5. Wire PoliceHelicopter & SwatCop_Preview inside Level1.unity and save
        if (File.Exists(scenePath))
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            PlayerRunner player = Object.FindFirstObjectByType<PlayerRunner>();

            HelicopterCopDropper dropper = Object.FindFirstObjectByType<HelicopterCopDropper>();
            if (dropper == null)
            {
                string[] heliGuids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Low Poly Helicopters Pack Free" });
                GameObject heliObj;
                if (heliGuids.Length > 0)
                {
                    GameObject heliPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(heliGuids[0]));
                    heliObj = (GameObject)PrefabUtility.InstantiatePrefab(heliPrefab);
                }
                else
                {
                    heliObj = new GameObject("PoliceHelicopter");
                }
                heliObj.name = "PoliceHelicopter";
                heliObj.transform.position = new Vector3(0f, 9.5f, 34f);
                dropper = heliObj.AddComponent<HelicopterCopDropper>();

                var rotors = heliObj.GetComponentsInChildren<Transform>(true)
                    .Where(t => t != heliObj.transform && (t.name.ToLower().Contains("rotor") || t.name.ToLower().Contains("blade")))
                    .ToArray();
                if (rotors.Length > 0)
                    dropper.rotorBlades = rotors;
            }

            dropper.player = player;
            dropper.swatsCopPrefab = savedPrefab;

            GameObject existingSceneCop = GameObject.Find("SwatCop_Preview");
            if (existingSceneCop != null)
                Object.DestroyImmediate(existingSceneCop);

            GameObject sceneCop = (GameObject)PrefabUtility.InstantiatePrefab(savedPrefab);
            sceneCop.name = "SwatCop_Preview";
            Vector3 basePos = player != null ? player.transform.position : Vector3.zero;
            sceneCop.transform.position = new Vector3(0f, basePos.y, basePos.z + 18f);
            sceneCop.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[RebuildSwatSetup] Rebuilt SwatCop.prefab, SwatCopController.controller, and wired Level1.unity!");
    }

    private static AnimationClip FindClipByKeywords(string folder, string[] keywords)
    {
        string[] guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { folder });
        foreach (string kw in keywords)
        {
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.ToLower().Contains("preview")) continue;
                Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
                foreach (Object obj in assets)
                {
                    if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__") && clip.name.ToLower().Contains(kw))
                        return clip;
                }
            }
        }
        return null;
    }
}
