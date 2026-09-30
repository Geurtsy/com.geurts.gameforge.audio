// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using FMODUnity;
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Geurts.GameForge.Audio
{
    /// <summary>Reusable authored identity. Playback never modifies this asset.</summary>
    [CreateAssetMenu(menuName = "Geurts Game Forge/Audio/Sound Definition")]
    public sealed class SoundDefinition : ScriptableObject
    {
        [BoxGroup("Sound"), Required] public string Id;
        [BoxGroup("Sound")] public string DisplayName;
        [BoxGroup("Sound"), TextArea] public string Description;
        [BoxGroup("Sound")] public FORGE_AUDIO_CATEGORY Category = FORGE_AUDIO_CATEGORY.SOUND_EFFECTS;
        [BoxGroup("FMOD content")] public EventReference Event;
        [BoxGroup("FMOD content"), Required] public AudioBankGroup BankGroup;
        [BoxGroup("FMOD content"), InfoBox("Mode validates built FMOD metadata. Changing it does not change the event's authoring.")] public AUDIO_PLAYBACK_MODE Mode;
        [FoldoutGroup("Advanced"), Range(0, 2)] public float Gain = 1f;
        [FoldoutGroup("Advanced"), MinValue(1), MaxValue(256)] public int ConcurrentLimit = 16;
        [FoldoutGroup("Advanced"), TableList] public AudioParameterValue[] Parameters = Array.Empty<AudioParameterValue>();
        public bool Spatial => Mode == AUDIO_PLAYBACK_MODE.ONE_SHOT_3D || Mode == AUDIO_PLAYBACK_MODE.LOOP_3D;
        public bool Loop => Mode == AUDIO_PLAYBACK_MODE.LOOP_2D || Mode == AUDIO_PLAYBACK_MODE.LOOP_3D;

        /// <summary>Checks source fields without acquiring a native system or modifying assets.</summary>
        public string Validate()
        {
            if (string.IsNullOrWhiteSpace(Id) || Id != Id.Trim()) return "A stable, nonblank sound ID without surrounding spaces is required.";
            if (Event.Guid.IsNull) return "Select a built FMOD event with a durable GUID.";
            if (!BankGroup || BankGroup.Validate() != null) return "Select a valid bank group.";
            if (!Enum.IsDefined(typeof(AUDIO_PLAYBACK_MODE), Mode)) return "Playback mode is invalid.";
            if (!AudioValidation.Category(Category) || Category == FORGE_AUDIO_CATEGORY.MASTER) return "Choose a content category, not Master.";
            if (!AudioValidation.Gain(Gain) || ConcurrentLimit < 1 || ConcurrentLimit > 256) return "Gain or concurrency is outside the supported range.";
            if (Parameters == null) return "Parameters cannot be null.";
            for (int i = 0; i < Parameters.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(Parameters[i].Name) || !AudioValidation.Finite(Parameters[i].Value)) return "Parameter names and finite values are required.";
                if (!Enum.IsDefined(typeof(AUDIO_PARAMETER_VALUE_KIND), Parameters[i].Kind) || (Parameters[i].Kind == AUDIO_PARAMETER_VALUE_KIND.LABEL && string.IsNullOrEmpty(Parameters[i].Label))) return "Labelled parameters need an exact label.";
                for (int j = 0; j < i; j++) if (Parameters[j].Name == Parameters[i].Name) return "Duplicate parameter: " + Parameters[i].Name;
            }
            return null;
        }
    }
}
