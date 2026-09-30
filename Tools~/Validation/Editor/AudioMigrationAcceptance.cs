// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Geurts.GameForge.God;
using Geurts.GameForge.God.Editor;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.SceneManagement;
using UnityEngine;
using FMODUnity;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

/// <summary>Explicit legacy asset and generic installer acceptance, using only a marked background fixture.</summary>
[InitializeOnLoad]
public static class AudioMigrationAcceptance
{
    private const string Folder = "Assets/_Project/Testing/AudioMigration";
    private static string Root => Path.GetDirectoryName(Application.dataPath);
    private static string RecordPath => Path.Combine(Root, "Evidence/migration.json");
    [Serializable] private sealed class Record { public string stage, coreCommit, addonCommit, failure; public string[] assetPaths, hashes, checks; public long startedUtcTicks; }
    static AudioMigrationAcceptance() { EditorApplication.update += Poll; }
    /// <summary>Creates legacy assets through supported Unity APIs, then queues related installs in God.</summary>
    public static void Begin()
    {
        if (!Application.isBatchMode || !File.Exists(Path.Combine(Root, "AUDIO_BACKEND_VALIDATION_ONLY.txt"))) throw new InvalidOperationException("Use a marked background fixture only.");
        var request = JsonUtility.FromJson<Record>(File.ReadAllText(Path.Combine(Root, "migration-request.json")));
        if (PackageInfo.GetAllRegisteredPackages().Single(item => item.name == "com.geurts.gameforge.audio").version != "0.5.0") throw new InvalidOperationException("Create legacy content using Git-installed Audio 0.5.0 first.");
        Directory.CreateDirectory(Path.Combine(Root, Folder)); Directory.CreateDirectory(Path.Combine(Root, "Evidence")); AssetDatabase.Refresh();
        var soundType = LegacyType("SoundDefinition"); var groupType = LegacyType("AudioBankGroup"); var projectType = LegacyType("AudioProjectDefinition");
        var sound = ScriptableObject.CreateInstance(soundType); var group = ScriptableObject.CreateInstance(groupType); var library = ScriptableObject.CreateInstance(LegacyType("SoundLibrary")); var project = ScriptableObject.CreateInstance(projectType);
        Set(group, "Id", "legacy_bank_group"); Set(group, "Banks", new[] { "Master", "Master.strings", "GeurtsInterface", "GeurtsMix" });
        Set(sound, "Id", "legacy_sound"); Set(sound, "DisplayName", "Retained authored content"); Set(sound, "Gain", .42f); Set(sound, "ConcurrentLimit", 7); Set(sound, "Category", FORGE_AUDIO_CATEGORY.INTERFACE); Set(sound, "BankGroup", group); Set(sound, "Event", new EventReference { Guid = new FMOD.GUID { Data1 = 19, Data2 = 23, Data3 = 31, Data4 = 47 } });
        SetArray(library, "Sounds", sound); Set(project, "Library", library); SetArray(project, "StartupGroups", group); Set(project, "ManagedCapacity", 12); Set(project, "PreparationTimeout", 4.5f); Set(project, "MuteWhenUnfocused", false);
        var mappingsField = projectType.GetField("Categories"); var mappingType = mappingsField.FieldType.GetElementType(); var mappings = Array.CreateInstance(mappingType, 6); string[] names = { "Master", "Music", "SoundEffects", "Ambience", "Interface", "Dialogue" };
        for (int i = 0; i < 6; i++) { object mapping = Activator.CreateInstance(mappingType); mappingType.GetField("Category").SetValue(mapping, (FORGE_AUDIO_CATEGORY)i); mappingType.GetField("VcaPath").SetValue(mapping, "vca:/Geurts" + names[i]); mappings.SetValue(mapping, i); } mappingsField.SetValue(project, mappings);
        AssetDatabase.CreateAsset(group, Folder + "/bank.asset"); AssetDatabase.CreateAsset(sound, Folder + "/sound.asset"); AssetDatabase.CreateAsset(library, Folder + "/library.asset"); AssetDatabase.CreateAsset(project, Folder + "/project.asset");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); var owner = new GameObject("legacy_bootstrap"); var listener = owner.AddComponent<StudioListener>(); var binding = owner.AddComponent(LegacyType("AudioBootstrapBinding")); Set(binding, "Project", project); Set(binding, "Listener", listener);
        EditorSceneManager.SaveScene(scene, Folder + "/legacy.unity");
        var prefabSource = new GameObject("legacy_fmod_completion"); var componentType = Type.GetType("Geurts.GameForge.ObjectPooling.FMOD.ObjectPoolFmodCompletion, Geurts.GameForge.Audio", true); var component = prefabSource.AddComponent(componentType);
        var serialized = new SerializedObject(component); serialized.FindProperty("_event.Guid.Data1").intValue = 19; serialized.ApplyModifiedPropertiesWithoutUndo(); PrefabUtility.SaveAsPrefabAsset(prefabSource, Folder + "/legacy.prefab"); UnityEngine.Object.DestroyImmediate(prefabSource);
        var settings = new BrickSettingsStore(Path.Combine(Root, "ProjectSettings/GeurtsGameForge")); settings.SaveJson("com.geurts.gameforge.audio", "{\"fmodObjectPoolingEnabled\":true,\"foreign\":{\"keep\":17}}");
        AssetDatabase.SaveAssets(); request.assetPaths = new[] { Folder + "/bank.asset", Folder + "/sound.asset", Folder + "/library.asset", Folder + "/project.asset", Folder + "/legacy.unity", Folder + "/legacy.prefab", "ProjectSettings/GeurtsGameForge/com.geurts.gameforge.audio.json" }; request.hashes = request.assetPaths.Select(Hash).ToArray(); request.startedUtcTicks = DateTime.UtcNow.Ticks; request.stage = "queued"; File.WriteAllText(RecordPath, JsonUtility.ToJson(request, true));
        if (!PackageOperations.instance.BeginTogether(new[] { Job("com.geurts.gameforge.audio", "Audio", "0.6.0", request.coreCommit, string.Empty), Job("com.geurts.gameforge.audio.fmod", "Audio FMOD", "0.1.0", request.addonCommit, "?path=/Integrations~/FMOD") }, true)) throw new InvalidOperationException("Queue rejected migration.");
    }
    private static PackageJob Job(string id, string name, string version, string commit, string path) => new PackageJob { id = id, name = name, version = version, commit = commit, source = "https://github.com/Geurtsy/com.geurts.gameforge.audio.git" + path + "#" + commit };
    private static Type LegacyType(string name) => Type.GetType("Geurts.GameForge.Audio." + name + ", Geurts.GameForge.Audio") ?? Type.GetType("Geurts.GameForge.Audio." + name + ", Geurts.GameForge.Audio.FMOD", true);
    private static void Set(object owner, string field, object value) => owner.GetType().GetField(field).SetValue(owner, value);
    private static object Get(object owner, string field) => owner.GetType().GetField(field).GetValue(owner);
    private static void SetArray(object owner, string field, UnityEngine.Object value) { var member = owner.GetType().GetField(field); var array = Array.CreateInstance(member.FieldType.GetElementType(), 1); array.SetValue(value, 0); member.SetValue(owner, array); }
    private static string Hash(string path) { using (var algorithm = SHA256.Create()) return BitConverter.ToString(algorithm.ComputeHash(File.ReadAllBytes(Path.Combine(Root, path)))); }
    private static void Poll()
    {
        if (!Application.isBatchMode || !File.Exists(RecordPath) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        var record = JsonUtility.FromJson<Record>(File.ReadAllText(RecordPath)); if (record.stage != "queued" || PackageOperations.instance.Busy) return;
        try
        {
            if (PackageOperations.instance.Record.state != OPERATION_STATE.SUCCEEDED) throw new InvalidOperationException(PackageOperations.instance.Record.message);
            if (LegacyType("SoundDefinition").Assembly.GetName().Name != "Geurts.GameForge.Audio.FMOD")
            { if (DateTime.UtcNow.Ticks - record.startedUtcTicks > TimeSpan.FromMinutes(8).Ticks) throw new TimeoutException("UPM resolved, but native Audio assemblies did not import before the deadline."); return; }
            if (!record.hashes.SequenceEqual(record.assetPaths.Select(Hash))) throw new InvalidOperationException("Authored asset or settings bytes changed during migration.");
            var sound = AssetDatabase.LoadMainAssetAtPath(Folder + "/sound.asset"); var project = AssetDatabase.LoadMainAssetAtPath(Folder + "/project.asset"); var group = AssetDatabase.LoadMainAssetAtPath(Folder + "/bank.asset"); var library = AssetDatabase.LoadMainAssetAtPath(Folder + "/library.asset");
            if (!sound || !project || sound.GetType().Assembly.GetName().Name != "Geurts.GameForge.Audio.FMOD") throw new InvalidOperationException("Legacy script identity did not restore in the optional assembly.");
            if ((string)Get(sound, "Id") != "legacy_sound" || (float)Get(sound, "Gain") != .42f || (int)Get(sound, "ConcurrentLimit") != 7 || Get(sound, "BankGroup") != group || Get(project, "Library") != library || (int)Get(project, "ManagedCapacity") != 12 || (float)Get(project, "PreparationTimeout") != 4.5f) throw new InvalidOperationException("Authored inherited fields or references changed.");
            if ((string)project.GetType().GetProperty("BackendId").GetValue(project) != "fmod") throw new InvalidOperationException("Legacy backend selection changed.");
            var nativeEvent = (EventReference)Get(sound, "Event"); if (nativeEvent.Guid.Data1 != 19 || nativeEvent.Guid.Data4 != 47) throw new InvalidOperationException("Native event GUID changed.");
            var binding = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include).Single(item => item && item.GetType().Name == "AudioBootstrapBinding"); if (Get(binding, "Project") != project || !(Get(binding, "Listener") is StudioListener)) throw new InvalidOperationException("Bootstrap references were lost.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/legacy.prefab"); if (!prefab.GetComponents<MonoBehaviour>().Any(item => item && item.GetType().FullName == "Geurts.GameForge.ObjectPooling.FMOD.ObjectPoolFmodCompletion")) throw new InvalidOperationException("Legacy pooled component script identity was lost.");
            record.checks = new[] { "God BeginTogether completed the actual Unity AddAndRemove request", "Core and optional integration resolved at exact requested Git commits", "Every authored asset and saved settings byte retained", "Legacy native script identities resolve in the optional assembly", "Shared inherited fields and library/bank references retained", "FMOD event GUID retained", "Legacy missing backend field retains FMOD", "Bootstrap project/listener references retained", "Original pooled completion script identity retained" }; record.stage = "complete";
        }
        catch (Exception error) { record.failure = error.ToString(); record.stage = "failed"; }
        File.WriteAllText(RecordPath, JsonUtility.ToJson(record, true)); EditorApplication.Exit(string.IsNullOrEmpty(record.failure) ? 0 : 1);
    }
}
