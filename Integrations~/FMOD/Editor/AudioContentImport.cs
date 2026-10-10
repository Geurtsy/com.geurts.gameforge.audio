// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using FMODUnity;
using Geurts.GameForge.God;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Geurts.GameForge.Audio.Editor
{
    /// <summary>Explicit native Unity asset import with stable GUIDs and stale-draft checks. Does not save scenes.</summary>
    public static class AudioContentImport
    {
        /// <summary>Supplies the isolated draft validation workflow; it is not imported as ordinary package functionality.</summary>
        public sealed class Draft : IDisposable
        {
            internal string RecipePath, RecipeHash, IndexPath, IndexHash, RecordPath, RecordHash;
            internal JObject Recipe, Native, Imported, Mix;
            public string Summary { get; internal set; }
            public string Outcome { get; internal set; }
            /// <summary>Cancels the in-memory draft without creating or deleting project assets.</summary>
            public void Dispose() { Recipe = null; Native = null; Imported = null; Mix = null; }
        }
        private static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        private static string Hash(string path)
        {
            if (!File.Exists(path)) return "absent";
            using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        internal static string Resolve(string relative, string prefix)
        {
            if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative) || relative.Contains("\\") || relative.Contains(":")) throw new InvalidDataException("Use a project-relative path.");
            string full = Path.GetFullPath(Path.Combine(Root, relative));
            string allowed = Path.GetFullPath(Path.Combine(Root, prefix)).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!full.StartsWith(allowed, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Path is outside the Audio content boundary.");
            for (FileSystemInfo item = new FileInfo(full); item != null; item = item is FileInfo file ? file.Directory : ((DirectoryInfo)item).Parent)
                if (item.Exists && (item.Attributes & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Reparse points are not allowed in Audio authoring paths.");
            return full;
        }
        /// <summary>Verifies the complete Desktop bank set and hashes before preview or import; throws for stale or invalid content.</summary>
        /// <param name="bankDirectory">Caller-supplied string input selecting the bank directory for this operation.</param>
        /// <returns>The JObject result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static JObject VerifyBundle(string bankDirectory)
        {
            string full = Path.GetFullPath(bankDirectory);
            string relative = Path.GetRelativePath(Root, Path.Combine(full, "Master.bank")).Replace('\\', '/');
            Resolve(relative, "External/Audio");
            string manifestPath = Path.Combine(full, "../../AudioContentManifest.json");
            var manifest = JObject.Parse(File.ReadAllText(manifestPath));
            if (manifest.Value<int>("schemaVersion") != 1 || manifest.Value<bool>("usable") != true || manifest.Value<string>("platform") != "Desktop") throw new InvalidDataException("The Audio bank bundle is not a usable Desktop build.");
            var expected = new HashSet<string>(StringComparer.Ordinal);
            foreach (var bank in (JArray)manifest["banks"])
            {
                string name = bank.Value<string>("name");
                if (Path.GetFileName(name) != name || !name.EndsWith(".bank", StringComparison.Ordinal) || !expected.Add(name)) throw new InvalidDataException("Invalid bank manifest entry.");
                string path = Resolve(Path.GetRelativePath(Root, Path.Combine(full, name)).Replace('\\', '/'), "External/Audio");
                if (Hash(path) != bank.Value<string>("sha256")) throw new InvalidDataException("Bank hash mismatch: " + name);
            }
            if (!expected.Contains("Master.bank") || !expected.Contains("Master.strings.bank")) throw new InvalidDataException("The complete master/strings bank set is required.");
            if (!expected.SetEquals(Directory.GetFiles(full, "*.bank").Select(Path.GetFileName))) throw new InvalidDataException("Unexpected bank files are present; rebuild a coherent bundle.");
            return manifest;
        }
        /// <summary>Prepares an in-memory draft. Opening or cancelling the draft creates no assets.</summary>
        /// <param name="recipePath">Caller-supplied string input selecting the recipe path for this operation.</param>
        /// <returns>The Draft result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static Draft Prepare(string recipePath)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Authoring is unavailable in Play Mode.");
            recipePath = Resolve(Path.GetRelativePath(Root, recipePath).Replace('\\', '/'), "External/Audio");
            var recipe = JObject.Parse(File.ReadAllText(recipePath));
            if (recipe.Value<int>("schemaVersion") != 1) throw new InvalidDataException("Unsupported recipe schema.");
            string studio = Resolve(recipe.Value<string>("studioProject"), "External/Audio");
            string studioRoot = Path.GetDirectoryName(studio);
            var manifest = VerifyBundle(Path.Combine(studioRoot, "Build/Desktop"));
            string indexPath = Path.Combine(studioRoot, "geurts-audio-ownership.json");
            var index = JObject.Parse(File.ReadAllText(indexPath));
            var mix = index["mixSnapshot"] as JObject;
            if (mix == null || !JToken.DeepEquals(mix, manifest["mixSnapshot"])) throw new InvalidDataException("The authored dialogue mix snapshot is missing or differs from the built manifest.");
            var native = index["recipes"]?[recipe.Value<string>("recipeId")] as JObject;
            if (native == null || !((JArray)manifest["events"]).Any(entry => entry.Value<string>("eventGuid") == native.Value<string>("eventGuid") && entry.Value<string>("planHash") == native.Value<string>("planHash"))) throw new InvalidDataException("This recipe has not been applied and built.");
            if (!EquivalentRecipe(recipe, native["recipe"])) throw new InvalidDataException("Recipe content differs from its validated authoring record. Apply and build it again.");
            foreach (var source in (JArray)recipe["sourceFiles"])
            {
                int i = ((JArray)recipe["sourceFiles"]).IndexOf(source);
                if (Hash(Resolve(source.Value<string>(), "External/Audio")) != native["sourceHashes"]?[i]?.Value<string>()) throw new InvalidDataException("Source recording changed since authoring.");
            }
            string assetPath = recipe.Value<string>("soundDefinitionPath"); AudioOutputPaths.RequireUnityOutput(assetPath);
            string libraryPath = recipe.Value<string>("libraryPath"); AudioOutputPaths.RequireUnityOutput(libraryPath);
            if (!assetPath.EndsWith(".asset", StringComparison.Ordinal) || !libraryPath.EndsWith(".asset", StringComparison.Ordinal)) throw new InvalidDataException("Select .asset destinations.");
            string recordPath = Path.Combine(studioRoot, "geurts-audio-unity-ownership.json");
            var imported = File.Exists(recordPath) ? JObject.Parse(File.ReadAllText(recordPath)) : new JObject();
            CheckOwned(imported, assetPath); CheckOwned(imported, libraryPath);
            return new Draft { RecipePath = recipePath, RecipeHash = Hash(recipePath), Recipe = recipe, Native = native, Mix = mix, IndexPath = indexPath, IndexHash = Hash(indexPath), RecordPath = recordPath, RecordHash = Hash(recordPath), Imported = imported, Summary = "Import " + recipe.Value<string>("soundId") + " into " + assetPath + ", plus the owned Core group, dialogue snapshot and project/library registrations. Existing unrelated scenes and FMOD settings are not edited." };
        }
        // Studio's JavaScript writer emits 1 for source 1.0. Compare numeric values exactly while
        // retaining type, member and order checks for every nonnumeric field and array.
        internal static bool EquivalentRecipe(JToken left, JToken right)
        {
            if (left == null || right == null) return left == right;
            bool leftNumeric = left.Type == JTokenType.Integer || left.Type == JTokenType.Float;
            bool rightNumeric = right.Type == JTokenType.Integer || right.Type == JTokenType.Float;
            if (leftNumeric && rightNumeric)
            {
                try { return left.Value<decimal>() == right.Value<decimal>(); }
                catch (OverflowException) { return false; }
            }
            if (left.Type != right.Type) return false;
            if (left is JObject first && right is JObject second)
                return first.Count == second.Count && first.Properties().All(property => second.TryGetValue(property.Name, out var value) && EquivalentRecipe(property.Value, value));
            if (left is JArray firstArray && right is JArray secondArray)
                return firstArray.Count == secondArray.Count && firstArray.Zip(secondArray, EquivalentRecipe).All(equal => equal);
            return JToken.DeepEquals(left, right);
        }
        private static void CheckOwned(JObject ownership, string path)
        {
            string guid = AssetDatabase.AssetPathToGUID(path);
            if (string.IsNullOrEmpty(guid))
            {
                if (ownership[path] != null) throw new InvalidDataException("Owned Unity asset was removed: " + path);
                string full = Resolve(path, "Assets/_Project/Data/Audio");
                if (File.Exists(full) || File.Exists(full + ".meta")) throw new InvalidDataException("Unowned Unity asset or metadata already exists: " + path);
                return;
            }
            if (ownership[path]?.Value<string>("guid") != guid) throw new InvalidDataException("Unowned or replaced Unity asset: " + path);
            var asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (asset is SoundDefinition sound && ownership[path]?.Value<string>("state") != State(sound)) throw new InvalidDataException("Tool-owned sound fields were manually changed: " + path);
            if (asset is AudioBankGroup bank && ownership[path]?.Value<string>("state") != BankState(bank)) throw new InvalidDataException("Tool-owned bank fields were manually changed: " + path);
            if (asset is AudioProjectDefinition project && ownership[path]?.Value<string>("state") != ProjectState(project)) throw new InvalidDataException("The generated project configuration was manually changed: " + path);
            if (asset is SoundLibrary library && ownership[path]?["entries"] is JArray entries)
                foreach (string entry in entries.Values<string>()) if (!library.Sounds.Any(sound => AssetGuid(sound) == entry)) throw new InvalidDataException("An owned library entry was removed: " + path);
        }
        private static string State(SoundDefinition sound) => string.Join("|", sound.Id, sound.DisplayName, sound.Category, sound.Event.Guid, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(sound.BankGroup)), sound.Mode, sound.Gain.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
        private static string BankState(AudioBankGroup bank) => bank.Id + "|" + bank.PreloadSamples + "|" + string.Join("|", bank.Banks);
        private static string AssetGuid(UnityEngine.Object asset) => asset ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(asset)) : string.Empty;
        private static string ProjectState(AudioProjectDefinition project) => new JObject {
            ["library"] = AssetGuid(project.Library), ["startup"] = new JArray(project.StartupGroups.Select(AssetGuid)), ["optional"] = new JArray(project.OptionalGroups.Select(AssetGuid)),
            ["defaultAmbience"] = AssetGuid(project.DefaultAmbience), ["duck"] = AssetGuid(project.DialogueDuckSnapshot), ["capacity"] = project.ManagedCapacity,
            ["timeout"] = project.PreparationTimeout, ["focus"] = project.MuteWhenUnfocused,
            ["categories"] = new JArray(project.Categories.Select(mapping => new JObject { ["category"] = (int)mapping.Category, ["vca"] = mapping.VcaPath })) }.ToString(Formatting.None);
        private static T Asset<T>(string path, JObject ownership) where T : ScriptableObject
        {
            CheckOwned(ownership, path);
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing) return existing;
            if (AssetDatabase.LoadMainAssetAtPath(path)) throw new InvalidDataException("Asset type mismatch: " + path);
            string folder = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(folder);
            var created = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(created, path); Undo.RegisterCreatedObjectUndo(created, "Create Audio content");
            ownership[path] = new JObject { ["guid"] = AssetDatabase.AssetPathToGUID(path) };
            return created;
        }
        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/'); EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
        /// <summary>Applies only this draft's owned assets. Stale drafts reject before any mutation.</summary>
        /// <param name="draft">Caller-supplied Draft input selecting the draft for this operation.</param>
        /// <returns>The SoundDefinition result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static SoundDefinition Apply(Draft draft)
        {
            if (draft?.Recipe == null || EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Prepare a current draft in Edit Mode.");
            if (Hash(draft.RecipePath) != draft.RecipeHash || Hash(draft.IndexPath) != draft.IndexHash || Hash(draft.RecordPath) != draft.RecordHash) throw new InvalidDataException("Draft became stale. Prepare it again.");
            using (var refreshed = Prepare(draft.RecipePath)) { }
            AudioPreview.Stop();
            string soundPath = draft.Recipe.Value<string>("soundDefinitionPath"), libraryPath = draft.Recipe.Value<string>("libraryPath");
            string bankName = draft.Recipe.Value<string>("bankName");
            string bankPath = AudioOutputPaths.Generated(draft.Imported, "Assets/_Project/Data/Audio/Banks/" + bankName + ".asset", "Assets/_Project/Data/Audio/Banks/" + AudioOutputPaths.TypedName("DATA_Audio_FmodBankGroup", bankName) + ".asset", "Assets/_Project/Data/Audio/Banks/" + AudioOutputPaths.HistoricalTypedName("DATA_Audio_FmodBankGroup", bankName) + ".asset");
            string corePath = AudioOutputPaths.Generated(draft.Imported, "Assets/_Project/Data/Audio/Banks/Core.asset", "Assets/_Project/Data/Audio/Banks/DATA_Audio_FmodBankGroupCore.asset", "Assets/_Project/Data/Audio/Banks/DATA_Audio_FmodBankGroup_Core.asset");
            string projectPath = AudioOutputPaths.Generated(draft.Imported, "Assets/_Project/Data/Audio/AudioProject.asset", "Assets/_Project/Data/Audio/DATA_Audio_FmodProject.asset");
            string duckPath = AudioOutputPaths.Generated(draft.Imported, "Assets/_Project/Data/Audio/Sounds/DialogueDuckSnapshot.asset", "Assets/_Project/Data/Audio/Sounds/DATA_Audio_FmodSoundDialogueDuckSnapshot.asset", "Assets/_Project/Data/Audio/Sounds/DATA_Audio_FmodSound_DialogueDuckSnapshot.asset");
            foreach (string path in new[] { soundPath, libraryPath, bankPath, corePath, projectPath, duckPath }) AudioOutputPaths.RequireUnityOutput(path);
            CheckOwned(draft.Imported, bankPath);
            CheckOwned(draft.Imported, corePath); CheckOwned(draft.Imported, projectPath);
            CheckOwned(draft.Imported, duckPath);
            var existingLibrary = AssetDatabase.LoadAssetAtPath<SoundLibrary>(libraryPath);
            var existingSound = AssetDatabase.LoadAssetAtPath<SoundDefinition>(soundPath);
            if (existingLibrary && existingLibrary.Sounds.Any(item => item && item != existingSound && item.Id == draft.Recipe.Value<string>("soundId"))) throw new InvalidDataException("Library already contains this sound ID.");
            var existingDuck = AssetDatabase.LoadAssetAtPath<SoundDefinition>(duckPath);
            if (existingSound && existingDuck && existingDuck.Event.Guid == FMOD.GUID.Parse(draft.Mix.Value<string>("guid")) && draft.Imported[soundPath]?.Value<string>("planHash") == draft.Native.Value<string>("planHash")) { draft.Outcome = "Unchanged"; return existingSound; }
            var bank = Asset<AudioBankGroup>(bankPath, draft.Imported);
            Undo.RecordObject(bank, "Import Audio bank group"); if (string.IsNullOrEmpty(bank.Id)) bank.Id = System.Text.RegularExpressions.Regex.Replace(bankName, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant(); bank.Banks = new[] { bankName }; bank.PreloadSamples = true;
            var sound = Asset<SoundDefinition>(soundPath, draft.Imported);
            Undo.RecordObject(sound, "Import Audio definition");
            sound.Id = draft.Recipe.Value<string>("soundId"); sound.DisplayName = draft.Recipe.Value<string>("displayName"); sound.BankGroup = bank;
            sound.Event = new EventReference { Guid = FMOD.GUID.Parse(draft.Native.Value<string>("eventGuid")), Path = draft.Native["state"].Value<string>("path") };
            string category = draft.Recipe.Value<string>("category");
            sound.Category = category == "SoundEffects" ? FORGE_AUDIO_CATEGORY.SOUND_EFFECTS : (FORGE_AUDIO_CATEGORY)Enum.Parse(typeof(FORGE_AUDIO_CATEGORY), category.ToUpperInvariant());
            bool spatial = draft.Native["state"].Value<bool>("spatial"), loop = draft.Native.Value<bool>("loop");
            sound.Mode = loop ? (spatial ? AUDIO_PLAYBACK_MODE.LOOP_3D : AUDIO_PLAYBACK_MODE.LOOP_2D) : (spatial ? AUDIO_PLAYBACK_MODE.ONE_SHOT_3D : AUDIO_PLAYBACK_MODE.ONE_SHOT_2D);
            sound.Gain = draft.Recipe["playback"].Value<float>("gain");
            var library = Asset<SoundLibrary>(libraryPath, draft.Imported);
            if (library.Sounds.Any(item => item && item != sound && item.Id == sound.Id)) throw new InvalidDataException("Library already contains this sound ID.");
            Undo.RecordObject(library, "Register Audio definition");
            if (!library.Sounds.Contains(sound)) library.Sounds = library.Sounds.Concat(new[] { sound }).ToArray();
            var core = Asset<AudioBankGroup>(corePath, draft.Imported);
            Undo.RecordObject(core, "Import Audio core group"); if (string.IsNullOrEmpty(core.Id)) core.Id = "core"; core.Banks = new[] { "Master", "Master.strings", "GeurtsMix" }; core.PreloadSamples = false;
            var duck = Asset<SoundDefinition>(duckPath, draft.Imported);
            Undo.RecordObject(duck, "Import Audio dialogue snapshot");
            if (string.IsNullOrEmpty(duck.Id)) duck.Id = "geurts_dialogue_duck"; duck.DisplayName = "Dialogue duck · Music -6 dB / Ambience -3 dB";
            duck.Event = new EventReference { Guid = FMOD.GUID.Parse(draft.Mix.Value<string>("guid")), Path = draft.Mix["state"].Value<string>("path") };
            duck.Category = FORGE_AUDIO_CATEGORY.DIALOGUE; duck.BankGroup = core; duck.Mode = AUDIO_PLAYBACK_MODE.LOOP_2D; duck.Gain = 1;
            bool newProject = !AssetDatabase.LoadAssetAtPath<AudioProjectDefinition>(projectPath);
            var project = Asset<AudioProjectDefinition>(projectPath, draft.Imported);
            Undo.RecordObject(project, "Update generated Audio project"); project.Library = library; project.DialogueDuckSnapshot = duck;
            if (newProject)
            {
                project.Categories = new[] {
                    new AudioCategoryMapping { Category = FORGE_AUDIO_CATEGORY.MASTER, VcaPath = "vca:/GeurtsMaster" },
                    new AudioCategoryMapping { Category = FORGE_AUDIO_CATEGORY.MUSIC, VcaPath = "vca:/GeurtsMusic" },
                    new AudioCategoryMapping { Category = FORGE_AUDIO_CATEGORY.SOUND_EFFECTS, VcaPath = "vca:/GeurtsSoundEffects" },
                    new AudioCategoryMapping { Category = FORGE_AUDIO_CATEGORY.AMBIENCE, VcaPath = "vca:/GeurtsAmbience" },
                    new AudioCategoryMapping { Category = FORGE_AUDIO_CATEGORY.INTERFACE, VcaPath = "vca:/GeurtsInterface" },
                    new AudioCategoryMapping { Category = FORGE_AUDIO_CATEGORY.DIALOGUE, VcaPath = "vca:/GeurtsDialogue" } };
            }
            if (!project.StartupGroups.Contains(core)) project.StartupGroups = project.StartupGroups.Concat(new[] { core }).ToArray();
            if (sound.Category == FORGE_AUDIO_CATEGORY.INTERFACE)
            { if (!project.StartupGroups.Contains(bank)) project.StartupGroups = project.StartupGroups.Concat(new[] { bank }).ToArray(); }
            else if (!project.OptionalGroups.Contains(bank) && !project.StartupGroups.Contains(bank)) project.OptionalGroups = project.OptionalGroups.Concat(new[] { bank }).ToArray();
            draft.Imported[soundPath] = new JObject { ["guid"] = AssetDatabase.AssetPathToGUID(soundPath), ["state"] = State(sound), ["planHash"] = draft.Native.Value<string>("planHash") };
            var libraryEntries = draft.Imported[libraryPath]?["entries"] as JArray ?? new JArray();
            string soundGuid = AssetGuid(sound);
            if (!libraryEntries.Values<string>().Contains(soundGuid)) libraryEntries.Add(soundGuid);
            draft.Imported[libraryPath] = new JObject { ["guid"] = AssetGuid(library), ["entries"] = libraryEntries };
            draft.Imported[bankPath] = new JObject { ["guid"] = AssetDatabase.AssetPathToGUID(bankPath), ["state"] = BankState(bank) };
            draft.Imported[corePath] = new JObject { ["guid"] = AssetDatabase.AssetPathToGUID(corePath), ["state"] = BankState(core) };
            draft.Imported[duckPath] = new JObject { ["guid"] = AssetGuid(duck), ["state"] = State(duck) };
            foreach (var asset in new UnityEngine.Object[] { bank, sound, library, core, project, duck }) { EditorUtility.SetDirty(asset); AssetDatabase.SaveAssetIfDirty(asset); }
            draft.Imported[projectPath] = new JObject { ["guid"] = AssetDatabase.AssetPathToGUID(projectPath), ["state"] = ProjectState(project) };
            File.WriteAllText(draft.RecordPath, draft.Imported.ToString(Formatting.Indented));
            draft.Outcome = "Imported";
            return sound;
        }
    }
}
