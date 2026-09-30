// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Geurts.GameForge.Audio;
using Geurts.GameForge.Audio.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Checks native Unity import idempotence and serialized authoring in an explicitly marked disposable project.</summary>
public static class AudioImportValidation
{
    /// <summary>Imports owned copied recipes, checks their GUIDs and source conflict guards, and leaves the user's project untouched.</summary>
    public static void Run()
    {
        string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        if (!File.Exists(Path.Combine(root, ".geurts-audio-validation-fixture"))) throw new InvalidOperationException("Use only an explicitly marked disposable Audio fixture.");
        var evidence = new List<string>(); string report = Path.Combine(root, "Evidence", "AudioImport.txt");
        try
        {
            var before = EditorSceneManager.GetSceneManagerSetup().Select(s => s.path + ":" + s.isLoaded + ":" + s.isActive).ToArray();
            foreach (string recipe in Directory.GetFiles(Path.Combine(root, "External", "Audio", "Recipes"), "*.json"))
            {
                string audioAssets = Path.Combine(Application.dataPath, "_Project", "Data", "Audio");
                string[] beforeFiles = Directory.Exists(audioAssets) ? Directory.GetFiles(audioAssets, "*", SearchOption.AllDirectories) : Array.Empty<string>();
                using (var cancelled = AudioContentImport.Prepare(recipe)) { if (string.IsNullOrEmpty(cancelled.Summary)) throw new InvalidOperationException("Empty import summary"); }
                string[] afterFiles = Directory.Exists(audioAssets) ? Directory.GetFiles(audioAssets, "*", SearchOption.AllDirectories) : Array.Empty<string>();
                if (!beforeFiles.SequenceEqual(afterFiles)) throw new InvalidOperationException("Preparing or cancelling a draft created assets");
                SoundDefinition sound;
                using (var draft = AudioContentImport.Prepare(recipe)) sound = AudioContentImport.Apply(draft);
                string path = AssetDatabase.GetAssetPath(sound); string guid = AssetDatabase.AssetPathToGUID(path);
                using (var repeat = AudioContentImport.Prepare(recipe))
                {
                    var repeated = AudioContentImport.Apply(repeat);
                    if (AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(repeated)) != guid || repeated != sound || repeat.Outcome != "Unchanged") throw new InvalidOperationException("Repeated import changed identity: " + recipe);
                }
                float original = sound.Gain; Undo.RecordObject(sound, "Validate Audio Undo"); sound.Gain = .15f; EditorUtility.SetDirty(sound); Undo.FlushUndoRecordObjects();
                bool rejected = false; try { using (AudioContentImport.Prepare(recipe)) { } } catch (InvalidDataException) { rejected = true; }
                if (!rejected) throw new InvalidOperationException("Manual field drift was not rejected");
                Undo.PerformUndo(); if (Math.Abs(sound.Gain - original) > .0001f) throw new InvalidOperationException("Undo did not restore source gain");
                using (AudioContentImport.Prepare(recipe)) { }
                string prefabPath = "Assets/AudioValidation/Emitter.prefab";
                var source = new GameObject("Serialized Audio emitter"); var emitter = source.AddComponent<AudioEmitter>(); emitter.Sound = sound; emitter.OverrideGain = true;
                var prefab = PrefabUtility.SaveAsPrefabAsset(source, prefabPath); UnityEngine.Object.DestroyImmediate(source);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab); var instanceEmitter = instance.GetComponent<AudioEmitter>();
                instanceEmitter.GainMultiplier = .5f; PrefabUtility.RecordPrefabInstancePropertyModifications(instanceEmitter);
                if (instanceEmitter.Sound != sound || Math.Abs(prefab.GetComponent<AudioEmitter>().GainMultiplier - 1) > .0001f || !PrefabUtility.HasPrefabInstanceAnyOverrides(instance, false)) throw new InvalidOperationException("Prefab override or sound reference was not preserved");
                UnityEngine.Object.DestroyImmediate(instance);
                evidence.Add("PASS stable GUID, cancelled draft, repeat, conflict and Undo: " + Path.GetFileName(recipe));
                evidence.Add("PASS prefab sound reference and isolated gain override: " + Path.GetFileName(recipe));
            }
            var after = EditorSceneManager.GetSceneManagerSetup().Select(s => s.path + ":" + s.isLoaded + ":" + s.isActive).ToArray();
            if (!before.SequenceEqual(after)) throw new InvalidOperationException("Import changed open scenes");
            evidence.Add("PASS open scene setup preserved"); File.WriteAllLines(report, evidence); EditorApplication.Exit(0);
        }
        catch (Exception error) { File.WriteAllText(report, "FAIL\n" + error + "\n" + string.Join("\n", evidence)); UnityEngine.Debug.LogException(error); EditorApplication.Exit(1); }
    }
}
