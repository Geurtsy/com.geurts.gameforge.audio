// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Reflection;
using Geurts.GameForge.God;
using NUnit.Framework;
using Geurts.GameForge.ObjectPooling.FMOD;
using UnityEngine;
using UnityEngine.TestTools;

namespace Geurts.GameForge.Audio.Tests
{
    /// <summary>Real integration compile and local failure boundaries; these tests do not claim event-bank playback.</summary>
    [Category("AudioHeadless")]
    public sealed class ObjectPoolFmodTests
    {
        /// <summary>Returned and disposed generations cannot restart the adapter while it waits in the pool.</summary>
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
