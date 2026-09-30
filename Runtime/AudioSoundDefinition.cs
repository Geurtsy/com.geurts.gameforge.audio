// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Audio;
namespace Geurts.GameForge.Audio
{
    /// <summary>Shared identity and explicitly separate backend assignments. Playback never edits this asset.</summary>
    [CreateAssetMenu(menuName = "Geurts Game Forge/Audio/Unity Sound")]
    public class AudioSoundDefinition : ScriptableObject
    {
        [Required, Tooltip("Stable lower_snake_case ID for new content.")] public string Id;
        [Tooltip("Human readable name.")] public string DisplayName;
        [TextArea, Tooltip("Authored purpose of the sound.")] public string Description;
        [Tooltip("Owned content volume category.")] public FORGE_AUDIO_CATEGORY Category = FORGE_AUDIO_CATEGORY.SOUND_EFFECTS;
        [Tooltip("One-shot or controlled loop, with or without spatial positioning.")] public AUDIO_PLAYBACK_MODE Mode;
        [Range(0, 2), Tooltip("Local gain; Unity clamps the final AudioSource gain to one.")] public float Gain = 1;
        [Range(1, 256), Tooltip("Maximum simultaneous voices for this definition.")] public int ConcurrentLimit = 16;
        [Tooltip("Unity-only clip. This never replaces an FMOD event assignment.")] public AudioClip Clip;
        [Tooltip("Optional authored Unity mixer output. Forge does not change its exposed parameters.")] public AudioMixerGroup Output;
        [Min(0), Tooltip("Unity spatial minimum distance in metres.")] public float MinimumDistance = 1;
        [Min(0), Tooltip("Unity spatial maximum distance in metres.")] public float MaximumDistance = 500;
        [Tooltip("Optional backend-specific assignment assets, retained when switching.")] public ScriptableObject[] BackendAssignments = Array.Empty<ScriptableObject>();
        [Tooltip("FMOD-only authored parameter defaults. Unity rejects overrides instead of translating them.")] public AudioParameterValue[] Parameters = Array.Empty<AudioParameterValue>();
        public bool Spatial => Mode == AUDIO_PLAYBACK_MODE.ONE_SHOT_3D || Mode == AUDIO_PLAYBACK_MODE.LOOP_3D;
        public bool Loop => Mode == AUDIO_PLAYBACK_MODE.LOOP_2D || Mode == AUDIO_PLAYBACK_MODE.LOOP_3D;
        /// <summary>Checks shared fields without requiring a backend or native system.</summary>
        public virtual string Validate() => ValidateShared();
        /// <summary>Checks only common identity, mode and limits; backend checks remain separate.</summary>
        public string ValidateShared()
        {
            if (string.IsNullOrWhiteSpace(Id) || Id != Id.Trim()) return "Assign a stable sound ID without surrounding spaces.";
            if (!Enum.IsDefined(typeof(AUDIO_PLAYBACK_MODE), Mode) || !AudioValidation.Category(Category) || Category == FORGE_AUDIO_CATEGORY.MASTER) return "Choose a valid playback mode and content category.";
            if (!AudioValidation.Gain(Gain) || ConcurrentLimit < 1 || ConcurrentLimit > 256) return "Gain or voice limit is invalid.";
            if (Parameters == null || BackendAssignments == null) return "Assignment and parameter lists cannot be null.";
            for (int i = 0; i < Parameters.Length; i++)
            {
                var parameter = Parameters[i];
                if (string.IsNullOrWhiteSpace(parameter.Name) || !AudioValidation.Finite(parameter.Value) || !Enum.IsDefined(typeof(AUDIO_PARAMETER_VALUE_KIND), parameter.Kind) || (parameter.Kind == AUDIO_PARAMETER_VALUE_KIND.LABEL && string.IsNullOrEmpty(parameter.Label))) return "Use finite parameter values or exact labels with valid names.";
                for (int j = 0; j < i; j++) if (Parameters[j].Name == parameter.Name) return "Duplicate parameter: " + parameter.Name;
            }
            return null;
        }
    }
}
