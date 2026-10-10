// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using FMODUnity;
using UnityEditor;
using UnityEngine;

namespace Geurts.GameForge.Audio.Editor
{
    /// <summary>Explicit, targeted setup operations shared by the Audio window and local automation.</summary>
    public static class FmodAudioSetup
    {
        /// <summary>Checks the installed optional provider without loading banks, installing packages or starting a service.</summary>
        /// <param name="reason">Actionable explanation returned to the caller when the requested capability cannot proceed.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public static bool PoolingAvailable(out string reason)
        {
            foreach (var package in UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages())
            {
                if (package.name != "com.geurts.gameforge.objectpooling") continue;
                if (Version.TryParse(package.version, out var version) && version >= new Version(0, 4, 0))
                { reason = "Object Pooling " + package.version + " supports the shared lifecycle and completion contracts."; return true; }
                reason = "Update Object Pooling to 0.4.0 or newer through Game Forge God to enable FMOD pooling."; return false;
            }
            reason = "Install Object Pooling through Game Forge God to enable FMOD pooling. Audio works independently."; return false;
        }

        /// <summary>Adds Audio's completion component to the selected object with Undo; scene and prefab saving remain explicit.</summary>
        public static void AddPoolingToSelected()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Select and edit a prefab in Edit Mode.");
            if (!PoolingAvailable(out string reason)) throw new InvalidOperationException(reason);
            if (!AudioProjectDefaults.ReadFmodPoolingEnabled()) throw new InvalidOperationException("Enable FMOD Object Pooling first.");
            var selected = Selection.activeGameObject;
            if (!selected) throw new InvalidOperationException("Select the intended pooled object or open its prefab first.");
            if (EditorUtility.IsPersistent(selected)) throw new InvalidOperationException("Open the prefab in Prefab Mode before adding its FMOD component.");
            if (selected.GetComponent<Geurts.GameForge.ObjectPooling.FMOD.ObjectPoolFmodCompletion>()) return;
            var component = Undo.AddComponent<Geurts.GameForge.ObjectPooling.FMOD.ObjectPoolFmodCompletion>(selected);
            PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            EditorUtility.SetDirty(component);
        }
        /// <summary>Copies the native-created blank template only into an unused project-owned Audio directory.</summary>
        /// <param name="relativeDirectory">Caller-supplied string input selecting the relative directory for this operation.</param>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static string CreateStudioProject(string relativeDirectory)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Create source content in Edit Mode.");
            string destination = AudioContentImport.Resolve(relativeDirectory + "/GeurtsAudio.fspro", "External/Audio");
            string directory = Path.GetDirectoryName(destination);
            if (Directory.Exists(directory) || File.Exists(directory)) throw new IOException("The Studio project directory must be unused.");
            string package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(FmodAudioSetup).Assembly).resolvedPath;
            string source = Path.Combine(package, "Tools~/AudioAuthoring/Templates/BlankProject");
            string[] files = Directory.GetFiles(source, "*", SearchOption.AllDirectories);
            if (!File.Exists(Path.Combine(source, "GeurtsAudio.fspro"))) throw new FileNotFoundException("Native-created template is missing.");
            foreach (string file in files)
            {
                string relative = Path.GetRelativePath(source, file);
                string output = AudioContentImport.Resolve((relativeDirectory + "/" + relative).Replace('\\', '/'), "External/Audio");
                Directory.CreateDirectory(Path.GetDirectoryName(output)); File.Copy(file, output, false);
            }
            return destination;
        }

        /// <summary>Exports verified banks and selected Unity content without redistributing FMOD, licensed tools or recordings.</summary>
        /// <param name="project">Caller-supplied AudioProjectDefinition input selecting the project for this operation.</param>
        /// <param name="bankDirectory">Caller-supplied string input selecting the bank directory for this operation.</param>
        /// <param name="relativeDirectory">Caller-supplied string input selecting the relative directory for this operation.</param>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static string ExportConsumerBundle(AudioProjectDefinition project, string bankDirectory, string relativeDirectory)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !project || project.Validate() != null) throw new InvalidOperationException("Select a valid Audio project in Edit Mode.");
            var manifest = AudioContentImport.VerifyBundle(bankDirectory);
            string destination = AudioContentImport.Resolve(relativeDirectory + "/AudioContentManifest.json", "External/Audio/Exports");
            string directory = Path.GetDirectoryName(destination);
            if (Directory.Exists(directory) || File.Exists(directory)) throw new IOException("Export destination must be unused.");
            var paths = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            Action<UnityEngine.Object> include = asset => { if (!asset) return; string path = AssetDatabase.GetAssetPath(asset); AudioContentImport.Resolve(path, "Assets/_Project/Data/Audio"); if (EditorUtility.IsDirty(asset)) throw new InvalidOperationException("Save pending content edits before exporting: " + path); paths.Add(path); };
            include(project); include(project.Library);
            foreach (var group in project.StartupGroups) include(group);
            foreach (var group in project.OptionalGroups) include(group);
            foreach (var shared in project.Library.Sounds) { var sound = FmodAudioBackend.Assignment(shared); if (!sound) throw new InvalidDataException("Missing FMOD sound assignment: " + shared.Id); AudioMetadata.Inspect(sound, bankDirectory); include(shared); include(sound); include(sound.BankGroup); }
            include(project.DefaultAmbience); include(project.DialogueDuckSnapshot);
            Directory.CreateDirectory(Path.Combine(directory, "Build/Desktop"));
            foreach (string file in Directory.GetFiles(bankDirectory, "*.bank")) File.Copy(file, Path.Combine(directory, "Build/Desktop", Path.GetFileName(file)), false);
            File.WriteAllText(destination, manifest.ToString());
            AssetDatabase.ExportPackage(new System.Collections.Generic.List<string>(paths).ToArray(), Path.Combine(directory, "AudioContent.unitypackage"), ExportPackageOptions.Default);
            return directory;
        }

        /// <summary>Configures a verified bank-only source and explicit bank loading, saving only the FMOD settings asset.</summary>
        /// <param name="bankDirectory">Caller-supplied string input selecting the bank directory for this operation.</param>
        public static void ConfigureBuiltBanks(string bankDirectory)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Configure banks in Edit Mode.");
            AudioContentImport.VerifyBundle(bankDirectory);
            var settings = Settings.Instance;
            if (EditorUtility.IsDirty(settings)) throw new InvalidOperationException("FMOD settings contain unsaved edits. Save or undo those edits before configuring Audio.");
            AudioPreview.Stop(); Undo.RecordObject(settings, "Configure Geurts Audio built banks");
            settings.HasSourceProject = false; settings.HasPlatforms = false;
            settings.SourceBankPath = Path.GetRelativePath(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), Path.GetFullPath(bankDirectory)).Replace('\\', '/');
            settings.ImportType = ImportType.StreamingAssets; settings.BankLoadType = BankLoadType.None;
            settings.AutomaticEventLoading = false; settings.AutomaticSampleLoading = false;
            EditorUtility.SetDirty(settings); AssetDatabase.SaveAssetIfDirty(settings);
            EventManager.RefreshBanks();
        }

        /// <summary>Adds or updates the selected scene object's binding with Undo; never saves a scene or chooses a listener implicitly.</summary>
        /// <param name="owner">Caller-supplied GameObject input selecting the owner for this operation.</param>
        /// <param name="project">Caller-supplied AudioProjectDefinition input selecting the project for this operation.</param>
        /// <param name="listener">Caller-supplied StudioListener input selecting the listener for this operation.</param>
        /// <returns>The AudioBootstrapBinding result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static AudioBootstrapBinding BindSelected(GameObject owner, AudioProjectDefinition project, StudioListener listener)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Configure the binding in Edit Mode.");
            if (!owner || !owner.scene.IsValid() || EditorUtility.IsPersistent(owner)) throw new InvalidOperationException("Select the intended bootstrap object in a loaded scene.");
            if (!project || project.Validate() != null || !listener || !listener.gameObject.scene.IsValid()) throw new InvalidOperationException("Assign a valid Audio project and the intended scene listener.");
            var binding = owner.GetComponent<AudioBootstrapBinding>();
            if (!binding) binding = Undo.AddComponent<AudioBootstrapBinding>(owner);
            Undo.RecordObject(binding, "Configure Audio bootstrap binding"); binding.Project = project; binding.Listener = listener;
            PrefabUtility.RecordPrefabInstancePropertyModifications(binding);
            return binding;
        }
    }
}
