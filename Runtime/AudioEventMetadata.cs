// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using FMOD.Studio;
using Geurts.GameForge.God;
using UnityEngine;

namespace Geurts.GameForge.Audio
{
    /// <summary>Native metadata cached for the current loaded-bank lifetime; contains no owned event instance.</summary>
    internal sealed class AudioEventMetadata
    {
        private sealed class Parameter { internal PARAMETER_DESCRIPTION Description; internal HashSet<string> Labels; }
        internal readonly EventDescription Description;
        internal readonly bool Spatial, OneShot;
        private readonly Dictionary<string, Parameter> _parameters = new Dictionary<string, Parameter>(StringComparer.Ordinal);
        internal AudioEventMetadata(EventDescription description)
        {
            Description = description;
            AudioService.Check(description.is3D(out Spatial)); AudioService.Check(description.isOneshot(out OneShot));
            AudioService.Check(description.getParameterDescriptionCount(out int count));
            for (int i = 0; i < count; i++)
            {
                AudioService.Check(description.getParameterDescriptionByIndex(i, out var native));
                var parameter = new Parameter { Description = native };
                if ((native.flags & PARAMETER_FLAGS.LABELED) != 0)
                {
                    parameter.Labels = new HashSet<string>(StringComparer.Ordinal);
                    for (int j = 0; j <= native.maximum - native.minimum; j++) { AudioService.Check(description.getParameterLabelByName(native.name, j, out string label)); parameter.Labels.Add(label); }
                }
                _parameters.Add(native.name, parameter);
            }
        }
        internal ForgeAudioResult Validate(AudioParameterValue[] values)
        {
            if (values == null) return AudioValidation.Fail(FORGE_AUDIO_STATUS.INVALID_PARAMETER, "Parameters cannot be null.");
            for (int i = 0; i < values.Length; i++)
            {
                var value = values[i];
                if (string.IsNullOrEmpty(value.Name) || !AudioValidation.Finite(value.Value) || !_parameters.TryGetValue(value.Name, out var metadata)) return AudioValidation.Fail(FORGE_AUDIO_STATUS.INVALID_PARAMETER, "Unknown or invalid parameter: " + value.Name);
                var parameter = metadata.Description;
                if ((parameter.flags & (PARAMETER_FLAGS.AUTOMATIC | PARAMETER_FLAGS.GLOBAL | PARAMETER_FLAGS.READONLY)) != 0) return AudioValidation.Fail(FORGE_AUDIO_STATUS.INVALID_PARAMETER, "Parameter is not writable and local: " + value.Name);
                if (metadata.Labels != null)
                {
                    if (value.Kind != AUDIO_PARAMETER_VALUE_KIND.LABEL || value.Label == null || !metadata.Labels.Contains(value.Label)) return AudioValidation.Fail(FORGE_AUDIO_STATUS.INVALID_PARAMETER, "An exact authored parameter label is required: " + value.Name);
                }
                else if (value.Kind != AUDIO_PARAMETER_VALUE_KIND.NUMBER || value.Value < parameter.minimum || value.Value > parameter.maximum || ((parameter.flags & PARAMETER_FLAGS.DISCRETE) != 0 && value.Value != Mathf.Round(value.Value))) return AudioValidation.Fail(FORGE_AUDIO_STATUS.INVALID_PARAMETER, "Parameter is outside its authored range: " + value.Name);
                for (int j = 0; j < i; j++) if (values[j].Name == value.Name) return AudioValidation.Fail(FORGE_AUDIO_STATUS.INVALID_PARAMETER, "Duplicate parameter: " + value.Name);
            }
            return new ForgeAudioResult(FORGE_AUDIO_STATUS.ACCEPTED);
        }
    }
}
