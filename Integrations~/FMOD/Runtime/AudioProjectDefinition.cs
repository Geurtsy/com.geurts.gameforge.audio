// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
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

    [CreateAssetMenu(menuName = "Geurts Game Forge/Audio/Project Definition")]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "Geurts.GameForge.Audio", sourceAssembly: "Geurts.GameForge.Audio", sourceClassName: "AudioProjectDefinition")]
    public sealed class AudioProjectDefinition : AudioProjectConfiguration
    {
        [BoxGroup("Banks"), Tooltip("Prepared in order before Audio becomes ready. Put master/strings metadata first.")] public AudioBankGroup[] StartupGroups = Array.Empty<AudioBankGroup>();
        [BoxGroup("Banks"), Tooltip("Available groups prepared explicitly by owners/controllers before use.")] public AudioBankGroup[] OptionalGroups = Array.Empty<AudioBankGroup>();
        [BoxGroup("Categories and mix"), TableList, Tooltip("Master and all five categories need distinct explicitly owned VCAs.")] public AudioCategoryMapping[] Categories = Array.Empty<AudioCategoryMapping>();
        protected override string LegacyBackend => AudioBackends.FmodId;
        /// <summary>Returns a source configuration error, or null when valid, without starting native audio.</summary>
        public override string Validate() => BackendId == AudioBackends.FmodId ? ValidateFmod() : ValidateShared();
        /// <summary>Checks the authored native bank and VCA configuration without native activation.</summary>
        public string ValidateFmod()
        {
            if (!Library) return "Select a sound library.";
            if (!Library.TryBuild(out _, out string error)) return error;
            if (ManagedCapacity < 1 || ManagedCapacity > 256 || !AudioValidation.Finite(PreparationTimeout) || PreparationTimeout <= 0) return "Capacity or preparation timeout is invalid.";
            if (StartupGroups == null || OptionalGroups == null || Categories == null) return "Project lists cannot be null.";
            foreach (var group in StartupGroups) if (!group || group.Validate() != null) return "Invalid startup group.";
            foreach (var group in OptionalGroups) if (!group || group.Validate() != null) return "Invalid optional group.";
            var seen = new bool[6];
            var paths = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            foreach (var mapping in Categories)
            {
                if (!AudioValidation.Category(mapping.Category) || seen[(int)mapping.Category] || string.IsNullOrWhiteSpace(mapping.VcaPath) || !mapping.VcaPath.StartsWith("vca:/", StringComparison.Ordinal) || !paths.Add(mapping.VcaPath)) return "Category mappings need unique categories and distinct explicit VCA paths.";
                seen[(int)mapping.Category] = true;
            }
            foreach (bool present in seen) if (!present) return "Map Master and all five content categories to Audio-owned VCAs.";
            if (DefaultAmbience && (DefaultAmbience.Validate() != null || DefaultAmbience.Category != FORGE_AUDIO_CATEGORY.AMBIENCE || DefaultAmbience.Spatial || !DefaultAmbience.Loop)) return "Default ambience must be a valid two-dimensional ambience loop.";
            if (DialogueDuckSnapshot && (DialogueDuckSnapshot.Validate() != null || DialogueDuckSnapshot.Spatial || !DialogueDuckSnapshot.Loop)) return "Dialogue ducking needs a valid two-dimensional controlled snapshot definition.";
            return null;
        }
    }
}
