// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Linq;
using Geurts.GameForge.God.Editor;
using UnityEditor;
using UnityEngine;
namespace Geurts.GameForge.Audio.Editor
{
    /// <summary>Explicit Audio setup. Package installation uses only God's existing operation queue.</summary>
    public static class AudioSetup
    {
        public const string FmodPackageId = "com.geurts.gameforge.audio.fmod";
        public const string FmodVersion = "0.1.0";
        public const string FmodCommit = "bc74fdfef370d59a318cb64e8397635fa721b6da";
        /// <summary>Installs the immutable optional package after the licensed vendor is present; it never selects FMOD automatically.</summary>
        public static void InstallFmod()
        {
            if (Type.GetType("FMODUnity.RuntimeManager, FMODUnity") == null) throw new InvalidOperationException("Import licensed FMOD for Unity 2.03.14 explicitly before installing its Audio integration.");
            var version = Type.GetType("FMOD.VERSION, FMODUnity")?.GetField("number");
            if (version == null || Convert.ToUInt32(version.GetRawConstantValue()) != 0x00020314) throw new InvalidOperationException("Install the validated FMOD for Unity 2.03.14 vendor, or choose a matching future Audio integration. No vendor files were changed.");
            var job = new PackageJob { id = FmodPackageId, name = "Audio FMOD integration", version = FmodVersion, commit = FmodCommit, source = "https://github.com/Geurtsy/com.geurts.gameforge.audio.git?path=/Integrations~/FMOD#" + FmodCommit };
            if (!PackageOperations.instance.Begin(new[] { job }, true)) throw new InvalidOperationException("God's package queue is busy. Review its operation status and retry.");
        }
        /// <summary>Creates one Unity configuration and library at an explicitly chosen project path.</summary>
        public static AudioProjectConfiguration CreateConfiguration()
        {
            RequireEdit(); string path = EditorUtility.SaveFilePanelInProject("Create Unity Audio configuration", "audio_configuration", "asset", "Choose a project-owned Audio folder", "Assets/Resources/GeurtsGameForge/Audio"); if (string.IsNullOrEmpty(path)) return null;
            var configuration = ScriptableObject.CreateInstance<AudioProjectConfiguration>(); var library = ScriptableObject.CreateInstance<SoundLibrary>(); library.name = "sound_library";
            AssetDatabase.CreateAsset(configuration, path); AssetDatabase.AddObjectToAsset(library, configuration); configuration.Library = library; EditorUtility.SetDirty(configuration); AssetDatabase.SaveAssetIfDirty(configuration); return configuration;
        }
        /// <summary>Creates a definition from a selected clip without changing any library or scene.</summary>
        public static AudioSoundDefinition CreateSound(AudioClip clip)
        {
            RequireEdit(); if (!clip) throw new InvalidOperationException("Select an AudioClip first.");
            string path = EditorUtility.SaveFilePanelInProject("Create Unity sound", "sound_definition", "asset", "Choose a project-owned Audio folder", "Assets/Resources/GeurtsGameForge/Audio"); if (string.IsNullOrEmpty(path)) return null;
            var sound = ScriptableObject.CreateInstance<AudioSoundDefinition>(); sound.Id = System.Text.RegularExpressions.Regex.Replace(clip.name.ToLowerInvariant(), "[^a-z0-9]+", "_").Trim('_'); if (string.IsNullOrEmpty(sound.Id)) sound.Id = "new_sound"; sound.DisplayName = clip.name; sound.Clip = clip; AssetDatabase.CreateAsset(sound, path); return sound;
        }
        /// <summary>Updates only the selected bootstrap binding with Undo and leaves scene saving to its owner.</summary>
        public static void BindSelected(GameObject owner, AudioProjectConfiguration configuration, Component listener)
        {
            RequireEdit(); if (!owner || EditorUtility.IsPersistent(owner) || !configuration) throw new InvalidOperationException("Select a bootstrap scene object and Audio configuration.");
            using (var backend = AudioBackends.Create(configuration.BackendId)) { string error = backend.Validate(configuration, listener); if (error != null) throw new InvalidOperationException(error); }
            var binding = owner.GetComponent<AudioBootstrapBinding>() ?? Undo.AddComponent<AudioBootstrapBinding>(owner); Undo.RecordObject(binding, "Configure Audio bootstrap");
            if (binding.Listener && binding.Listener != listener) binding.BackendListeners = (binding.BackendListeners ?? Array.Empty<Component>()).Concat(new[] { binding.Listener }).Distinct().ToArray();
            binding.Project = configuration; binding.Listener = listener; PrefabUtility.RecordPrefabInstancePropertyModifications(binding);
        }
        /// <summary>Checks optional Object Pooling without loading or initializing it.</summary>
        public static bool PoolingAvailable(out string reason)
        {
            foreach (var package in UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages()) if (package.name == "com.geurts.gameforge.objectpooling")
            { bool valid = Version.TryParse(package.version, out var version) && version >= new Version(0, 4, 0); reason = valid ? "Object Pooling supports optional Audio completion." : "Update Object Pooling to 0.4.0 or newer."; return valid; }
            reason = "Install Object Pooling through God to use completion cooperation. Audio remains independent."; return false;
        }
        /// <summary>Adds a shared generation-bound completion component with Undo.</summary>
        public static void AddPoolingToSelected()
        {
            RequireEdit(); if (!PoolingAvailable(out string reason)) throw new InvalidOperationException(reason); var selected = Selection.activeGameObject;
            if (!selected || EditorUtility.IsPersistent(selected)) throw new InvalidOperationException("Select a scene object or open the prefab in Prefab Mode.");
            if (!selected.GetComponent<AudioPoolCompletion>()) Undo.AddComponent<AudioPoolCompletion>(selected);
        }
        private static void RequireEdit() { if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit setup outside Play Mode."); }
    }
}
