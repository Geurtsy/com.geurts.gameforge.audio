// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Sirenix.OdinInspector;
using Geurts.GameForge.God;
using UnityEngine;
namespace Geurts.GameForge.Audio
{
    /// <summary>Shared configuration. Empty new configurations select Unity; legacy FMOD subclasses retain FMOD.</summary>
    [CreateAssetMenu(menuName = "Geurts Game Forge/Audio/Unity Configuration", fileName = "DATA_Audio_UnityConfiguration")]
    public class AudioProjectConfiguration : ScriptableObject
    {
        [ForgeSection("Backend"), BoxGroup("Backend/Values")]
        [SerializeField, ReadOnly, Tooltip("Explicit backend selection. Empty legacy FMOD assets retain FMOD.")] private string backendId;
        [ForgeSection("Library"), BoxGroup("Library/Values")]
        [Required, Tooltip("Shared sound identities and separate backend assignments.")] public SoundLibrary Library;
        [ForgeSection("Runtime policy"), BoxGroup("Runtime policy/Values")]
        [Range(1, 256), Tooltip("Maximum owned voices.")] public int ManagedCapacity = 256;
        [ForgeSection("Runtime policy"), BoxGroup("Runtime policy/Values")]
        [MinValue(.1f), Tooltip("Backend preparation deadline in seconds.")] public float PreparationTimeout = 15;
        [ForgeSection("Runtime policy"), BoxGroup("Runtime policy/Values")]
        [Tooltip("Temporary local focus envelope; never changes global listener settings.")] public bool MuteWhenUnfocused = true;
        [ForgeSection("Ambience"), BoxGroup("Ambience/Values")]
        [Tooltip("Optional two-dimensional ambience loop.")] public AudioSoundDefinition DefaultAmbience;
        [ForgeSection("Ambience"), BoxGroup("Ambience/Values")]
        [Tooltip("Optional FMOD snapshot. Unity has no equivalent and rejects this assignment.")] public AudioSoundDefinition DialogueDuckSnapshot;
        [ForgeSection("Backend"), BoxGroup("Backend/Values")]
        [Tooltip("Optional backend-specific configuration assets. Switching retains these references.")] public ScriptableObject[] BackendConfigurations = Array.Empty<ScriptableObject>();
        protected virtual string LegacyBackend => AudioBackends.UnityId;
        public string BackendId => string.IsNullOrEmpty(backendId) ? LegacyBackend : backendId;
        /// <summary>Sets an explicit selection without touching authored sound assignments. Editor callers must use Undo.</summary>
        /// <param name="id">Stable identity selecting the requested owner, definition or authored route; existing saved identities are retained.</param>
        public void SelectBackend(string id) { if (id != AudioBackends.UnityId && id != AudioBackends.FmodId) throw new ArgumentException("Unknown Audio backend."); backendId = id; }
        /// <summary>Checks shared configuration without loading native content.</summary>
        /// <returns>An actionable invalid-input reason, or an empty string/null for supported values as defined by this owner.</returns>
        public virtual string Validate() => ValidateShared();
        /// <summary>Checks shared configuration independently of the chosen backend.</summary>
        /// <returns>An actionable invalid-input reason, or an empty string/null for supported values as defined by this owner.</returns>
        public string ValidateShared() => AudioSourceRules.First(AudioSourceRules.Project(this));
    }
}
