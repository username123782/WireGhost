using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class RemoveVaultOverBoxAnimator
{
    const string ControllerPath = "Assets/Starter Assets/Runtime/ThirdPersonController/Character/Animations/StarterAssetsThirdPerson.controller";
    const string BackupPath = "Assets/_WireGhost/StarterAssetsThirdPerson_BACKUP.controller";

    [MenuItem("WireGhost/Animator/Remove Vault Over Box")]
    public static void Run()
    {
        var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (c == null)
        {
            Debug.LogError("[Animator] Controller not found at " + ControllerPath);
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(BackupPath) == null)
            AssetDatabase.CopyAsset(ControllerPath, BackupPath);

        int removedStates = 0;
        foreach (var layer in c.layers)
            removedStates += RemoveFrom(layer.stateMachine);

        int removedParams = 0;
        for (int i = c.parameters.Length - 1; i >= 0; i--)
        {
            if (c.parameters[i].name == "HighJump")
            {
                c.RemoveParameter(i);
                removedParams++;
            }
        }

        EditorUtility.SetDirty(c);
        AssetDatabase.SaveAssets();
        Debug.Log("[Animator] Removed states: " + removedStates + ", removed HighJump parameter: " + removedParams + ". Backup: " + BackupPath);
    }

    static int RemoveFrom(AnimatorStateMachine sm)
    {
        int count = 0;
        foreach (var child in sm.states)
        {
            AnimatorState target = child.state;
            if (target == null || target.name != "Vault Over Box") continue;

            foreach (var t in sm.anyStateTransitions)
                if (t.destinationState == target)
                    sm.RemoveAnyStateTransition(t);

            foreach (var other in sm.states)
            {
                foreach (var t in other.state.transitions)
                    if (t.destinationState == target)
                        other.state.RemoveTransition(t);
            }

            sm.RemoveState(target);
            count++;
        }

        foreach (var sub in sm.stateMachines)
            count += RemoveFrom(sub.stateMachine);

        return count;
    }
}
