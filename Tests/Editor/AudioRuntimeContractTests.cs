// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using Geurts.GameForge.God;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Geurts.GameForge.Audio.Tests
{
    [Category("AudioHeadless")]
    public sealed class AudioRuntimeContractTests
    {
        private string _root;
        /// <summary>Allocates a unique temporary ownership directory for each preference or lifecycle test.</summary>
        [SetUp] public void SetUp() { _root = Path.Combine(Path.GetTempPath(), "GeurtsAudioTests", Guid.NewGuid().ToString("N")); }
        /// <summary>Removes only the temporary directory owned by the completed test.</summary>
        [TearDown] public void TearDown()
        {
            string allowed = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "GeurtsAudioTests")) + Path.DirectorySeparatorChar;
            string target = Path.GetFullPath(_root);
            Assert.That(target.StartsWith(allowed, StringComparison.OrdinalIgnoreCase), Is.True);
            if (Directory.Exists(target)) Directory.Delete(target, true);
        }

        /// <summary>Rejects a partially valid preference record without applying its earlier categories.</summary>
        [Test] public void MalformedLaterCategoryDoesNotPartiallyApplyEarlierValues()
        {
            var store = new BrickSettingsStore(_root);
            store.SaveJson(AudioBrick.PackageId, "{\"audioPlayerOverrides\":{\"MASTER\":{\"volume\":0.1},\"MUSIC\":{\"volume\":\"bad\"}}}");
            using (var preferences = new AudioPreferences(store, "{}", () => true, () => 0))
            {
                Assert.That(preferences.SaveState, Is.EqualTo(FORGE_AUDIO_SAVE_STATE.FAILED));
                Assert.That(preferences.GetVolume(FORGE_AUDIO_CATEGORY.MASTER), Is.EqualTo(.8f));
                Assert.That(preferences.GetVolume(FORGE_AUDIO_CATEGORY.MUSIC), Is.EqualTo(1));
            }
        }

        /// <summary>Verifies a denied Windows replacement preserves the previous bytes and reports pending data as failed.</summary>
        [Test] public void DeniedPreferenceWriteRetainsExistingBytes()
        {
            var store = new BrickSettingsStore(_root); store.SaveJson(AudioBrick.PackageId, "{\"keep\":7}");
            string path = Path.Combine(_root, AudioBrick.PackageId + ".json"); byte[] before = File.ReadAllBytes(path);
            var preferences = new AudioPreferences(store, "{}", () => true, () => 0);
            try
            {
                File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.ReadOnly);
                preferences.SetVolume(FORGE_AUDIO_CATEGORY.MUSIC, .25f);
                Assert.That(preferences.Flush().Status, Is.EqualTo(FORGE_AUDIO_STATUS.SAVE_FAILED));
                Assert.That(File.ReadAllBytes(path), Is.EqualTo(before));
                Assert.That(preferences.GetVolume(FORGE_AUDIO_CATEGORY.MUSIC), Is.EqualTo(.25f));
                preferences.Dispose();
                Assert.That(File.ReadAllBytes(path), Is.EqualTo(before));
            }
            finally { File.SetAttributes(path, FileAttributes.Normal); preferences.Dispose(); }
        }

        /// <summary>Verifies default rejection and absence of FMOD or Audio assembly references in God.</summary>
        [Test] public void DefaultResultRejectsAndGodHasNoBackendReference()
        {
            Assert.That(default(ForgeAudioResult).Accepted, Is.False);
            Assert.That(typeof(IForgeAudioPlayback).Assembly.GetReferencedAssemblies().Select(a => a.Name), Has.None.Contains("FMOD"));
            Assert.That(typeof(IForgeAudioPlayback).Assembly.GetReferencedAssemblies().Select(a => a.Name), Has.None.EqualTo("Geurts.GameForge.Audio"));
        }
        /// <summary>Verifies player saves preserve foreign JSON fields and the freshly read enabled flag.</summary>
        [Test] public void PreferencesKeepForeignPayloadAndLatestEnabledState()
        {
            var store = new BrickSettingsStore(_root);
            store.SaveJson(AudioBrick.PackageId, "{\"other\":{\"keep\":7}}");
            using (var preferences = new AudioPreferences(store, "{}", () => true, () => 0))
            {
                Assert.That(preferences.GetVolume(FORGE_AUDIO_CATEGORY.MASTER), Is.EqualTo(.8f));
                Assert.That(preferences.SetVolume(FORGE_AUDIO_CATEGORY.MUSIC, .3f).Accepted, Is.True);
                Assert.That(preferences.SaveState, Is.EqualTo(FORGE_AUDIO_SAVE_STATE.PENDING));
                store.SetEnabled(AudioBrick.PackageId, false);
                Assert.That(preferences.Flush().Accepted, Is.True);
                var record = store.Read(AudioBrick.PackageId);
                Assert.That(record.enabled, Is.False);
                Assert.That(JObject.Parse(record.json)["other"]["keep"].Value<int>(), Is.EqualTo(7));
                Assert.That(JObject.Parse(record.json)["audioPlayerOverrides"]["MUSIC"]["volume"].Value<float>(), Is.EqualTo(.3f));
                preferences.ResetPreferences(); preferences.Flush();
                Assert.That(JObject.Parse(store.Read(AudioBrick.PackageId).json)["audioPlayerOverrides"], Is.Null);
                Assert.That(JObject.Parse(store.Read(AudioBrick.PackageId).json)["other"]["keep"].Value<int>(), Is.EqualTo(7));
            }
        }
        /// <summary>Verifies invalid numeric input cannot mutate preferences or emit accepted-change notifications.</summary>
        [Test] public void InvalidPreferenceNeverChangesAcceptedValueOrNotifies()
        {
            using (var preferences = new AudioPreferences(new BrickSettingsStore(_root), "{}", () => true, () => 0))
            {
                int notifications = 0; preferences.Changed += _ => notifications++;
                foreach (float bad in new[] { float.NaN, float.PositiveInfinity, -1, 1.1f }) Assert.That(preferences.SetVolume(FORGE_AUDIO_CATEGORY.MASTER, bad).Accepted, Is.False);
                Assert.That(preferences.GetVolume(FORGE_AUDIO_CATEGORY.MASTER), Is.EqualTo(.8f));
                Assert.That(notifications, Is.Zero);
                preferences.SetVolume(FORGE_AUDIO_CATEGORY.MASTER, 0);
                preferences.SetVolume(FORGE_AUDIO_CATEGORY.MASTER, 0);
                Assert.That(notifications, Is.EqualTo(1));
                Assert.That(preferences.GetVolume(FORGE_AUDIO_CATEGORY.MASTER), Is.Zero);
            }
        }
        /// <summary>Verifies malformed saved bytes survive a failed save and shutdown.</summary>
        [Test] public void MalformedPayloadIsNeverReplacedAndShutdownDoesNotClaimSaved()
        {
            var store = new BrickSettingsStore(_root);
            store.SaveJson(AudioBrick.PackageId, "{\"preserve\":7}");
            using (var preferences = new AudioPreferences(store, "{}", () => true, () => 0))
            {
                preferences.SetMuted(FORGE_AUDIO_CATEGORY.MUSIC, true);
                string path = Path.Combine(_root, AudioBrick.PackageId + ".json");
                File.WriteAllText(path, "MALFORMED-KEEP-EXACTLY"); byte[] before = File.ReadAllBytes(path);
                Assert.That(preferences.Flush().Status, Is.EqualTo(FORGE_AUDIO_STATUS.SAVE_FAILED));
                Assert.That(preferences.SaveState, Is.EqualTo(FORGE_AUDIO_SAVE_STATE.FAILED));
                Assert.That(File.ReadAllBytes(path), Is.EqualTo(before));
            }
        }
        /// <summary>Verifies stopped providers reject requests through retained references without native initialization.</summary>
        [Test] public void DisabledProviderRejectsStaleReferenceWithoutStartingFmod()
        {
            using (var registry = new BrickRegistry(new BrickSettingsStore(_root)))
            {
                registry.Register(new TestGod()); registry.Register(new AudioBrick());
                Assert.That(registry.TryGet<IForgeAudioPlayback>(out var provider), Is.True);
                Assert.That(provider.State, Is.EqualTo(FORGE_AUDIO_STATE.UNCONFIGURED));
                registry.Unregister(AudioBrick.PackageId);
                Assert.That(provider.State, Is.EqualTo(FORGE_AUDIO_STATE.STOPPED));
                Assert.That(provider.PlayOneShot(new ForgeAudioRequest("Unknown")).Status, Is.EqualTo(FORGE_AUDIO_STATUS.AUDIO_UNAVAILABLE));
                Assert.That(registry.TryGet<IForgeAudioPlayback>(out _), Is.False);
            }
        }
        /// <summary>Verifies duplicate-ID rejection, case-sensitive lookup and finite source validation.</summary>
        [Test] public void LibraryRejectsDuplicateOrdinalIdsButPreservesCase()
        {
            var bank = ScriptableObject.CreateInstance<AudioBankGroup>();
            var first = ScriptableObject.CreateInstance<SoundDefinition>();
            var second = ScriptableObject.CreateInstance<SoundDefinition>();
            var library = ScriptableObject.CreateInstance<SoundLibrary>();
            try
            {
                bank.Id = "Core"; bank.Banks = new[] { "Master" };
                first.Id = "Sound"; first.BankGroup = bank; first.Event = new FMODUnity.EventReference { Guid = new FMOD.GUID { Data1 = 1 } };
                second.Id = "Sound"; second.BankGroup = bank; second.Event = first.Event;
                library.Sounds = new[] { first, second };
                Assert.That(library.TryBuild(out _, out string error), Is.False); Assert.That(error, Does.Contain("Duplicate"));
                second.Id = "sound";
                Assert.That(library.TryBuild(out var lookup, out _), Is.True); Assert.That(lookup.Count, Is.EqualTo(2));
                first.Gain = float.NaN;
                Assert.That(library.TryBuild(out _, out _), Is.False);
            }
            finally { UnityEngine.Object.DestroyImmediate(library); UnityEngine.Object.DestroyImmediate(second); UnityEngine.Object.DestroyImmediate(first); UnityEngine.Object.DestroyImmediate(bank); }
        }
        private sealed class TestGod : IBrick
        {
            public string Id => BrickHost.GodId; public string DisplayName => "Test God"; public string Version => "0.18.0"; public string[] Dependencies => Array.Empty<string>();
            /// <summary>Starts the isolated test dependency without project integration.</summary>
            public void Start(BrickContext context) { }
            /// <summary>Stops the isolated test dependency without project integration.</summary>
            public void Stop() { }
        }
    }
}
