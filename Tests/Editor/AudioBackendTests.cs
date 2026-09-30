// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Linq;
using Geurts.GameForge.God;
using NUnit.Framework;
using UnityEngine;
namespace Geurts.GameForge.Audio.Tests
{
    /// <summary>Backend-independent source and installation checks, including installations without FMOD.</summary>
    public sealed class AudioBackendTests
    {
        /// <summary>Verifies core assembly independence and explicit Unity default.</summary>
        [Test, Category("AudioHeadless")]
        public void CoreHasNoFmodAssemblyReferenceAndNewConfigurationDefaultsToUnity()
        {
            Assert.That(typeof(AudioService).Assembly.GetReferencedAssemblies().Select(item => item.Name), Has.None.StartsWith("FMOD"));
            var configuration = ScriptableObject.CreateInstance<AudioProjectConfiguration>();
            try { Assert.That(configuration.BackendId, Is.EqualTo(AudioBackends.UnityId)); }
            finally { UnityEngine.Object.DestroyImmediate(configuration); }
        }
        /// <summary>Selection and assignment references survive rejected backend source validation.</summary>
        [Test, Category("AudioHeadless")]
        public void UnityRejectsMissingClipAndSnapshotWithoutDiscardingReferences()
        {
            var configuration = ScriptableObject.CreateInstance<AudioProjectConfiguration>(); var library = ScriptableObject.CreateInstance<SoundLibrary>();
            var sound = ScriptableObject.CreateInstance<AudioSoundDefinition>();
            var listenerObject = new GameObject("audio_validation_listener"); var listener = listenerObject.AddComponent<AudioListener>();
            try
            {
                sound.Id = "test_sound"; library.Sounds = new[] { sound }; configuration.Library = library;
                using (var backend = AudioBackends.Create(AudioBackends.UnityId))
                {
                    Assert.That(backend.Validate(configuration, listener), Does.Contain("AudioClip"));
                    configuration.DialogueDuckSnapshot = sound;
                    Assert.That(backend.Validate(configuration, listener), Does.Contain("snapshot"));
                    Assert.That(configuration.DialogueDuckSnapshot, Is.SameAs(sound)); Assert.That(configuration.BackendId, Is.EqualTo(AudioBackends.UnityId));
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(listenerObject); UnityEngine.Object.DestroyImmediate(sound); UnityEngine.Object.DestroyImmediate(library); UnityEngine.Object.DestroyImmediate(configuration); }
        }
        /// <summary>Native-only capabilities reject explicitly on Unity without initializing audio.</summary>
        [Test, Category("AudioHeadless")]
        public void UnityReportsUnsupportedNativeOperations()
        {
            using (var backend = AudioBackends.Create(AudioBackends.UnityId))
            {
                Assert.That(backend.SetGlobalParameter(new AudioParameterValue { Name = "intensity", Value = 1 }).Status, Is.EqualTo(FORGE_AUDIO_STATUS.INVALID_PARAMETER));
                Assert.That(backend.ValidateSnapshot(null).Status, Is.EqualTo(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION));
                Assert.That(backend.BankCount, Is.Zero);
            }
        }
    }
}
