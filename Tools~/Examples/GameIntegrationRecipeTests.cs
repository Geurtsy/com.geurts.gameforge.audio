// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.Linq;
using System.Threading;
using Geurts.GameForge.Audio;
using Geurts.GameForge.God;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
namespace Geurts.GameForge.Examples.Tests
{
    /// <summary>Exercises the recipe with real built-in Audio playback in an isolated bootstrap Play session.</summary>
    public sealed class AudioIntegrationRecipeTests
    {
        /// <summary>Verifies built-in preparation, voice admission limits, exact-handle teardown and cancellation.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest] public IEnumerator BuiltInVoiceOwnsOnlyItsHandle()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var boot = new GameObject("CTRL_Recipe_Bootstrap"); boot.SetActive(false);
            var bootstrap = boot.AddComponent<ForgeBootstrap>();
            using (var serialized = new SerializedObject(bootstrap)) { serialized.FindProperty("_loadOnStart").boolValue = false; serialized.ApplyModifiedPropertiesWithoutUndo(); }
            boot.SetActive(true); yield return new EnterPlayMode();
            var sound = ScriptableObject.CreateInstance<AudioSoundDefinition>();
            var library = ScriptableObject.CreateInstance<SoundLibrary>();
            var project = ScriptableObject.CreateInstance<AudioProjectConfiguration>();
            var clip = AudioClip.Create("recipe_sound", 44100, 1, 44100, false);
            var bindingOwner = new GameObject("CTRL_Recipe_Audio"); bindingOwner.SetActive(false);
            try
            {
                // This isolated recipe owns the only audio route: a verified zero-PCM clip with zero gain.
                var samples = new float[clip.samples];
                Assert.That(clip.SetData(samples, 0), Is.True);
                Assert.That(clip.GetData(samples, 0), Is.True);
                Assert.That(samples.All(sample => sample == 0), Is.True);
                sound.Gain = 0;
                sound.Id = "recipe_sound"; sound.Clip = clip; sound.Mode = AUDIO_PLAYBACK_MODE.LOOP_2D;
                library.Sounds = new[] { sound }; project.Library = library; project.MuteWhenUnfocused = false;
                var listener = bindingOwner.AddComponent<AudioListener>(); var binding = bindingOwner.AddComponent<AudioBootstrapBinding>();
                binding.Project = project; binding.Listener = listener; bindingOwner.SetActive(true);
                var service = AudioService.Current; Assert.That(service, Is.Not.Null);
                float deadline = Time.realtimeSinceStartup + 15;
                while (service.State != FORGE_AUDIO_STATE.READY && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(service.State, Is.EqualTo(FORGE_AUDIO_STATE.READY), service.LastError);
                var play = GameSoundVoice.PlayAsync(service, sound, binding); while (!play.IsCompleted) yield return null;
                var first = play.GetAwaiter().GetResult(); Assert.That(service.IsActive(first.Handle), Is.True);
                var request = new AudioPlayRequest { Owner = binding, OwnerLimit = 256 };

                // Isolate each limit while keeping an owned voice live.
                sound.ConcurrentLimit = 1;
                Assert.That(service.TryPlay(sound, request, out var definitionRejected).Status, Is.EqualTo(FORGE_AUDIO_STATUS.VOICE_LIMIT_REACHED));
                Assert.That(definitionRejected.IsValid, Is.False);
                sound.ConcurrentLimit = 16;

                request.OwnerLimit = 1;
                Assert.That(service.TryPlay(sound, request, out var ownerRejected).Status, Is.EqualTo(FORGE_AUDIO_STATUS.VOICE_LIMIT_REACHED));
                Assert.That(ownerRejected.IsValid, Is.False);
                request.OwnerLimit = 256;

                project.ManagedCapacity = 1;
                Assert.That(service.TryPlay(sound, request, out var capacityRejected).Status, Is.EqualTo(FORGE_AUDIO_STATUS.VOICE_LIMIT_REACHED));
                Assert.That(capacityRejected.IsValid, Is.False);
                Assert.That(service.CountOwner(binding), Is.EqualTo(1));

                first.Dispose(); first.Dispose(); Assert.That(service.IsActive(first.Handle), Is.False);
                var nextPlay = GameSoundVoice.PlayAsync(service, sound, binding); while (!nextPlay.IsCompleted) yield return null;
                using var next = nextPlay.GetAwaiter().GetResult(); first.Dispose(); Assert.That(service.IsActive(next.Handle), Is.True);
                var cancelled = GameSoundVoice.PlayAsync(service, sound, binding, new CancellationToken(true));
                Assert.That(cancelled.IsCanceled, Is.True); Assert.That(service.CountOwner(binding), Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(bindingOwner); UnityEngine.Object.DestroyImmediate(project);
                UnityEngine.Object.DestroyImmediate(library); UnityEngine.Object.DestroyImmediate(sound); UnityEngine.Object.DestroyImmediate(clip);
            }
            yield return new ExitPlayMode();
        }
        /// <summary>Always leaves the disposable Editor outside Play Mode.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTearDown] public IEnumerator Cleanup() { if (EditorApplication.isPlaying) yield return new ExitPlayMode(); }
    }
}
