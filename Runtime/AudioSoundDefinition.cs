// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Audio;
namespace Geurts.GameForge.Audio
{
    /// <summary>Shared identity and explicitly separate backend assignments. Playback never edits this asset.</summary>
    [CreateAssetMenu(menuName = "Geurts Game Forge/Audio/Unity Sound", fileName = "DATA_Audio_UnitySound")]
    public class AudioSoundDefinition : ScriptableObject
    {
        [ForgeSection("Identity"), BoxGroup("Identity/Values")]
        [Required, Tooltip("Stable lower_snake_case ID for new content.")] public string Id;
        [ForgeSection("Identity"), BoxGroup("Identity/Values")]
        [Tooltip("Human readable name.")] public string DisplayName;
        [ForgeSection("Identity"), BoxGroup("Identity/Values")]
        [TextArea, Tooltip("Authored purpose of the sound.")] public string Description;
        [ForgeSection("Playback"), BoxGroup("Playback/Values")]
        [Tooltip("Owned content volume category.")] public FORGE_AUDIO_CATEGORY Category = FORGE_AUDIO_CATEGORY.SOUND_EFFECTS;
        [ForgeSection("Playback"), BoxGroup("Playback/Values")]
        [Tooltip("One-shot or controlled loop, with or without spatial positioning.")] public AUDIO_PLAYBACK_MODE Mode;
        [ForgeSection("Playback"), BoxGroup("Playback/Values")]
        [Range(0, 2), Tooltip("Local gain; Unity clamps the final AudioSource gain to one.")] public float Gain = 1;
        [ForgeSection("Playback"), BoxGroup("Playback/Values")]
        [Range(1, 256), Tooltip("Maximum simultaneous voices for this definition.")] public int ConcurrentLimit = 16;
        [ForgeSection("Unity source"), BoxGroup("Unity source/Values")]
        [Tooltip("Unity-only clip. This never replaces an FMOD event assignment.")] public AudioClip Clip;
        [ForgeSection("Unity source"), BoxGroup("Unity source/Values")]
        [Tooltip("Optional authored Unity mixer output. Forge does not change its exposed parameters.")] public AudioMixerGroup Output;
        [ForgeSection("Unity source"), BoxGroup("Unity source/Values")]
        [Min(0), Tooltip("Unity spatial minimum distance in metres.")] public float MinimumDistance = 1;
        [ForgeSection("Unity source"), BoxGroup("Unity source/Values")]
        [Min(0), Tooltip("Unity spatial maximum distance in metres.")] public float MaximumDistance = 500;
        [ForgeSection("Backend assignments"), BoxGroup("Backend assignments/Values")]
        [Tooltip("Optional backend-specific assignment assets, retained when switching.")] public ScriptableObject[] BackendAssignments = Array.Empty<ScriptableObject>();
        [ForgeSection("Backend assignments"), BoxGroup("Backend assignments/Values")]
        [Tooltip("FMOD-only authored parameter defaults. Unity rejects overrides instead of translating them.")] public AudioParameterValue[] Parameters = Array.Empty<AudioParameterValue>();
        public bool Spatial => Mode == AUDIO_PLAYBACK_MODE.ONE_SHOT_3D || Mode == AUDIO_PLAYBACK_MODE.LOOP_3D;
        public bool Loop => Mode == AUDIO_PLAYBACK_MODE.LOOP_2D || Mode == AUDIO_PLAYBACK_MODE.LOOP_3D;
        /// <summary>Checks shared fields without requiring a backend or native system.</summary>
        /// <returns>An actionable invalid-input reason, or an empty string/null for supported values as defined by this owner.</returns>
        public virtual string Validate() => ValidateShared();
        /// <summary>Checks only common identity, mode and limits; backend checks remain separate.</summary>
        /// <returns>An actionable invalid-input reason, or an empty string/null for supported values as defined by this owner.</returns>
        public string ValidateShared() => AudioSourceRules.First(AudioSourceRules.Sound(this));
    }
}
