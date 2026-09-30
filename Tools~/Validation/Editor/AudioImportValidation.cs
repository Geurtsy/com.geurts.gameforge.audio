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
                using (var cancelled = AudioContentImport.Prepare(recipe)) { if (string.IsNullOrEmpty(cancelled.Summary)) throw new InvalidOperationException("Empty import summary"); }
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
                evidence.Add("PASS stable GUID, cancelled draft, repeat, conflict and Undo: " + Path.GetFileName(recipe));
            }
            var after = EditorSceneManager.GetSceneManagerSetup().Select(s => s.path + ":" + s.isLoaded + ":" + s.isActive).ToArray();
            if (!before.SequenceEqual(after)) throw new InvalidOperationException("Import changed open scenes");
            evidence.Add("PASS open scene setup preserved"); File.WriteAllLines(report, evidence); EditorApplication.Exit(0);
        }
        catch (Exception error) { File.WriteAllText(report, "FAIL\n" + error + "\n" + string.Join("\n", evidence)); UnityEngine.Debug.LogException(error); EditorApplication.Exit(1); }
    }
}
