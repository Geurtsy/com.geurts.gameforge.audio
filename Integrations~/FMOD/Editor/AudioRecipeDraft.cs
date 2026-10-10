// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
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
        public string LibraryPath = "Assets/_Project/Data/Audio/DATA_Audio_FmodLibrary.asset";
        public string EventPath => "event:/Geurts/" + Category + "/" + Id;
        public string DefinitionPath => "Assets/_Project/Data/Audio/Sounds/" + AudioOutputPaths.SoundName(Id) + ".asset";
        public string RecipePath => "External/Audio/Recipes/" + Id + ".json";
        public static readonly string[] Templates = { "InterfaceOneShot", "PositionalOneShot", "AttachedLoop", "AmbienceBed", "MusicCue", "DialogueLine" };
        public static readonly string[] Categories = { "Music", "SoundEffects", "Ambience", "Interface", "Dialogue" };

        private IEnumerable<AudioSourceIssue> Fields()
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(Id ?? "", "^[a-z][a-z0-9]*(?:_[a-z0-9]+)*$") || Id.Length > 128) yield return new AudioSourceIssue("Creation", "Id", "Use a stable lower_snake_case identifier for new content. Existing imported IDs are retained.");
            if (Array.IndexOf(Templates, Template) < 0 || Array.IndexOf(Categories, Category) < 0) yield return new AudioSourceIssue("Creation", "Template / Category", "Select a supported template and category.");
            if (!AudioValidation.Gain(Gain) || !AudioValidation.Finite(MinimumDistance) || !AudioValidation.Finite(MaximumDistance) || MinimumDistance <= 0 || MaximumDistance <= MinimumDistance) yield return new AudioSourceIssue("Creation", "Gain / Distances", "Gain and distances are invalid.");
        }
        /// <summary>Reads source and destination metadata using the actual preparation rules, without preparing native content or writing files.</summary>
        /// <returns>The IEnumerable&lt;AudioSourceIssue&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public IEnumerable<AudioSourceIssue> DescribeConfiguration()
        {
            var issues = Fields().ToList();
            Check(issues, "Source", () => { if (!File.Exists(AudioContentImport.Resolve(Source, "External/Audio"))) throw new FileNotFoundException("Supply the recording before preparing a recipe."); });
            Check(issues, "StudioProject", () => { if (!File.Exists(AudioContentImport.Resolve(StudioProject, "External/Audio"))) throw new FileNotFoundException("Create or select a native FMOD Studio project first."); });
            Check(issues, "Destinations", CheckDestinations);
            return issues;
        }
        private static void Check(List<AudioSourceIssue> issues, string field, Action action)
        {
            try { action(); }
            catch (Exception error) when (error is InvalidDataException || error is IOException || error is ArgumentException) { issues.Add(new AudioSourceIssue("Creation", field, error.Message)); }
        }
        private void CheckDestinations()
        {
            string destination = AudioOutputPaths.RequireUnityOutput(DefinitionPath);
            string publishedDestination = AudioContentImport.Resolve("Assets/_Project/Data/Audio/Sounds/" + AudioOutputPaths.HistoricalTypedName("DATA_Audio_FmodSound", Id) + ".asset", "Assets/_Project/Data/Audio");
            AudioOutputPaths.RequireUnityOutput(LibraryPath);
            if (File.Exists(AudioContentImport.Resolve(RecipePath, "External/Audio")) || File.Exists(destination) || File.Exists(destination + ".meta") || File.Exists(publishedDestination) || File.Exists(publishedDestination + ".meta") || !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(DefinitionPath))) throw new InvalidDataException("The recipe or definition destination is occupied. Choose an unused ID; existing content is not overwritten.");
        }

        /// <summary>Validates create-only paths and returns the exact recipe submitted to the same host-side authoring runner.</summary>
        /// <returns>The JObject result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public JObject Prepare()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Prepare content in Edit Mode.");
            var invalid = Fields().FirstOrDefault(); if (invalid != null) throw new InvalidDataException(invalid.Message);
            if (!File.Exists(AudioContentImport.Resolve(Source, "External/Audio"))) throw new FileNotFoundException("Supply the recording before preparing a recipe.");
            if (!File.Exists(AudioContentImport.Resolve(StudioProject, "External/Audio"))) throw new FileNotFoundException("Create or select a native FMOD Studio project first.");
            CheckDestinations();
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
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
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
