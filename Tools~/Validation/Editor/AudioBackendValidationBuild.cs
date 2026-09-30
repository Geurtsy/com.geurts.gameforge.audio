// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using Geurts.GameForge.God;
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
        PlayerSettings.companyName = "GeurtsValidation"; PlayerSettings.productName = "audio_backend_validation_" + Guid.NewGuid().ToString("N");
#if GEURTS_AUDIO_FMOD_VALIDATION
        var settings = Settings.Instance; settings.HasSourceProject = false; settings.HasPlatforms = false; settings.SourceProjectPath = string.Empty;
        settings.SourceBankPath = Path.Combine(root, "External/ValidationBanks"); settings.BankLoadType = BankLoadType.None; settings.AutomaticEventLoading = false; settings.AutomaticSampleLoading = false; settings.ImportType = ImportType.StreamingAssets; settings.TargetBankFolder = string.Empty;
        foreach (var platform in settings.Platforms) { var serialized = new SerializedObject(platform); serialized.FindProperty("OutputTypeName").stringValue = "NOSOUND"; serialized.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(platform); }
        EditorUtility.SetDirty(settings);
        FMODUnity.EventManager.RefreshBanks();
#endif
        Directory.CreateDirectory(Path.Combine(Application.dataPath, "_Project/Testing/Audio"));
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); new GameObject("audio_validation_probe", typeof(AudioBackendProbe));
        EditorSceneManager.SaveScene(scene, "Assets/_Project/Testing/Audio/Validation.unity"); AssetDatabase.SaveAssets();
    }
    /// <summary>Builds Windows Mono using the marked fixture scene.</summary>
    public static void BuildMono() => Build(ScriptingImplementation.Mono2x);
    /// <summary>Builds Windows IL2CPP with Medium stripping using the marked fixture scene.</summary>
    public static void BuildIl2Cpp() => Build(ScriptingImplementation.IL2CPP);
    private static void Build(ScriptingImplementation backend)
    {
        Setup(); PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, backend); PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, ManagedStrippingLevel.Medium);
        string destination = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Evidence/Windows-" + backend); Directory.CreateDirectory(destination);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { "Assets/_Project/Testing/Audio/Validation.unity" }, target = BuildTarget.StandaloneWindows64, locationPathName = Path.Combine(destination, "AudioValidation.exe"), options = BuildOptions.Development });
        File.WriteAllText(Path.Combine(destination, "build.txt"), report.summary.result + "\nErrors=" + report.summary.totalErrors + "\nWarnings=" + report.summary.totalWarnings);
        if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Audio validation build failed.");
    }
}
