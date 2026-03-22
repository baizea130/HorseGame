using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class StripRootMotionCurvesTool
{
    [MenuItem("Tools/Animation/Strip Root Motion From Selected Clips")]
    public static void StripRootMotionFromSelectedClips()
    {
        UnityEngine.Object[] selected = Selection.objects;
        AnimationClip[] clips = selected.OfType<AnimationClip>().ToArray();

        if (clips.Length == 0)
        {
            EditorUtility.DisplayDialog(
                "Strip Root Motion",
                "请先在 Project 面板选择一个或多个 .anim AnimationClip。",
                "知道了"
            );
            return;
        }

        int changed = 0;
        foreach (AnimationClip clip in clips)
        {
            if (clip == null)
            {
                continue;
            }

            bool clipChanged = StripRootMotionCurves(clip);
            if (clipChanged)
            {
                changed++;
                EditorUtility.SetDirty(clip);
            }
        }

        if (changed > 0)
        {
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        EditorUtility.DisplayDialog(
            "Strip Root Motion",
            $"已处理 {clips.Length} 个动画，修改了 {changed} 个。",
            "确定"
        );
    }

    private static bool StripRootMotionCurves(AnimationClip clip)
    {
        bool changed = false;
        EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);

        foreach (EditorCurveBinding binding in bindings)
        {
            if (binding.type != typeof(Transform))
            {
                continue;
            }

            bool isRootTransformProp =
                binding.propertyName.StartsWith("m_LocalPosition", StringComparison.Ordinal) ||
                binding.propertyName.StartsWith("m_LocalRotation", StringComparison.Ordinal);

            if (!isRootTransformProp)
            {
                continue;
            }

            // Common root motion paths in this horse package.
            bool isRootPath =
                string.IsNullOrEmpty(binding.path) ||
                binding.path == "Rig" ||
                binding.path == "Root_Motion" ||
                binding.path == "Rig/Root_Motion";

            if (!isRootPath)
            {
                continue;
            }

            AnimationUtility.SetEditorCurve(clip, binding, null);
            changed = true;
        }

        return changed;
    }
}
