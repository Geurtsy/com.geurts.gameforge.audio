// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Sirenix.OdinInspector;
using UnityEngine;
namespace Geurts.GameForge.Audio
{
    /// <summary>Shared configuration. Empty new configurations select Unity; legacy FMOD subclasses retain FMOD.</summary>
    [CreateAssetMenu(menuName = "Geurts Game Forge/Audio/Unity Configuration")]
    public class AudioProjectConfiguration : ScriptableObject
    {
        [SerializeField, ReadOnly, Tooltip("Explicit backend selection. Empty legacy FMOD assets retain FMOD.")] private string backendId;
        [Required, Tooltip("Shared sound identities and separate backend assignments.")] public SoundLibrary Library;
        [Range(1, 256), Tooltip("Maximum owned voices.")] public int ManagedCapacity = 256;
        [MinValue(.1f), Tooltip("Backend preparation deadline in seconds.")] public float PreparationTimeout = 15;
        [Tooltip("Temporary local focus envelope; never changes global listener settings.")] public bool MuteWhenUnfocused = true;
        [Tooltip("Optional two-dimensional ambience loop.")] public AudioSoundDefinition DefaultAmbience;
        [Tooltip("Optional FMOD snapshot. Unity has no equivalent and rejects this assignment.")] public AudioSoundDefinition DialogueDuckSnapshot;
        [Tooltip("Optional backend-specific configuration assets. Switching retains these references.")] public ScriptableObject[] BackendConfigurations = Array.Empty<ScriptableObject>();
        protected virtual string LegacyBackend => AudioBackends.UnityId;
        public string BackendId => string.IsNullOrEmpty(backendId) ? LegacyBackend : backendId;
        /// <summary>Sets an explicit selection without touching authored sound assignments. Editor callers must use Undo.</summary>
        public void SelectBackend(string id) { if (id != AudioBackends.UnityId && id != AudioBackends.FmodId) throw new ArgumentException("Unknown Audio backend."); backendId = id; }
        /// <summary>Checks shared configuration without loading native content.</summary>
        public virtual string Validate() => ValidateShared();
        /// <summary>Checks shared configuration independently of the chosen backend.</summary>
        public string ValidateShared()
        {
            if (!Library) return "Assign a sound library.";
            if (!Library.TryBuild(out _, out string error)) return error;
            if (ManagedCapacity < 1 || ManagedCapacity > 256 || !AudioValidation.Finite(PreparationTimeout) || PreparationTimeout <= 0) return "Capacity or preparation deadline is invalid.";
            if (BackendConfigurations == null) return "Backend configuration list cannot be null.";
            if (DefaultAmbience && (DefaultAmbience.Category != Geurts.GameForge.God.FORGE_AUDIO_CATEGORY.AMBIENCE || DefaultAmbience.Spatial || !DefaultAmbience.Loop)) return "Default ambience needs a 2D ambience loop.";
            return null;
        }
    }
}
