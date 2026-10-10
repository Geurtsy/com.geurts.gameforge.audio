// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using Geurts.GameForge.God;
using NUnit.Framework;
namespace Geurts.GameForge.Audio.Tests
{
/// <summary>Exercises Fmod Settings behavior with isolated inputs and owned fixture cleanup.</summary>
public sealed class FmodSettingsTests {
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
                var backend = new FmodAudioBackend(); Set(service, "_backend", backend);
                var mixers = (FMOD.Studio.VCA[])typeof(FmodAudioBackend).GetField("_mixers", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(backend);
                string[] names = { "Master", "Music", "SoundEffects", "Ambience", "Interface", "Dialogue" };
                for (int i = 0; i < names.Length; i++) Check(system.getVCA("vca:/Geurts" + names[i], out mixers[i]));
                Set(service, "<State>k__BackingField", FORGE_AUDIO_STATE.READY);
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
                Assert.That(setting.Adapter.UnavailableReason(setting.Definition), Does.Contain("ERR_INVALID_HANDLE"));
                Assert.Throws<InvalidOperationException>(() => setting.Adapter.RestoreAsync(captured, CancellationToken.None));
            }
            finally
            {
                if (service != null) { Set(service, "_backend", null); service.Dispose(); }
                Check(system.release());
            }
        }
        private static void Set(object owner, string field, object value) => owner.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(owner, value);
        private static void Check(FMOD.RESULT result) => Assert.That(result, Is.EqualTo(FMOD.RESULT.OK));

} }
