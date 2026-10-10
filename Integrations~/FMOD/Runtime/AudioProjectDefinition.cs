// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Geurts.GameForge.Audio
{
    [Serializable]
    public struct AudioCategoryMapping
    {
        public FORGE_AUDIO_CATEGORY Category;
        [Tooltip("An explicitly owned VCA path, for example vca:/GeurtsMusic.")] public string VcaPath;
    }

    /// <summary>Supplies the isolated audio project definition validation workflow; it is not imported as ordinary package functionality.</summary>
    [CreateAssetMenu(menuName = "Geurts Game Forge/Audio/Project Definition", fileName = "DATA_Audio_FmodProject")]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "Geurts.GameForge.Audio", sourceAssembly: "Geurts.GameForge.Audio", sourceClassName: "AudioProjectDefinition")]
    public sealed class AudioProjectDefinition : AudioProjectConfiguration
    {
        [ForgeSection("Banks"), BoxGroup("Banks/Values", false), Tooltip("Prepared in order before Audio becomes ready. Put master/strings metadata first.")] public AudioBankGroup[] StartupGroups = Array.Empty<AudioBankGroup>();
        [ForgeSection("Banks"), BoxGroup("Banks/Values", false), Tooltip("Available groups prepared explicitly by owners/controllers before use.")] public AudioBankGroup[] OptionalGroups = Array.Empty<AudioBankGroup>();
        [ForgeSection("Categories and mix"), BoxGroup("Categories and mix/Values", false), TableList, Tooltip("Master and all five categories need distinct explicitly owned VCAs.")] public AudioCategoryMapping[] Categories = Array.Empty<AudioCategoryMapping>();
        protected override string LegacyBackend => AudioBackends.FmodId;
        /// <summary>Returns a source configuration error, or null when valid, without starting native audio.</summary>
        /// <returns>An actionable invalid-input reason, or an empty string/null for supported values as defined by this owner.</returns>
        public override string Validate() => BackendId == AudioBackends.FmodId ? ValidateFmod() : ValidateShared();
        /// <summary>Checks the authored native bank and VCA configuration without native activation.</summary>
        /// <returns>An actionable invalid-input reason, or an empty string/null for supported values as defined by this owner.</returns>
        public string ValidateFmod() => DescribeFmodConfiguration().FirstOrDefault()?.Message;
        /// <summary>Collects existing bank/category source admission without loading banks or initializing the vendor.</summary>
        /// <returns>The IEnumerable&lt;AudioSourceIssue&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public IEnumerable<AudioSourceIssue> DescribeFmodConfiguration()
        {
            if (!Library) yield return new AudioSourceIssue("Library", "Library", "Select a sound library.");
            else if (!Library.TryBuild(out _, out string error)) yield return new AudioSourceIssue("Library", "Library", error);
            if (ManagedCapacity < 1 || ManagedCapacity > 256 || !AudioValidation.Finite(PreparationTimeout) || PreparationTimeout <= 0) yield return new AudioSourceIssue("Runtime policy", "ManagedCapacity / PreparationTimeout", "Capacity or preparation timeout is invalid.");
            if (StartupGroups == null || OptionalGroups == null || Categories == null) yield return new AudioSourceIssue(Categories == null ? "Categories and mix" : "Banks", "Lists", "Project lists cannot be null.");
            if (StartupGroups != null) for (int i = 0; i < StartupGroups.Length; i++) if (!StartupGroups[i] || StartupGroups[i].Validate() != null) yield return new AudioSourceIssue("Banks", "StartupGroups[" + i + "]", "Invalid startup group.");
            if (OptionalGroups != null) for (int i = 0; i < OptionalGroups.Length; i++) if (!OptionalGroups[i] || OptionalGroups[i].Validate() != null) yield return new AudioSourceIssue("Banks", "OptionalGroups[" + i + "]", "Invalid optional group.");
            var seen = new bool[6];
            var paths = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            foreach (var mapping in Categories ?? Array.Empty<AudioCategoryMapping>())
            {
                if (!AudioValidation.Category(mapping.Category) || seen[(int)mapping.Category] || string.IsNullOrWhiteSpace(mapping.VcaPath) || !mapping.VcaPath.StartsWith("vca:/", StringComparison.Ordinal) || !paths.Add(mapping.VcaPath)) yield return new AudioSourceIssue("Categories and mix", "Categories", "Category mappings need unique categories and distinct explicit VCA paths.");
                if (AudioValidation.Category(mapping.Category)) seen[(int)mapping.Category] = true;
            }
            if (seen.Any(present => !present)) yield return new AudioSourceIssue("Categories and mix", "Categories", "Map Master and all five content categories to Audio-owned VCAs.");
            if (DefaultAmbience && (DefaultAmbience.Validate() != null || DefaultAmbience.Category != FORGE_AUDIO_CATEGORY.AMBIENCE || DefaultAmbience.Spatial || !DefaultAmbience.Loop)) yield return new AudioSourceIssue("Ambience", "DefaultAmbience", "Default ambience must be a valid two-dimensional ambience loop.");
            if (DialogueDuckSnapshot && (DialogueDuckSnapshot.Validate() != null || DialogueDuckSnapshot.Spatial || !DialogueDuckSnapshot.Loop)) yield return new AudioSourceIssue("Ambience", "DialogueDuckSnapshot", "Dialogue ducking needs a valid two-dimensional controlled snapshot definition.");
        }
    }
}
