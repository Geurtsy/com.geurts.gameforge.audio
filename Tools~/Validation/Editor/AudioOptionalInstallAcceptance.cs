// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using Geurts.GameForge.Audio;
using Geurts.GameForge.Audio.Editor;
using Geurts.GameForge.God.Editor;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
/// <summary>Explicit optional installation through the real Audio action and shared God queue; marked fixture only.</summary>
[InitializeOnLoad]
public static class AudioOptionalInstallAcceptance
{
    private static readonly AudioValidationFixture Fixture = new("OptionalInstall");
    private static readonly string[] PreservedPaths = { "Assets/unity_configuration.asset" };
    private static string Root => AudioValidationFixture.Root;
    private static string Report => Path.Combine(Root, "Evidence/optional-install.json");
    [Serializable] private sealed class Record { public string stage, originals, failure; public long started; public string[] checks; }
    static AudioOptionalInstallAcceptance() { Fixture.Resume(Poll); }
    /// <summary>Creates a Unity-default asset and explicitly invokes Audio's immutable integration install action.</summary>
    public static void Begin()
    {
        AudioValidationFixture.RequireMarked();
        if (Fixture.Active) throw new InvalidOperationException("The validation request is already active.");
        if (PackageInfo.GetAllRegisteredPackages().Any(item => item.name == AudioSetup.FmodPackageId)) throw new InvalidOperationException("Begin without the optional integration, with the explicitly installed licensed vendor present.");
        var configuration = ScriptableObject.CreateInstance<AudioProjectConfiguration>();
        var library = ScriptableObject.CreateInstance<SoundLibrary>(); library.name = "retained_library";
        AssetDatabase.CreateAsset(configuration, "Assets/unity_configuration.asset"); AssetDatabase.AddObjectToAsset(library, configuration); configuration.Library = library; EditorUtility.SetDirty(configuration); AssetDatabase.SaveAssets();
        var record = new Record { stage = "queued", originals = AudioValidationFixture.Capture(PreservedPaths), started = DateTime.UtcNow.Ticks };
        Directory.CreateDirectory(Path.GetDirectoryName(Report)); File.WriteAllText(Report, JsonUtility.ToJson(record, true));
        Fixture.Start(Poll);
        try { AudioSetup.InstallFmod(); }
        catch (Exception error)
        {
            Fixture.Stop(Poll);
            record.stage = "failed";
            record.failure = error.Message;
            File.WriteAllText(Report, JsonUtility.ToJson(record, true));
            throw;
        }
    }
    private static void Poll()
    {
        if (!Fixture.Ready(Poll)) return;
        if (!File.Exists(Report)) { Fixture.Stop(Poll); return; }
        var record = JsonUtility.FromJson<Record>(File.ReadAllText(Report));
        if (record.stage != "queued") { Fixture.Stop(Poll); return; }
        if (PackageOperations.instance.Busy) return;
        try
        {
            if (PackageOperations.instance.Record.state != OPERATION_STATE.SUCCEEDED) throw new InvalidOperationException(PackageOperations.instance.Record.message);
            var package = PackageInfo.GetAllRegisteredPackages().SingleOrDefault(item => item.name == AudioSetup.FmodPackageId);
            if (package == null || !UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies().Any(item => item.GetName().Name == "Geurts.GameForge.Audio.FMOD"))
            { if (DateTime.UtcNow.Ticks - record.started > TimeSpan.FromMinutes(8).Ticks) throw new TimeoutException("Optional package did not finish import."); return; }
            if (package.source != PackageSource.Git || package.version != AudioSetup.FmodVersion || !package.packageId.EndsWith("#" + AudioSetup.FmodCommit, StringComparison.Ordinal)) throw new InvalidOperationException("Optional package identity/version/immutable revision differs from Audio's explicit target.");
            var configuration = AssetDatabase.LoadAssetAtPath<AudioProjectConfiguration>("Assets/unity_configuration.asset");
            if (!configuration || configuration.BackendId != AudioBackends.UnityId || !configuration.Library || !AudioValidationFixture.Preserved(record.originals, PreservedPaths)) throw new InvalidOperationException("Installation altered Unity selection or authored asset bytes.");
            record.stage = "complete"; record.checks = new[] { "Audio InstallFmod used the existing God package queue", "Optional integration resolved from Audio's exact immutable Git revision and version", "Optional runtime assembly imported successfully", "Unity backend selection and authored configuration/library bytes retained" };
        }
        catch (Exception error) { record.stage = "failed"; record.failure = error.ToString(); }
        Fixture.Stop(Poll);
        File.WriteAllText(Report, JsonUtility.ToJson(record, true)); EditorApplication.Exit(string.IsNullOrEmpty(record.failure) ? 0 : 1);
    }
}
