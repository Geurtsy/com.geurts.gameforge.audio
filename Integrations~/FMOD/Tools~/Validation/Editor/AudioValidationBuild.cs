// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Builds an explicitly marked disposable fixture with real bank-only FMOD content and silent output.</summary>
public static class AudioValidationBuild
{
    /// <summary>Runs the Windows x64 Mono acceptance build.</summary>
    public static void BuildMono() => Build(ScriptingImplementation.Mono2x);
    /// <summary>Runs the Windows x64 IL2CPP acceptance build with High managed stripping.</summary>
    public static void BuildIl2Cpp() => Build(ScriptingImplementation.IL2CPP);
    private static void Build(ScriptingImplementation backend)
    {
        string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        if (!File.Exists(Path.Combine(root, ".geurts-audio-validation-fixture"))) throw new InvalidOperationException("Use only an explicitly marked disposable Audio fixture.");
        string evidence = Path.Combine(root, "Evidence", "Windows-" + backend); Directory.CreateDirectory(evidence);
        try
        {
            var settings = FMODUnity.Settings.Instance;
            settings.HasSourceProject = false; settings.HasPlatforms = false; settings.SourceProjectPath = "";
            settings.SourceBankPath = Path.Combine(root, "External", "ValidationBanks");
            settings.AutomaticEventLoading = false; settings.AutomaticSampleLoading = false; settings.BankLoadType = FMODUnity.BankLoadType.None;
            settings.ImportType = FMODUnity.ImportType.StreamingAssets; settings.TargetBankFolder = "";
            foreach (var platform in settings.Platforms)
            {
                using (var serialized = new SerializedObject(platform)) { serialized.FindProperty("OutputTypeName").stringValue = "NOSOUND"; serialized.ApplyModifiedPropertiesWithoutUndo(); }
                EditorUtility.SetDirty(platform);
            }
            EditorUtility.SetDirty(settings); AssetDatabase.SaveAssets();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var bootstrapOwner = new GameObject("CTRL_Audio_FmodValidationBootstrap"); bootstrapOwner.SetActive(false);
            var bootstrap = bootstrapOwner.AddComponent<Geurts.GameForge.God.ForgeBootstrap>();
            using (var source = new SerializedObject(bootstrap)) { source.FindProperty("_loadOnStart").boolValue = false; source.ApplyModifiedPropertiesWithoutUndo(); }
            bootstrapOwner.SetActive(true);
            new GameObject("Audio acceptance", typeof(AudioPlayerProbe));
            EditorSceneManager.SaveScene(scene, "Assets/AudioValidation/Validation.unity");
            PlayerSettings.companyName = "GeurtsValidation"; PlayerSettings.productName = "audio_fmod_validation_" + Guid.NewGuid().ToString("N");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, backend);
            var stripping = backend == ScriptingImplementation.IL2CPP ? ManagedStrippingLevel.High : ManagedStrippingLevel.Low;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, stripping);
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            File.WriteAllText(Path.Combine(evidence, "configuration.txt"), "Unity=" + Application.unityVersion + "\nPlatform=Windows64\nBackend=" + backend + "\nStripping=" + stripping + "\nScene=Assets/AudioValidation/Validation.unity\nOutput=NOSOUND\nBankOnlyConsumer=true\n");
            var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { "Assets/AudioValidation/Validation.unity" }, target = BuildTarget.StandaloneWindows64, locationPathName = Path.Combine(evidence, "Player", "AudioValidation.exe"), options = BuildOptions.Development });
            File.WriteAllText(Path.Combine(evidence, "build.txt"), result.summary.result + "\nErrors=" + result.summary.totalErrors + "\nWarnings=" + result.summary.totalWarnings + "\n" + string.Join("\n", result.steps.SelectMany(s => s.messages).Where(m => m.type == LogType.Error || m.type == LogType.Warning).Select(m => m.content)));
            EditorApplication.Exit(result.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
        catch (Exception error) { File.WriteAllText(Path.Combine(evidence, "failure.txt"), error.ToString()); UnityEngine.Debug.LogException(error); EditorApplication.Exit(1); }
    }
}
