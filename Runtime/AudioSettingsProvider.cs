// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.God;

namespace Geurts.GameForge.Audio
{
    /// <summary>Optional transactional Settings adapters for the selected backend's six owned category controls.</summary>
    public sealed class AudioSettingsProvider : IForgeSettingsProvider
    {
        /// <summary>Audio owns effects; the optional Settings service owns pending proposals and persistence.</summary>
        public string Owner => AudioBrick.PackageId;
        /// <summary>Immutable registrations; constructing or reading this inventory never writes native state.</summary>
        public IReadOnlyList<ForgeSettingRegistration> Settings { get; }

        /// <summary>Creates inert descriptors using authored project defaults and native readback adapters.</summary>
        /// <param name="service">Audio lifecycle owning the native handles.</param>
        public AudioSettingsProvider(AudioService service)
        {
            if (service == null) throw new ArgumentNullException(nameof(service));
            string[] names = { "master", "music", "soundEffects", "ambience", "interface", "dialogue" };
            string[] labels = { "Master volume", "Music volume", "Sound effects volume", "Ambience volume", "Interface volume", "Dialogue volume" };
            var registrations = new ForgeSettingRegistration[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                var category = (FORGE_AUDIO_CATEGORY)i;
                var definition = new ForgeSettingDescriptor("geurts.audio." + names[i] + "Volume", Owner, labels[i],
                    "Selected backend category gain. Zero is silent. Applies only after Apply; temporary voice envelopes remain separate.",
                    ForgeSettingValue.Float(service.Preferences.AuthoredDefault(category)), "Audio", 0, 1,
                    timing: FORGE_SETTING_TIMING.AFTER_APPLY, order: i, uiHint: "slider", categoryLabel: "Sound");
                registrations[i] = new ForgeSettingRegistration(definition, new VolumeAdapter(service, category));
            }
            Settings = Array.AsReadOnly(registrations);
        }

        /// <summary>Adapts one owned backend category to the optional Settings transaction contract.</summary>
        private sealed class VolumeAdapter : IForgeSettingAdapter
        {
            private readonly AudioService _service;
            private readonly FORGE_AUDIO_CATEGORY _category;
            public bool CanRestore => true;
            /// <summary>Binds an adapter to an Audio service and category.</summary>
            /// <param name="service">The service that validates and applies the gain.</param>
            /// <param name="category">The category owned by this adapter.</param>
            internal VolumeAdapter(AudioService service, FORGE_AUDIO_CATEGORY category) { _service = service; _category = category; }
            /// <summary>Explains why the category is unavailable to Settings.</summary>
            /// <param name="definition">The descriptor being checked by the Settings contract.</param>
            /// <returns>An actionable reason, or null if the category is available.</returns>
            public string UnavailableReason(ForgeSettingDescriptor definition)
            {
                if (!_service.SettingsControlled) return "Enable the Settings System to use transactional sound settings.";
                var result = _service.ReadCategoryVolume(_category, out _);
                return result.Accepted ? null : result.Explanation;
            }
            /// <summary>Checks the proposed gain and current Audio readiness before a Settings transaction.</summary>
            /// <param name="definition">The category descriptor and its validation rules.</param>
            /// <param name="value">The proposed setting value.</param>
            /// <param name="projected">The projected transaction values supplied by Settings.</param>
            /// <returns>The first rejection reason, or null if ready to apply.</returns>
            public string Preflight(ForgeSettingDescriptor definition, ForgeSettingValue value, IReadOnlyDictionary<string, ForgeSettingValue> projected)
                => definition.Validate(value) ?? UnavailableReason(definition);
            /// <summary>Advertises explicit post-Apply timing for backend gain updates.</summary>
            /// <param name="timing">The timing requested by Settings.</param>
            /// <returns>Whether the adapter supports that timing.</returns>
            public bool Supports(FORGE_SETTING_TIMING timing) => timing == FORGE_SETTING_TIMING.AFTER_APPLY;
            /// <summary>Reads the category's effective gain from the selected backend.</summary>
            /// <returns>The observed float setting, or null when unavailable.</returns>
            public ForgeSettingValue Read()
                => _service.ReadCategoryVolume(_category, out float volume).Accepted ? ForgeSettingValue.Float(volume) : null;
            /// <summary>Applies one uncancelled float gain through the owning Audio service.</summary>
            /// <param name="value">The normalized float setting to apply.</param>
            /// <param name="cancellation">The Settings transaction cancellation token.</param>
            /// <returns>The completed task after synchronous application and readback.</returns>
            public Task ApplyAsync(ForgeSettingValue value, CancellationToken cancellation)
            {
                cancellation.ThrowIfCancellationRequested();
                if (value == null || value.Type != FORGE_SETTING_TYPE.FLOAT) throw new ArgumentException("Audio gain requires a float value.", nameof(value));
                _service.ApplySettingVolume(_category, (float)value.AsNumber());
                return Task.CompletedTask;
            }
            /// <summary>Restores the effective gain captured before a Settings transaction.</summary>
            /// <param name="captured">The previous category gain.</param>
            /// <param name="cancellation">The restore operation's cancellation token.</param>
            /// <returns>The task returned by the regular gain application path.</returns>
            public Task RestoreAsync(ForgeSettingValue captured, CancellationToken cancellation) => ApplyAsync(captured, cancellation);
        }
    }
}
