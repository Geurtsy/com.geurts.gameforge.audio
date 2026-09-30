// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Geurts.GameForge.God;
using UnityEngine.Scripting;

namespace Geurts.GameForge.Audio
{
    /// <summary>Publishes scoped audio capabilities; native work requires an explicit runtime binding.</summary>
    [Brick, Preserve]
    public sealed class AudioBrick : IBrick
    {
        /// <summary>The stable Unity Package Manager identity.</summary>
        public const string PackageId = "com.geurts.gameforge.audio";
        /// <summary>The version shared by the package manifest and God registration.</summary>
        public const string PackageVersion = "0.3.0";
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
        private ForgeSettingsProviderConnection _settingsConnection;
        /// <summary>Publishes scoped Audio capabilities; native preparation waits for an explicit runtime binding.</summary>
        /// <param name="context">The God-owned lifecycle context that owns these capability registrations.</param>
        public void Start(BrickContext context)
        {
            Stop();
            ForgeLog.RegisterTopics("Audio", "Audio.Banks", "Audio.Authoring");
            _service = new AudioService(context.Settings.Read(PackageId).json);
            var settingsService = _service;
            context.Subscribe<CapabilityChanged>(change =>
            {
                if (change.Contract == typeof(IForgeSettingsProviderRegistry)) settingsService.SetSettingsControl(change.Available);
            });
            _service.SetSettingsControl(context.TryGet<IForgeSettingsProviderRegistry>(out _));
            _settingsConnection = new ForgeSettingsProviderConnection(context, new AudioSettingsProvider(_service));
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
        public void Stop() { _settingsConnection?.Dispose(); _settingsConnection = null; _service?.Dispose(); _service = null; }
    }
}
