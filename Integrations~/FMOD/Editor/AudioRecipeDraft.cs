// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;

namespace Geurts.GameForge.Audio.Editor
{
    /// <summary>Editable recipe data. Construction and validation create no files, native events or Unity assets.</summary>
    public sealed class AudioRecipeDraft
    {
        public string Id = "new_sound";
        public string DisplayName = "New sound";
        public string Source = "External/Audio/Incoming/Recording.wav";
        public string StudioProject = "External/Audio/FMOD/GeurtsAudio/GeurtsAudio.fspro";
        public string Template = "InterfaceOneShot";
        public string Category = "Interface";
        public float Gain = 1, MinimumDistance = 1, MaximumDistance = 20;
        public string LibraryPath = "Assets/_Project/Data/Audio/SoundLibrary.asset";
        public string EventPath => "event:/Geurts/" + Category + "/" + Id;
        public string DefinitionPath => "Assets/_Project/Data/Audio/Sounds/" + Id + ".asset";
        public string RecipePath => "External/Audio/Recipes/" + Id + ".json";
        public static readonly string[] Templates = { "InterfaceOneShot", "PositionalOneShot", "AttachedLoop", "AmbienceBed", "MusicCue", "DialogueLine" };
        public static readonly string[] Categories = { "Music", "SoundEffects", "Ambience", "Interface", "Dialogue" };

        /// <summary>Validates create-only paths and returns the exact recipe submitted to the same host-side authoring runner.</summary>
        public JObject Prepare()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Prepare content in Edit Mode.");
            if (!System.Text.RegularExpressions.Regex.IsMatch(Id ?? "", "^[a-z][a-z0-9]*(?:_[a-z0-9]+)*$") || Id.Length > 128) throw new InvalidDataException("Use a stable lower_snake_case identifier for new content. Existing imported IDs are retained.");
            if (Array.IndexOf(Templates, Template) < 0 || Array.IndexOf(Categories, Category) < 0) throw new InvalidDataException("Select a supported template and category.");
            if (!AudioValidation.Gain(Gain) || !AudioValidation.Finite(MinimumDistance) || !AudioValidation.Finite(MaximumDistance) || MinimumDistance <= 0 || MaximumDistance <= MinimumDistance) throw new InvalidDataException("Gain and distances are invalid.");
            if (!File.Exists(AudioContentImport.Resolve(Source, "External/Audio"))) throw new FileNotFoundException("Supply the recording before preparing a recipe.");
            if (!File.Exists(AudioContentImport.Resolve(StudioProject, "External/Audio"))) throw new FileNotFoundException("Create or select a native FMOD Studio project first.");
            if (File.Exists(AudioContentImport.Resolve(RecipePath, "External/Audio")) || File.Exists(AudioContentImport.Resolve(DefinitionPath, "Assets/_Project/Data/Audio")) || !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(DefinitionPath))) throw new InvalidDataException("The recipe or definition destination is occupied. Choose an unused ID; existing content is not overwritten.");
            AudioContentImport.Resolve(LibraryPath, "Assets/_Project/Data/Audio");
            bool spatial = Template == "PositionalOneShot" || Template == "AttachedLoop";
            bool loop = Template == "AttachedLoop" || Template == "AmbienceBed" || Template == "MusicCue";
            return new JObject {
                ["schemaVersion"] = 1, ["recipeId"] = Id, ["template"] = Template, ["templateVersion"] = "1.0.0",
                ["studioProject"] = StudioProject, ["sourceFiles"] = new JArray(Source), ["soundId"] = Id, ["displayName"] = DisplayName,
                ["category"] = Category, ["eventPath"] = EventPath, ["bankName"] = "Geurts" + Category,
                ["spatial"] = spatial ? new JObject { ["minimumDistanceMetres"] = MinimumDistance, ["maximumDistanceMetres"] = MaximumDistance } : null,
                ["playback"] = new JObject { ["loop"] = loop, ["gain"] = Gain, ["stopOnOwnerDisable"] = true },
                ["soundDefinitionPath"] = DefinitionPath, ["libraryPath"] = LibraryPath, ["mutationPolicy"] = "CreateOrUpdateOwnedFields", ["buildPlatform"] = "Desktop" };
        }

        /// <summary>Revalidates the complete current draft and exclusively creates its recipe file; native Apply remains explicit.</summary>
        public string CreateRecipe()
        {
            var recipe = Prepare(); string path = AudioContentImport.Resolve(RecipePath, "External/Audio");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(file, new System.Text.UTF8Encoding(false))) writer.Write(recipe.ToString(Formatting.Indented).Replace("\r\n", "\n").Replace("\n", "\r\n") + "\r\n");
            return path;
        }
    }
}
