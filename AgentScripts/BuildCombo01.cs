using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class BuildCombo01
{
    const string SourceModelPath = "Assets/Game/Warrior/MaleWarrior.fbx";
    const string OutputFolder = "Assets/Game/Warrior/Animations";
    const string OutputClipPath = OutputFolder + "/Combo01.anim";
    const string PlayerPrefabPath = "Assets/Game/Warrior/MaleWarriorPlayer.prefab";

    public static string Create()
    {
        var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(OutputClipPath);
        if (existing != null)
            throw new InvalidOperationException($"Refusing to overwrite {OutputClipPath}.");

        AnimationClip source = null;
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(SourceModelPath))
        {
            if (asset is AnimationClip clip && clip.name == "Warrior|Combo1")
            {
                source = clip;
                break;
            }
        }

        if (source == null)
            throw new InvalidOperationException($"Could not find Warrior|Combo1 in {SourceModelPath}.");

        if (!AssetDatabase.IsValidFolder(OutputFolder))
            AssetDatabase.CreateFolder("Assets/Game/Warrior", "Animations");

        var sourceImpactCenter = (0.474359f + 0.576923f) * 0.5f;
        var targetImpactTime = source.length * 0.36f;
        var earlyScale = targetImpactTime / sourceImpactCenter;
        var recoveryScale = (source.length - targetImpactTime) / (source.length - sourceImpactCenter);
        var destination = new AnimationClip
        {
            name = "Combo01",
            frameRate = source.frameRate,
            legacy = source.legacy,
            wrapMode = WrapMode.ClampForever
        };

        var curveCount = 0;
        foreach (var binding in AnimationUtility.GetCurveBindings(source))
        {
            var sourceCurve = AnimationUtility.GetEditorCurve(source, binding);
            AnimationUtility.SetEditorCurve(destination, binding,
                Retimed(sourceCurve, sourceImpactCenter, targetImpactTime, earlyScale, recoveryScale));
            curveCount++;
        }

        foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(source))
        {
            var keys = AnimationUtility.GetObjectReferenceCurve(source, binding);
            for (var i = 0; i < keys.Length; i++)
            {
                var key = keys[i];
                key.time = MapTime(key.time, sourceImpactCenter, targetImpactTime, earlyScale, recoveryScale);
                keys[i] = key;
            }
            AnimationUtility.SetObjectReferenceCurve(destination, binding, keys);
        }

        var events = AnimationUtility.GetAnimationEvents(source);
        foreach (var animationEvent in events)
            animationEvent.time = MapTime(animationEvent.time, sourceImpactCenter, targetImpactTime, earlyScale, recoveryScale);
        AnimationUtility.SetAnimationEvents(destination, events);
        AnimationUtility.SetAnimationClipSettings(destination, AnimationUtility.GetAnimationClipSettings(source));
        destination.EnsureQuaternionContinuity();
        AssetDatabase.CreateAsset(destination, OutputClipPath);

        var prefab = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        try
        {
            var motion = prefab.GetComponentInChildren<Mater.WarriorMotion>(true);
            if (motion == null)
                throw new InvalidOperationException($"No WarriorMotion was found in {PlayerPrefabPath}.");

            var serialized = new SerializedObject(motion);
            var clips = serialized.FindProperty("clips");
            if (clips == null || clips.arraySize <= 3)
                throw new InvalidOperationException("WarriorMotion needs a Combo1 clip at clips[3].");

            var previous = clips.GetArrayElementAtIndex(3).objectReferenceValue as AnimationClip;
            if (previous == null || previous.name != source.name)
                throw new InvalidOperationException("The player's Combo1 slot no longer points to Warrior|Combo1.");

            clips.GetArrayElementAtIndex(3).objectReferenceValue = destination;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(prefab, PlayerPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefab);
        }

        AssetDatabase.SaveAssets();
        return $"Created {OutputClipPath} with {curveCount} transform curves; moved impact center to {targetImpactTime:F3}s (36% of clip) and assigned it to {PlayerPrefabPath}.";
    }

    static AnimationCurve Retimed(AnimationCurve source, float pivot, float targetPivot, float earlyScale, float recoveryScale)
    {
        var keys = new List<Keyframe>(source.keys);
        var hasPivot = false;
        foreach (var key in keys)
            if (Mathf.Abs(key.time - pivot) < 0.00001f)
                hasPivot = true;
        if (!hasPivot)
            keys.Add(new Keyframe(pivot, source.Evaluate(pivot)));
        keys.Sort((left, right) => left.time.CompareTo(right.time));

        var retimed = new Keyframe[keys.Count];
        for (var i = 0; i < keys.Count; i++)
        {
            var key = keys[i];
            var sourceTime = key.time;
            key.time = MapTime(sourceTime, pivot, targetPivot, earlyScale, recoveryScale);
            if (Mathf.Abs(sourceTime - pivot) < 0.00001f)
            {
                key.inTangent /= earlyScale;
                key.outTangent /= recoveryScale;
            }
            else
            {
                var scale = sourceTime < pivot ? earlyScale : recoveryScale;
                key.inTangent /= scale;
                key.outTangent /= scale;
            }
            retimed[i] = key;
        }

        var result = new AnimationCurve(retimed)
        {
            preWrapMode = source.preWrapMode,
            postWrapMode = source.postWrapMode
        };
        return result;
    }

    static float MapTime(float time, float pivot, float targetPivot, float earlyScale, float recoveryScale)
    {
        return time <= pivot
            ? time * earlyScale
            : targetPivot + (time - pivot) * recoveryScale;
    }
}
