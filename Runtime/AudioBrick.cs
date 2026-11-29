// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Geurts.GameForge.God;
using System;
using UnityEngine.Scripting;

namespace Geurts.GameForge.Audio
{
    /// <summary>Publishes scoped audio capabilities; native work requires an explicit runtime binding.</summary>
    [Brick, Preserve]
    public sealed class AudioBrick : IBrick, IBrickSettingsValidation
    {
        /// <summary>Checks supported saved configuration while disabled or running, without starting services or repairing stored values.</summary>
        /// <param name="json">The complete object payload from this owner's settings envelope.</param>
        public void ValidateSettingsJson(string json) => AudioPreferences.ValidateSavedPayload(json);

        /// <summary>The stable Unity Package Manager identity.</summary>
        public const string PackageId = "com.geurts.gameforge.audio";
        /// <summary>The version shared by the package manifest and God registration.</summary>
        public const string PackageVersion = "0.9.10";
        /// <summary>The full name displayed in Game Forge God.</summary>
        public const string PackageName = "Geurts Game Forge Audio";

        /// <summary>The package identity used by God's lifecycle coordinator.</summary>
        public string Id => PackageId;
        /// <summary>The package's full display name.</summary>
        public string DisplayName => PackageName;
        /// <summary>The installed Audio implementation version.</summary>
        public string Version => PackageVersion;
        /// <summary>God is the sole mandatory Geurts brick; peer integrations remain optional.</summary>
        public string[] Dependencies => new[] { BrickHost.GodId };

        private AudioService _service;
        private IDisposable _settingsRegistration;
        private BrickContext _context;
        private AudioSettingsProvider _settingsProvider;
        /// <summary>Publishes scoped Audio capabilities; native preparation waits for an explicit runtime binding.</summary>
        /// <param name="context">The God-owned lifecycle context that owns these capability registrations.</param>
        public void Start(BrickContext context)
        {
            Stop();
            ForgeLog.RegisterTopics("Audio", "Audio.Banks", "Audio.Authoring", "Audio.FMODPooling");
            _service = new AudioService(context.Settings.Read(PackageId).json);
            _context = context;
            _settingsProvider = new AudioSettingsProvider(_service);
            context.Subscribe<CapabilityChanged>(change =>
            {
                if (change.Contract == typeof(IForgeSettingsProviderRegistry)) RefreshSettingsRegistration();
            });
            RefreshSettingsRegistration();
            _service.StateChanged += OnAudioStateChanged;
            context.Provide<IForgeAudioPlayback>(_service);
            context.Provide<IForgeAudioPreferences>(_service.Preferences);
            var owned = _service;
            if (ReferenceEquals(AudioService.Current, _service))
            {
                context.Own(ForgeDiagnostics.Register(new ForgeHealthCheck { Owner = PackageId, Id = "Audio.Readiness", Description = "Explicit Audio configuration and readiness", Run = () => new ForgeCheckResult("Audio.Readiness", owned.State == FORGE_AUDIO_STATE.READY ? FORGE_CHECK_STATUS.PASS : FORGE_CHECK_STATUS.SKIPPED, owned.State + ": " + owned.LastError, "Bind valid content and prepare startup banks before playback.") }));
                context.Own(ForgeDiagnostics.Register(new ForgeInspection { Owner = PackageId, Id = "Audio.Resources", Label = "Audio owned resources", Audience = FORGE_AUDIENCE.DEVELOPER, Read = () => "Instances=" + owned.ActiveCount + "; banks=" + owned.BankCount }));
            }
            _service.Activate();
        }

        /// <summary>Releases this brick's playback, banks and preferences safely, including repeated shutdown.</summary>
        public void Stop()
        {
            if (_service != null) _service.StateChanged -= OnAudioStateChanged;
            _settingsRegistration?.Dispose(); _settingsRegistration = null;
            _context = null; _settingsProvider = null;
            _service?.Dispose(); _service = null;
        }

        /// <summary>Refreshes the optional Settings adapter when the selected audio backend becomes ready.</summary>
        /// <param name="state">The new state of the Audio service.</param>
        private void OnAudioStateChanged(FORGE_AUDIO_STATE state)
        {
            // One scoped token is refreshed when real banks become ready, so Settings can activate saved values.
            if (state == FORGE_AUDIO_STATE.READY) RefreshSettingsRegistration();
        }
        /// <summary>Releases the prior Settings registration and attaches the current provider when its registry is available.</summary>
        private void RefreshSettingsRegistration()
        {
            if (_service == null || _context == null) return;
            _settingsRegistration?.Dispose(); _settingsRegistration = null;
            bool available = _context.TryGet<IForgeSettingsProviderRegistry>(out var registry);
            _service.SetSettingsControl(available);
            if (available) _settingsRegistration = registry.Register(_settingsProvider);
        }
    }
}
