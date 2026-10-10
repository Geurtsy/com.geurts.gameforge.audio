// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Linq;
using Geurts.GameForge.God;
using NUnit.Framework;
using UnityEngine;
using Geurts.GameForge.Audio.Editor;
using Geurts.GameForge.God.Editor;
using UnityEngine.UIElements;
using UnityEditor;
using System.Reflection;
namespace Geurts.GameForge.Audio.Tests
{
    /// <summary>Backend-independent source and installation checks, including installations without FMOD.</summary>
    public sealed class AudioBackendTests
    {
        /// <summary>Inspecting both integration workflows retains configuration, content, scenes and silent playback.</summary>
        /// <param name="fmodSelected">Caller-supplied bool input selecting the fmod selected for this operation.</param>
        [TestCase(false), TestCase(true), Category("AudioHeadless")]
        public void IntegrationSectionsAreReadOnlyAndKeepTheSelectedBackend(bool fmodSelected)
        {
            var configuration = ScriptableObject.CreateInstance<AudioProjectConfiguration>();
            var library = ScriptableObject.CreateInstance<SoundLibrary>();
            var sound = ScriptableObject.CreateInstance<AudioSoundDefinition>();
            configuration.Library = library; library.Sounds = new[] { sound };
            configuration.SelectBackend(fmodSelected ? AudioBackends.FmodId : AudioBackends.UnityId);
            var before = EditorJsonUtility.ToJson(configuration);
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var dirty = scene.isDirty; var objects = scene.rootCount;
            var service = AudioService.Current;
            var active = service?.ActiveCount;
            AudioWindow window = null;
            try
            {
                window = ScriptableObject.CreateInstance<AudioWindow>();
                typeof(AudioWindow).GetField("_configuration", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(window, configuration);
                window.CreateGUI();
                var root = window.rootVisualElement;
                var unity = root.Q<Foldout>("audio_unity_integration");
                var fmod = root.Q<Foldout>("audio_fmod_integration");
                Assert.That(unity, Is.Not.Null); Assert.That(fmod, Is.Not.Null);
                Assert.That(unity.Contains(fmod), Is.False); Assert.That(fmod.Contains(unity), Is.False);
                Assert.That(root.ClassListContains(ForgeEditorTheme.RootClass), Is.True);
                Assert.That(root.styleSheets.count, Is.GreaterThan(0));
                Assert.That(unity.Q<HelpBox>(), Is.Not.Null); Assert.That(fmod.Q<HelpBox>(), Is.Not.Null);
                Assert.That(unity.value, Is.EqualTo(!fmodSelected)); Assert.That(fmod.value, Is.EqualTo(fmodSelected));
                unity.value = true; fmod.value = true; unity.value = false; fmod.value = false;
                window.CreateGUI();
                Assert.That(EditorJsonUtility.ToJson(configuration), Is.EqualTo(before));
                Assert.That(configuration.Library.Sounds.Single(), Is.SameAs(sound));
                Assert.That(AudioService.Current, Is.SameAs(service)); Assert.That(service?.ActiveCount, Is.EqualTo(active));
                Assert.That(scene.isDirty, Is.EqualTo(dirty)); Assert.That(scene.rootCount, Is.EqualTo(objects));
                Assert.That(root.Q<Label>("audio_result").text, Does.Contain("explicit action"));
            }
            finally
            {
                if (window != null) UnityEngine.Object.DestroyImmediate(window);
                UnityEngine.Object.DestroyImmediate(configuration); UnityEngine.Object.DestroyImmediate(library); UnityEngine.Object.DestroyImmediate(sound);
            }
        }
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
