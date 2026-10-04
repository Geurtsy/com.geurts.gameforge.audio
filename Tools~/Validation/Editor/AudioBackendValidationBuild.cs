// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using Geurts.GameForge.God;
using Geurts.GameForge.Audio;
using Geurts.GameForge.ObjectPooling;
#if GEURTS_AUDIO_FMOD_VALIDATION
using FMODUnity;
#endif
/// <summary>Explicit fixture-only preparation and Windows builds; never touches the live consumer.</summary>
public static class AudioBackendValidationBuild
{
    /// <summary>Creates the disposable scene and configures only the marked fixture.</summary>
    public static void Setup()
    {
        string root = Path.GetDirectoryName(Application.dataPath); if (!File.Exists(Path.Combine(root, "AUDIO_BACKEND_VALIDATION_ONLY.txt"))) throw new InvalidOperationException("Disposable fixture marker required.");
        var store = new BrickSettingsStore(Path.Combine(root, "ProjectSettings/GeurtsGameForge")); store.SetEnabled("com.geurts.gameforge.audio", true); store.SetEnabled("com.geurts.gameforge.objectpooling", true); store.SetEnabled("com.geurts.gameforge.settings", false); store.SetEnabled("com.geurts.gameforge.userinterface", false);
        store.SetEnabled("com.geurts.gameforge.diagnostics", false); store.SetEnabled("com.geurts.gameforge.sceneloading", false);
        PlayerSettings.companyName = "GeurtsValidation"; PlayerSettings.productName = "audio_backend_validation_" + Guid.NewGuid().ToString("N");
#if GEURTS_AUDIO_FMOD_VALIDATION
        store.SaveJson("com.geurts.gameforge.audio", "{\"fmodObjectPoolingEnabled\":true}");
        var settings = Settings.Instance; settings.HasSourceProject = false; settings.HasPlatforms = false; settings.SourceProjectPath = string.Empty;
        settings.SourceBankPath = Path.Combine(root, "External/ValidationBanks"); settings.BankLoadType = BankLoadType.None; settings.AutomaticEventLoading = false; settings.AutomaticSampleLoading = false; settings.ImportType = ImportType.StreamingAssets; settings.TargetBankFolder = string.Empty;
        foreach (var platform in settings.Platforms) { var serialized = new SerializedObject(platform); serialized.FindProperty("OutputTypeName").stringValue = "NOSOUND"; serialized.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(platform); }
        EditorUtility.SetDirty(settings);
        FMODUnity.EventManager.RefreshBanks();
#endif
        Directory.CreateDirectory(Path.Combine(Application.dataPath, "_Project/Data/Audio/Validation")); Directory.CreateDirectory(Path.Combine(Application.dataPath, "_Project/Scenes/Test")); AssetDatabase.Refresh();
        const string folder = "Assets/_Project/Data/Audio/Validation";
        var prefabSource = new GameObject("PROP_Audio_PoolValidation"); var completion = prefabSource.AddComponent<AudioPoolCompletion>();
        var prefab = PrefabUtility.SaveAsPrefabAsset(prefabSource, folder + "/PROP_Audio_PoolValidation.prefab"); UnityEngine.Object.DestroyImmediate(prefabSource);
        var definition = ScriptableObject.CreateInstance<ObjectPoolObject>(); definition.Identifier = "audio_pool_validation"; definition.Prefab = prefab; definition.Initial = 0; definition.Minimum = 0; definition.Maximum = 1; definition.Shrink = false; definition.ReturnOnCompletion = true; definition.CompletionSources = new MonoBehaviour[] { prefab.GetComponent<AudioPoolCompletion>() };
        var previous = AssetDatabase.LoadAssetAtPath<ObjectPoolObject>(folder + "/DATA_Audio_PoolValidation.asset");
        if (previous) { EditorUtility.CopySerialized(definition, previous); UnityEngine.Object.DestroyImmediate(definition); definition = previous; EditorUtility.SetDirty(definition); } else AssetDatabase.CreateAsset(definition, folder + "/DATA_Audio_PoolValidation.asset");
        AssetDatabase.SaveAssets(); AssetDatabase.ImportAsset(folder + "/DATA_Audio_PoolValidation.asset", ImportAssetOptions.ForceSynchronousImport);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); var probe = new GameObject("DBG_Audio_ValidationProbe", typeof(AudioBackendProbe)).GetComponent<AudioBackendProbe>();
        var bootstrap = new GameObject("CTRL_Audio_ValidationBootstrap").AddComponent<ForgeBootstrap>();
        var bootstrapState = new SerializedObject(bootstrap); bootstrapState.FindProperty("_loadOnStart").boolValue = false; bootstrapState.ApplyModifiedPropertiesWithoutUndo();
        var referencedDefinition = AssetDatabase.LoadAssetAtPath<ObjectPoolObject>(folder + "/DATA_Audio_PoolValidation.asset"); if (!referencedDefinition) throw new InvalidOperationException("Fixture pool asset did not import.");
        var probeState = new SerializedObject(probe); probeState.FindProperty("_poolDefinition").objectReferenceValue = referencedDefinition; probeState.ApplyModifiedPropertiesWithoutUndo();
#if GEURTS_AUDIO_FMOD_VALIDATION
        var nativeSource = new GameObject("legacy_PROP_Audio_NativePoolValidation"); nativeSource.AddComponent<Geurts.GameForge.ObjectPooling.FMOD.ObjectPoolFmodCompletion>();
        var nativePrefab = PrefabUtility.SaveAsPrefabAsset(nativeSource, folder + "/PROP_Audio_NativePoolValidation.prefab"); UnityEngine.Object.DestroyImmediate(nativeSource);
        var nativeDefinition = ScriptableObject.CreateInstance<ObjectPoolObject>(); nativeDefinition.Identifier = "native_pool_validation"; nativeDefinition.Prefab = nativePrefab; nativeDefinition.Initial = 0; nativeDefinition.Minimum = 0; nativeDefinition.Maximum = 1; nativeDefinition.Shrink = false; nativeDefinition.ReturnOnCompletion = true; nativeDefinition.CompletionSources = new MonoBehaviour[] { nativePrefab.GetComponent<Geurts.GameForge.ObjectPooling.FMOD.ObjectPoolFmodCompletion>() };
        var existingNative = AssetDatabase.LoadAssetAtPath<ObjectPoolObject>(folder + "/DATA_Audio_NativePoolValidation.asset");
        if (existingNative) { EditorUtility.CopySerialized(nativeDefinition, existingNative); UnityEngine.Object.DestroyImmediate(nativeDefinition); EditorUtility.SetDirty(existingNative); } else AssetDatabase.CreateAsset(nativeDefinition, folder + "/DATA_Audio_NativePoolValidation.asset");
        AssetDatabase.SaveAssets(); AssetDatabase.ImportAsset(folder + "/DATA_Audio_NativePoolValidation.asset", ImportAssetOptions.ForceSynchronousImport);
        probeState.Update(); probeState.FindProperty("_fmodPoolDefinition").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ObjectPoolObject>(folder + "/DATA_Audio_NativePoolValidation.asset"); probeState.ApplyModifiedPropertiesWithoutUndo();
#endif
        EditorSceneManager.SaveScene(scene, "Assets/_Project/Scenes/Test/SCN_Audio_Validation.unity"); AssetDatabase.SaveAssets();
    }
    /// <summary>Builds Windows Mono using the marked fixture scene.</summary>
    public static void BuildMono() => Build(ScriptingImplementation.Mono2x);
    /// <summary>Builds Windows IL2CPP with High stripping using the marked fixture scene.</summary>
    public static void BuildIl2Cpp() => Build(ScriptingImplementation.IL2CPP);
    private static void Build(ScriptingImplementation backend)
    {
        Setup(); PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, backend); PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, backend == ScriptingImplementation.IL2CPP ? ManagedStrippingLevel.High : ManagedStrippingLevel.Low);
        string destination = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Evidence/Windows-" + backend); Directory.CreateDirectory(destination);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { "Assets/_Project/Scenes/Test/SCN_Audio_Validation.unity" }, target = BuildTarget.StandaloneWindows64, locationPathName = Path.Combine(destination, "AudioValidation.exe"), options = BuildOptions.Development });
        File.WriteAllText(Path.Combine(destination, "build.txt"), report.summary.result + "\nErrors=" + report.summary.totalErrors + "\nWarnings=" + report.summary.totalWarnings);
        if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Audio validation build failed.");
    }
}
