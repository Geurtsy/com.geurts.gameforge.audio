// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using FMODUnity;
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Geurts.GameForge.Audio
{
    /// <summary>Reusable authored identity. Playback never modifies this asset.</summary>
    [CreateAssetMenu(menuName = "Geurts Game Forge/Audio/Sound Definition", fileName = "DATA_Audio_FmodSound")]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "Geurts.GameForge.Audio", sourceAssembly: "Geurts.GameForge.Audio", sourceClassName: "SoundDefinition")]
    public sealed class SoundDefinition : AudioSoundDefinition
    {
        [ForgeSection("FMOD content"), BoxGroup("FMOD content/Values", false)] public EventReference Event;
        [ForgeSection("FMOD content"), BoxGroup("FMOD content/Values", false), Required] public AudioBankGroup BankGroup;
        /// <summary>Checks source fields without acquiring a native system or modifying assets.</summary>
        /// <returns>An actionable invalid-input reason, or an empty string/null for supported values as defined by this owner.</returns>
        public override string Validate() => ValidateFmod();
        /// <summary>Checks only authored FMOD fields and shared identity without acquiring banks.</summary>
        /// <returns>An actionable invalid-input reason, or an empty string/null for supported values as defined by this owner.</returns>
        public string ValidateFmod() => DescribeFmodConfiguration().FirstOrDefault()?.Message;
        /// <summary>Collects the existing source admission rules without factories, banks or native systems.</summary>
        /// <returns>The IEnumerable&lt;AudioSourceIssue&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public IEnumerable<AudioSourceIssue> DescribeFmodConfiguration()
        {
            foreach (var issue in AudioSourceRules.Sound(this)) yield return issue;
            if (string.IsNullOrWhiteSpace(Id) || Id != Id.Trim()) yield return new AudioSourceIssue("Identity", "Id", "A stable, nonblank sound ID without surrounding spaces is required.");
            if (Event.Guid.IsNull) yield return new AudioSourceIssue("FMOD content", "Event", "Select a built FMOD event with a durable GUID.");
            if (!BankGroup || BankGroup.Validate() != null) yield return new AudioSourceIssue("FMOD content", "BankGroup", "Select a valid bank group.");
            if (!Enum.IsDefined(typeof(AUDIO_PLAYBACK_MODE), Mode)) yield return new AudioSourceIssue("Playback", "Mode", "Playback mode is invalid.");
            if (!AudioValidation.Category(Category) || Category == FORGE_AUDIO_CATEGORY.MASTER) yield return new AudioSourceIssue("Playback", "Category", "Choose a content category, not Master.");
            if (!AudioValidation.Gain(Gain) || ConcurrentLimit < 1 || ConcurrentLimit > 256) yield return new AudioSourceIssue("Playback", "Gain / ConcurrentLimit", "Gain or concurrency is outside the supported range.");
            if (Parameters == null) { yield return new AudioSourceIssue("Backend assignments", "Parameters", "Parameters cannot be null."); yield break; }
            for (int i = 0; i < Parameters.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(Parameters[i].Name) || !AudioValidation.Finite(Parameters[i].Value)) yield return new AudioSourceIssue("Backend assignments", "Parameters[" + i + "]", "Parameter names and finite values are required.");
                if (!Enum.IsDefined(typeof(AUDIO_PARAMETER_VALUE_KIND), Parameters[i].Kind) || (Parameters[i].Kind == AUDIO_PARAMETER_VALUE_KIND.LABEL && string.IsNullOrEmpty(Parameters[i].Label))) yield return new AudioSourceIssue("Backend assignments", "Parameters[" + i + "]", "Labelled parameters need an exact label.");
                for (int j = 0; j < i; j++) if (Parameters[j].Name == Parameters[i].Name) yield return new AudioSourceIssue("Backend assignments", "Parameters[" + i + "]", "Duplicate parameter: " + Parameters[i].Name);
            }
        }
    }
}
