// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Linq;
using System.IO;
using Geurts.GameForge.God.Editor;
using UnityEditor;
using UnityEngine;
namespace Geurts.GameForge.Audio.Editor
{
    /// <summary>Explicit Audio setup. Package installation uses only God's existing operation queue.</summary>
    public static class AudioSetup
    {
        public const string FmodPackageId = "com.geurts.gameforge.audio.fmod";
        public const string FmodVersion = "0.2.3";
        public const string FmodCommit = "db3e631fad149dac8a1319e8a76c281c9e3ce972";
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
        /// <returns>The AudioProjectConfiguration result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static AudioProjectConfiguration CreateConfiguration()
        {
            RequireEdit(); string path = EditorUtility.SaveFilePanelInProject("Create Unity Audio configuration", "DATA_Audio_UnityConfiguration", "asset", "Choose a project-owned Audio folder", "Assets/Resources/GeurtsGameForge/Audio"); if (string.IsNullOrEmpty(path)) return null;
            return CreateConfiguration(path);
        }
        /// <summary>The same explicit creation route as the window, with a caller-chosen new project asset path.</summary>
        /// <param name="path">Explicit destination or lookup path interpreted by this owner&apos;s documented asset or filesystem contract.</param>
        /// <returns>The AudioProjectConfiguration result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static AudioProjectConfiguration CreateConfiguration(string path)
        {
            RequireEdit(); RequireNewAssetPath(path);
            var configuration = ScriptableObject.CreateInstance<AudioProjectConfiguration>(); var library = ScriptableObject.CreateInstance<SoundLibrary>(); library.name = "DATA_Audio_SoundLibrary";
            try { AssetDatabase.CreateAsset(configuration, path); AssetDatabase.AddObjectToAsset(library, configuration); configuration.Library = library; EditorUtility.SetDirty(configuration); AssetDatabase.SaveAssetIfDirty(configuration); return configuration; }
            catch { if (!AssetDatabase.Contains(library)) UnityEngine.Object.DestroyImmediate(library); if (!AssetDatabase.Contains(configuration)) UnityEngine.Object.DestroyImmediate(configuration); throw; }
        }
        /// <summary>Creates a definition from a selected clip without changing any library or scene.</summary>
        /// <param name="clip">Caller-supplied AudioClip input selecting the clip for this operation.</param>
        /// <returns>The AudioSoundDefinition result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static AudioSoundDefinition CreateSound(AudioClip clip)
        {
            RequireEdit(); if (!clip) throw new InvalidOperationException("Select an AudioClip first.");
            string path = EditorUtility.SaveFilePanelInProject("Create Unity sound", "DATA_Audio_UnitySound", "asset", "Choose a project-owned Audio folder", "Assets/Resources/GeurtsGameForge/Audio"); if (string.IsNullOrEmpty(path)) return null;
            return CreateSound(clip, path);
        }
        /// <summary>The window's sound creation route with an explicit new project asset destination.</summary>
        /// <param name="clip">Caller-supplied AudioClip input selecting the clip for this operation.</param>
        /// <param name="path">Explicit destination or lookup path interpreted by this owner&apos;s documented asset or filesystem contract.</param>
        /// <returns>The AudioSoundDefinition result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static AudioSoundDefinition CreateSound(AudioClip clip, string path)
        {
            RequireEdit(); if (!clip) throw new InvalidOperationException("Select an AudioClip first."); RequireNewAssetPath(path);
            var sound = ScriptableObject.CreateInstance<AudioSoundDefinition>(); sound.Id = System.Text.RegularExpressions.Regex.Replace(clip.name.ToLowerInvariant(), "[^a-z0-9]+", "_").Trim('_'); if (string.IsNullOrEmpty(sound.Id)) sound.Id = "new_sound"; sound.DisplayName = clip.name; sound.Clip = clip;
            try { AssetDatabase.CreateAsset(sound, path); return sound; } catch { if (!AssetDatabase.Contains(sound)) UnityEngine.Object.DestroyImmediate(sound); throw; }
        }
        /// <summary>Rejects invalid or occupied asset paths before a new Audio asset is created.</summary>
        /// <param name="path">The requested new Audio asset path under Assets.</param>
        private static void RequireNewAssetPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !path.StartsWith("Assets/", StringComparison.Ordinal) || path.Contains("\\") || path.Split('/').Any(part => string.IsNullOrEmpty(part) || part == "." || part == "..") || !path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Choose a new .asset path inside Assets.", nameof(path));
            string blocked = ForgeAssetDestination.InspectNew(path, false); if (blocked != null) throw new InvalidOperationException(blocked);
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, "..")); string full = Path.GetFullPath(Path.Combine(project, path));
            if ((full + ".meta").Length >= 260 || File.Exists(full) || Directory.Exists(full) || File.Exists(full + ".meta") || Directory.Exists(full + ".meta") || !AssetDatabase.IsValidFolder(Path.GetDirectoryName(path).Replace('\\', '/'))) throw new InvalidOperationException("Choose an unused asset path in an existing project folder with a supported Windows asset and metadata path length. Existing files and identities were retained.");
            for (string folder = Path.GetDirectoryName(full); folder != null && folder.StartsWith(Application.dataPath, StringComparison.OrdinalIgnoreCase); folder = Path.GetDirectoryName(folder)) if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0) throw new InvalidOperationException("Choose a project-owned asset folder without linked or redirected directories.");
        }
        /// <summary>Updates only the selected bootstrap binding with Undo and leaves scene saving to its owner.</summary>
        /// <param name="owner">Caller-supplied GameObject input selecting the owner for this operation.</param>
        /// <param name="configuration">Caller-supplied AudioProjectConfiguration input selecting the configuration for this operation.</param>
        /// <param name="listener">Caller-supplied Component input selecting the listener for this operation.</param>
        public static void BindSelected(GameObject owner, AudioProjectConfiguration configuration, Component listener)
        {
            RequireEdit(); if (!owner || EditorUtility.IsPersistent(owner) || !configuration) throw new InvalidOperationException("Select a bootstrap scene object and Audio configuration.");
            string ownership = AudioSourceRules.BindingOwnership(owner); if (ownership != null) throw new InvalidOperationException(ownership);
            using (var backend = AudioBackends.Create(configuration.BackendId)) { string error = backend.Validate(configuration, listener); if (error != null) throw new InvalidOperationException(error); }
            var binding = owner.GetComponent<AudioBootstrapBinding>() ?? Undo.AddComponent<AudioBootstrapBinding>(owner); Undo.RecordObject(binding, "Configure Audio bootstrap");
            if (binding.Listener && binding.Listener != listener) binding.BackendListeners = (binding.BackendListeners ?? Array.Empty<Component>()).Concat(new[] { binding.Listener }).Distinct().ToArray();
            binding.Project = configuration; binding.Listener = listener; PrefabUtility.RecordPrefabInstancePropertyModifications(binding);
        }
        /// <summary>Checks optional Object Pooling without loading or initializing it.</summary>
        /// <param name="reason">Actionable explanation returned to the caller when the requested capability cannot proceed.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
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
        /// <summary>Blocks explicit Audio setup writes while the Editor cannot author safely.</summary>
        private static void RequireEdit() { string reason = ForgeEditorOperations.MutationReason(AudioBrick.PackageId); if (reason != null) throw new InvalidOperationException(reason); }
    }
}
