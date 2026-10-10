// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Reflection;
using Geurts.GameForge.God;
using Geurts.GameForge.Audio.Editor;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Geurts.GameForge.ObjectPooling.FMOD;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Geurts.GameForge.Audio.Tests
{
    /// <summary>Real integration compile and local failure boundaries; these tests do not claim event-bank playback.</summary>
    [Category("AudioHeadless")]
    public sealed class ObjectPoolFmodTests
    {
        /// <summary>Explicit setup preserves foreign defaults and enable state, adds once and supports Undo in a marked background fixture.</summary>
        [Test] public void OptionalSetupPreservesSettingsAndComponentUndo()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            if (!File.Exists(Path.Combine(root, "OBJECT_POOLING_VALIDATION_ONLY.txt"))) Assert.Ignore("Requires an explicitly marked background fixture.");
            string directory = Path.Combine(root, "ProjectSettings/GeurtsGameForge"), path = Path.Combine(directory, AudioBrick.PackageId + ".json");
            byte[] original = File.Exists(path) ? File.ReadAllBytes(path) : null;
            var selected = Selection.activeObject; var owner = new GameObject("Audio pooling setup fixture");
            try
            {
                var store = new BrickSettingsStore(directory);
                store.SaveJson(AudioBrick.PackageId, "{\"foreign\":{\"keep\":42},\"audioDefaults\":{\"MUSIC\":{\"volume\":0.5}}}");
                store.SetEnabled(AudioBrick.PackageId, false);
                AudioProjectDefaults.SetFmodPoolingEnabled(true);
                Assert.That(AudioProjectDefaults.ReadFmodPoolingEnabled(), Is.True);
                var snapshot = store.Read(AudioBrick.PackageId);
                Assert.That(snapshot.enabled, Is.False);
                var payload = JObject.Parse(snapshot.json);
                Assert.That(payload["foreign"]["keep"].Value<int>(), Is.EqualTo(42));
                Assert.That(payload["audioDefaults"]["MUSIC"]["volume"].Value<float>(), Is.EqualTo(.5f));
                Selection.activeGameObject = owner;
                Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup();
                FmodAudioSetup.AddPoolingToSelected(); FmodAudioSetup.AddPoolingToSelected();
                Assert.That(owner.GetComponents<ObjectPoolFmodCompletion>().Length, Is.EqualTo(1));
                Undo.RevertAllDownToGroup(group);
                Assert.That(owner.GetComponents<ObjectPoolFmodCompletion>().Length, Is.Zero);
                AudioProjectDefaults.SetFmodPoolingEnabled(false);
                Assert.That(AudioProjectDefaults.ReadFmodPoolingEnabled(), Is.False);
            }
            finally
            {
                Selection.activeObject = selected; UnityEngine.Object.DestroyImmediate(owner);
                if (original != null) File.WriteAllBytes(path, original); else if (File.Exists(path)) File.Delete(path);
            }
        }
        /// <summary>A prefab authored against the removed assembly retains its component and serialized fields by script identity.</summary>
        [Test] public void ExistingStandaloneAdapterPrefabResolvesToAudio()
        {
            if (!File.Exists(Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "OBJECT_POOLING_VALIDATION_ONLY.txt"))) Assert.Ignore("Requires the explicit legacy prefab fixture.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Testing/ObjectPooling/LegacyFmodEffect.prefab");
            Assert.That(prefab, Is.Not.Null);
            var adapter = prefab.GetComponent<ObjectPoolFmodCompletion>();
            Assert.That(adapter, Is.Not.Null);
            Assert.That(adapter.GetType().Assembly.GetName().Name, Is.EqualTo("Geurts.GameForge.Audio.FMOD"));
            Assert.That(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(adapter))), Is.EqualTo("a82308d329886c74c949fd52a591ed25"));
            Assert.That(new SerializedObject(adapter).FindProperty("_playOnSpawn").boolValue, Is.True);
        }
        /// <summary>Returned and disposed generations cannot restart the adapter while it waits in the pool.</summary>
        /// <param name="dispose">Caller-supplied bool input selecting the dispose for this operation.</param>
        [TestCase(false)] [TestCase(true)] public void FinishedGenerationRejectsEveryPlaybackEntry(bool dispose)
        {
            var owner = new GameObject("FMOD completed ownership fixture");
            try
            {
                var adapter = owner.AddComponent<ObjectPoolFmodCompletion>(); var epoch = Guid.NewGuid();
                var lease = new ForgePoolLease(epoch, 1, 0, 1); var current = new ForgePoolLease(epoch, 1, 0, 2);
                Assert.That(adapter.Play(default), Is.False);
                adapter.PoolPrepare(lease);
                if (dispose) adapter.PoolDispose(); else adapter.PoolReturning(lease, FORGE_POOL_RETURN_REASON.EXPLICIT);
                Assert.That(adapter.Play(lease), Is.False); Assert.That(adapter.SetPaused(lease, true), Is.False);
                Assert.That(adapter.GetCompletion(lease), Is.EqualTo(FORGE_POOL_COMPLETION_STATE.FAILED));
                adapter.PoolPrepare(current); adapter.PoolReturning(lease, FORGE_POOL_RETURN_REASON.EXPLICIT);
                Assert.That(adapter.GetCompletion(current), Is.EqualTo(FORGE_POOL_COMPLETION_STATE.WAITING_TO_START));
                adapter.PoolDispose();
            }
            finally { UnityEngine.Object.DestroyImmediate(owner); }
        }
        /// <summary>Asserts unconfigured Event Fails Without Natural Completion using isolated fixture state.</summary>
        [Test] public void UnconfiguredEventFailsWithoutNaturalCompletion()
        {
            var owner = new GameObject("FMOD adapter fixture");
            bool previous = LogAssert.ignoreFailingMessages; LogAssert.ignoreFailingMessages = true;
            try
            {
                var adapter = owner.AddComponent<ObjectPoolFmodCompletion>(); var lease = new ForgePoolLease(Guid.NewGuid(), 1, 0, 1);
                adapter.PoolPrepare(lease); Assert.That(adapter.GetCompletion(lease), Is.EqualTo(FORGE_POOL_COMPLETION_STATE.WAITING_TO_START));
                Assert.That(adapter.Play(lease), Is.False); Assert.That(adapter.GetCompletion(lease), Is.EqualTo(FORGE_POOL_COMPLETION_STATE.FAILED));
                adapter.PoolDispose();
            }
            finally { LogAssert.ignoreFailingMessages = previous; UnityEngine.Object.DestroyImmediate(owner); }
        }
        /// <summary>Asserts invalid Handle And Stale Lease Are Not Completion using isolated fixture state.</summary>
        [Test] public void InvalidHandleAndStaleLeaseAreNotCompletion()
        {
            var owner = new GameObject("FMOD invalid handle fixture");
            try
            {
                var adapter = owner.AddComponent<ObjectPoolFmodCompletion>(); var lease = new ForgePoolLease(Guid.NewGuid(), 1, 0, 1); adapter.PoolPrepare(lease);
                typeof(ObjectPoolFmodCompletion).GetField("_state", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(adapter, FORGE_POOL_COMPLETION_STATE.RUNNING);
                typeof(ObjectPoolFmodCompletion).GetField("_owned", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(adapter, true);
                Assert.That(adapter.GetCompletion(lease), Is.EqualTo(FORGE_POOL_COMPLETION_STATE.FAILED));
                Assert.That(adapter.SetPaused(default, true), Is.False); Assert.That(adapter.GetCompletion(default), Is.EqualTo(FORGE_POOL_COMPLETION_STATE.FAILED)); adapter.PoolDispose();
            }
            finally { UnityEngine.Object.DestroyImmediate(owner); }
        }
    }
}
