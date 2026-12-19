using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class ExportAnimatorReport
{
    [MenuItem("WireGhost/Export/Write Animator Report")]
    public static void Run()
    {
        var sb = new StringBuilder();

        foreach (var guid in AssetDatabase.FindAssets("t:AnimatorController"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.Contains("StarterAssetsThirdPerson") && !path.Contains("_WireGhost")) continue;
            var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (c == null) continue;

            sb.AppendLine("##### " + path);
            sb.AppendLine("PARAMETERS");
            foreach (var p in c.parameters) sb.AppendLine("  " + p.name + " (" + p.type + ")");
            foreach (var layer in c.layers)
            {
                sb.AppendLine("LAYER " + layer.name + " weight=" + layer.defaultWeight);
                DumpMachine(layer.stateMachine, sb, "  ");
            }
            sb.AppendLine();
        }

        sb.AppendLine("##### ANIMATION CLIPS (name | length | loop | file)");
        foreach (var guid in AssetDatabase.FindAssets("t:AnimationClip"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.StartsWith("Packages")) continue;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                var clip = o as AnimationClip;
                if (clip == null || clip.name.StartsWith("__preview__")) continue;
                sb.AppendLine(clip.name + " | " + clip.length.ToString("F3") + "s | loop=" + clip.isLooping + " | " + path);
            }
        }

        string root = Directory.GetParent(Application.dataPath).FullName;
        string file = System.IO.Path.Combine(root, "WireGhost_AnimatorReport.txt");
        File.WriteAllText(file, sb.ToString());
        Debug.Log("[Export] Wrote " + file);
    }

    static void DumpMachine(AnimatorStateMachine sm, StringBuilder sb, string ind)
    {
        sb.AppendLine(ind + "STATE MACHINE " + sm.name + " (default: " + (sm.defaultState != null ? sm.defaultState.name : "none") + ")");

        foreach (var t in sm.anyStateTransitions)
            sb.AppendLine(ind + "  ANY -> " + DestName(t) + " | " + TransInfo(t));

        foreach (var cs in sm.states)
        {
            var s = cs.state;
            string motion = "none";
            if (s.motion is AnimationClip ac) motion = "clip " + ac.name + " " + ac.length.ToString("F3") + "s";
            else if (s.motion is BlendTree bt) motion = "blendtree " + bt.name + " param=" + bt.blendParameter;
            else if (s.motion != null) motion = s.motion.name;

            sb.AppendLine(ind + "  STATE " + s.name + " | " + motion + " | speed=" + s.speed
                + (s.speedParameterActive ? " speedParam=" + s.speedParameter : "")
                + " | loop-time=" + (s.motion is AnimationClip c2 ? c2.isLooping.ToString() : "-"));
            foreach (var t in s.transitions)
                sb.AppendLine(ind + "      -> " + DestName(t) + " | " + TransInfo(t));
        }

        foreach (var sub in sm.stateMachines)
            DumpMachine(sub.stateMachine, sb, ind + "  ");
    }

    static string DestName(AnimatorStateTransition t)
    {
        if (t.destinationState != null) return t.destinationState.name;
        if (t.destinationStateMachine != null) return "SM:" + t.destinationStateMachine.name;
        return "EXIT";
    }

    static string TransInfo(AnimatorStateTransition t)
    {
        var sb = new StringBuilder();
        sb.Append("exitTime=" + (t.hasExitTime ? t.exitTime.ToString("F3") : "off"));
        sb.Append(" dur=" + t.duration.ToString("F3") + (t.hasFixedDuration ? "s" : "norm"));
        sb.Append(" offset=" + t.offset.ToString("F3"));
        sb.Append(" canSelf=" + t.canTransitionToSelf);
        sb.Append(" | ");
        foreach (var cond in t.conditions)
            sb.Append(cond.parameter + " " + cond.mode + " " + cond.threshold + "; ");
        return sb.ToString();
    }
}
