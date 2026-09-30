// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using Geurts.GameForge.ObjectPooling;
using Geurts.GameForge.ObjectPooling.FMOD;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Explicitly builds only marked fixture-owned prefabs/scenes using supported Editor serialization.</summary>
public static class FmodPoolingSetup
{
    /// <summary>Replaces the marked validation scene with a bank-backed FMOD lifetime probe.</summary>
    public static void Setup()
    {
        if (!File.Exists(Path.Combine(Path.GetDirectoryName(Application.dataPath), "OBJECT_POOLING_VALIDATION_ONLY.txt"))) throw new InvalidOperationException("An isolated fixture marker is required.");
        ObjectPoolingValidationSetup.Setup();
        var settings = new Geurts.GameForge.God.BrickSettingsStore(Path.Combine(Path.GetDirectoryName(Application.dataPath), "ProjectSettings/GeurtsGameForge"));
        settings.SetEnabled(ObjectPoolingBrick.PackageId, true);
        settings.SetEnabled(Geurts.GameForge.Audio.AudioBrick.PackageId, true);
        Geurts.GameForge.Audio.Editor.AudioProjectDefaults.SetFmodPoolingEnabled(true);
        PlayerSettings.productName = "AudioPoolingOwnershipValidation-" + Guid.NewGuid().ToString("N");
        const string folder = "Assets/_Project/Testing/ObjectPooling";
        var template = new GameObject("FMOD pooled effect");
        var child = new GameObject("Owned FMOD child"); child.transform.SetParent(template.transform, false); child.AddComponent<ObjectPoolFmodCompletion>();
        var particle = template.AddComponent<ParticleSystem>(); var main = particle.main; main.loop = false; main.duration = .1f; main.startLifetime = .05f; main.playOnAwake = true;
        var emission = particle.emission; emission.rateOverTime = 0; emission.SetBursts(new[] { new ParticleSystem.Burst(0, 1) });
        var prefab = PrefabUtility.SaveAsPrefabAsset(template, folder + "/FmodEffect.prefab"); UnityEngine.Object.DestroyImmediate(template);
        var definition = ScriptableObject.CreateInstance<ObjectPoolObject>(); definition.Identifier = "pool-fmod-validation"; definition.Prefab = prefab; definition.Initial = 0; definition.Minimum = 0; definition.Maximum = 1; definition.Shrink = false; definition.ReturnOnCompletion = true;
        definition.Particles = new[] { prefab.GetComponent<ParticleSystem>() }; definition.CompletionSources = new MonoBehaviour[] { prefab.GetComponentInChildren<ObjectPoolFmodCompletion>() };
        const string definitionPath = folder + "/FmodEffect.asset";
        var existing = AssetDatabase.LoadAssetAtPath<ObjectPoolObject>(definitionPath);
        if (existing) { EditorUtility.CopySerialized(definition, existing); UnityEngine.Object.DestroyImmediate(definition); definition = existing; EditorUtility.SetDirty(definition); }
        else AssetDatabase.CreateAsset(definition, definitionPath);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var owner = new GameObject("FMOD Pooling Probe"); owner.AddComponent<AudioListener>(); owner.AddComponent<FMODUnity.StudioListener>();
        var probe = owner.AddComponent<FmodPoolingProbe>();
        var serialized = new SerializedObject(probe); serialized.FindProperty("_definition").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ObjectPoolObject>(definitionPath); serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.SaveScene(scene, "Assets/_Project/Scenes/Boot/SCN_BigBang.unity"); AssetDatabase.SaveAssets();
    }
}
