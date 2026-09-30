// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using Geurts.GameForge.God;
using NUnit.Framework;

namespace Geurts.GameForge.Audio.Tests
{
    public sealed class AudioSettingsTests
    {
        private string _root;
        [SetUp] public void SetUp() { _root = Path.Combine(Path.GetTempPath(), "GeurtsAudioSettingsTests", Guid.NewGuid().ToString("N")); }
        [TearDown] public void TearDown()
        {
            Assert.That(Path.GetFullPath(_root).StartsWith(Path.GetFullPath(Path.Combine(Path.GetTempPath(), "GeurtsAudioSettingsTests")) + Path.DirectorySeparatorChar), Is.True);
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        /// <summary>Connects and withdraws in either peer order without native initialization or preference writes.</summary>
        [TestCase(true), TestCase(false), Category("AudioHeadless")]
        public void ProviderWorksInEitherOrderAndWithdrawsBeforeBackendStops(bool settingsFirst)
        {
            using (var registry = new BrickRegistry(new BrickSettingsStore(_root)))
            {
                var peer = new SettingsPeer(); registry.Register(new TestGod());
                if (settingsFirst) registry.Register(peer);
                registry.Register(new AudioBrick());
                if (!settingsFirst) registry.Register(peer);
                Assert.That(peer.Provider.Settings.Count, Is.EqualTo(6));
                Assert.That(peer.Provider.Settings.All(s => s.Definition.UiHint == "slider"), Is.True);
                Assert.That(peer.Provider.Settings.Select(s => s.Definition.Id).Distinct().Count(), Is.EqualTo(6));
                Assert.That(peer.Provider.Settings.All(s => s.Adapter.Read() == null), Is.True);
                Assert.That(peer.Provider.Settings.All(s => s.Adapter.UnavailableReason(s.Definition).Contains("Prepare Audio")), Is.True);
                registry.TryGet<IForgeAudioPreferences>(out var legacy);
                Assert.That(legacy.SetVolume(FORGE_AUDIO_CATEGORY.MUSIC, .2f).Accepted, Is.False);
                registry.TryGet<IForgeAudioPlayback>(out var audio);
                registry.Unregister(AudioBrick.PackageId);
                Assert.That(peer.WithdrawnWhileAlive, Is.True);
                Assert.That(audio.State, Is.EqualTo(FORGE_AUDIO_STATE.STOPPED));
                Assert.That(Directory.Exists(_root), Is.False);
            }
        }

        /// <summary>Suspends the legacy persistence writer while retaining original standalone bytes.</summary>
        [Test, Category("AudioHeadless")]
        public void SettingsOwnershipLeavesStandaloneFilesDormantAndHydrationInert()
        {
            var store = new BrickSettingsStore(_root); store.SaveJson(AudioBrick.PackageId, "{\"audioPlayerOverrides\":{\"MUSIC\":{\"volume\":0.6}},\"foreign\":7}");
            string path = Path.Combine(_root, AudioBrick.PackageId + ".json"); byte[] original = File.ReadAllBytes(path);
            using (var preferences = new AudioPreferences(store, "{}", () => true, () => 100))
            {
                var control = typeof(AudioPreferences).GetMethod("SetExternalControl", BindingFlags.NonPublic | BindingFlags.Instance);
                var observe = typeof(AudioPreferences).GetMethod("ObserveExternalGain", BindingFlags.NonPublic | BindingFlags.Instance);
                control.Invoke(preferences, new object[] { true });
                Assert.That(preferences.SetVolume(FORGE_AUDIO_CATEGORY.MUSIC, .2f).Accepted, Is.False);
                Assert.That(preferences.SetMuted(FORGE_AUDIO_CATEGORY.MUSIC, true).Accepted, Is.False);
                Assert.That(preferences.ResetPreferences().Accepted, Is.False);
                Assert.That(preferences.Flush().Accepted, Is.False);
                observe.Invoke(preferences, new object[] { FORGE_AUDIO_CATEGORY.MUSIC, .31f });
                control.Invoke(preferences, new object[] { false });
                Assert.That(preferences.GetVolume(FORGE_AUDIO_CATEGORY.MUSIC), Is.EqualTo(.31f));
                Assert.That(File.ReadAllBytes(path), Is.EqualTo(original));
                Assert.That(preferences.Flush().Accepted, Is.True);
                Assert.That(File.ReadAllBytes(path), Is.EqualTo(original), "A no-op Flush cannot persist Settings-owned hydration.");
                Assert.That(preferences.SetVolume(FORGE_AUDIO_CATEGORY.MUSIC, .4f).Accepted, Is.True);
                Assert.That(preferences.Flush().Accepted, Is.True);
                Assert.That(File.ReadAllBytes(path), Is.Not.EqualTo(original), "A later explicit standalone edit regains its own persistence.");
            }
        }

        /// <summary>Exercises the actual native VCA backend without opening a device or the shared RuntimeManager.</summary>
        [Test, Category("AudioNative")]
        public void NativeGainReadApplyRestoreCancellationAndInvalidHandle()
        {
            string banks = Environment.GetEnvironmentVariable("GEURTS_AUDIO_TEST_BANKS");
            Assert.That(Directory.Exists(banks), Is.True, "Set GEURTS_AUDIO_TEST_BANKS to the owned FMOD 2.03.14 synthetic fixture banks.");
            Check(FMOD.Studio.System.create(out var system));
            AudioService service = null;
            try
            {
                Check(system.getCoreSystem(out var core)); Check(core.setOutput(FMOD.OUTPUTTYPE.NOSOUND_NRT));
                Check(system.initialize(64, FMOD.Studio.INITFLAGS.SYNCHRONOUS_UPDATE, FMOD.INITFLAGS.NORMAL, IntPtr.Zero));
                foreach (string file in Directory.GetFiles(banks, "*.bank")) Check(system.loadBankFile(file, FMOD.Studio.LOAD_BANK_FLAGS.NORMAL, out _));
                service = (AudioService)Activator.CreateInstance(typeof(AudioService), BindingFlags.NonPublic | BindingFlags.Instance, null, new object[] { "{}" }, null);
                var mixers = (FMOD.Studio.VCA[])typeof(AudioService).GetField("_mixers", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(service);
                string[] names = { "Master", "Music", "SoundEffects", "Ambience", "Interface", "Dialogue" };
                for (int i = 0; i < names.Length; i++) Check(system.getVCA("vca:/Geurts" + names[i], out mixers[i]));
                Set(service, "_mixReady", true); Set(service, "<State>k__BackingField", FORGE_AUDIO_STATE.READY);
                typeof(AudioService).GetMethod("SetSettingsControl", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(service, new object[] { true });
                var provider = new AudioSettingsProvider(service);
                var setting = provider.Settings.Single(s => s.Definition.Id == "geurts.audio.musicVolume");
                Check(mixers[1].setVolume(.37f));
                var captured = setting.Adapter.Read(); Assert.That(captured.AsNumber(), Is.EqualTo(.37).Within(.0001));
                Assert.That(setting.Adapter.Preflight(setting.Definition, ForgeSettingValue.Float(.65), null), Is.Null);
                Assert.That(setting.Adapter.Read().AsNumber(), Is.EqualTo(.37).Within(.0001), "Preflight is inert.");
                setting.Adapter.ApplyAsync(ForgeSettingValue.Float(.65), CancellationToken.None).GetAwaiter().GetResult();
                Check(mixers[1].getVolume(out float applied)); Assert.That(applied, Is.EqualTo(.65).Within(.0001));
                setting.Adapter.RestoreAsync(captured, CancellationToken.None).GetAwaiter().GetResult();
                Assert.That(setting.Adapter.Read().AsNumber(), Is.EqualTo(.37).Within(.0001));
                Assert.Throws<OperationCanceledException>(() => setting.Adapter.ApplyAsync(ForgeSettingValue.Float(.9), new CancellationToken(true)));
                Assert.That(setting.Adapter.Read().AsNumber(), Is.EqualTo(.37).Within(.0001));
                Assert.Throws<ArgumentOutOfRangeException>(() => setting.Adapter.ApplyAsync(ForgeSettingValue.Float(2), CancellationToken.None));
                Check(system.unloadAll()); Check(system.flushCommands());
                Assert.That(setting.Adapter.Read(), Is.Null);
                Assert.That(setting.Adapter.UnavailableReason(setting.Definition), Does.Contain("FMOD VCA read failed"));
                Assert.Throws<InvalidOperationException>(() => setting.Adapter.RestoreAsync(captured, CancellationToken.None));
            }
            finally
            {
                if (service != null) { Set(service, "_mixReady", false); service.Dispose(); }
                Check(system.release());
            }
        }
        private static void Set(object owner, string field, object value) => owner.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(owner, value);
        private static void Check(FMOD.RESULT result) => Assert.That(result, Is.EqualTo(FMOD.RESULT.OK));
        private sealed class SettingsPeer : IBrick, IForgeSettingsProviderRegistry
        {
            public string Id => "com.geurts.gameforge.audio.testsettings"; public string DisplayName => "Test Settings registry"; public string Version => "1.0.0"; public string[] Dependencies => new[] { BrickHost.GodId };
            public IForgeSettingsProvider Provider; public bool WithdrawnWhileAlive;
            public void Start(BrickContext context) { context.Provide<IForgeSettingsProviderRegistry>(this); }
            public void Stop() { }
            public IDisposable Register(IForgeSettingsProvider provider) { Provider = provider; return new Cleanup(() => { WithdrawnWhileAlive = Provider.Settings.All(s => !s.Adapter.UnavailableReason(s.Definition).Contains("STOPPED")); Provider = null; }); }
        }
        private sealed class Cleanup : IDisposable { private Action _action; internal Cleanup(Action action) { _action = action; } public void Dispose() { var action = _action; _action = null; action?.Invoke(); } }
        private sealed class TestGod : IBrick
        {
            public string Id => BrickHost.GodId; public string DisplayName => "Test God"; public string Version => "0.20.0"; public string[] Dependencies => Array.Empty<string>();
            public void Start(BrickContext context) { } public void Stop() { }
        }
    }
}
