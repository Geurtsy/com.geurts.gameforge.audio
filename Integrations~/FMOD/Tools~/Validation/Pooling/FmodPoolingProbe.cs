// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using FMOD;
using FMOD.Studio;
using FMODUnity;
using Geurts.GameForge.God;
using Geurts.GameForge.ObjectPooling;
using Geurts.GameForge.ObjectPooling.FMOD;
using UnityEngine;

/// <summary>Explicit isolated fixture for real FMOD event and pool ownership behavior; never imported automatically.</summary>
public sealed class FmodPoolingProbe : MonoBehaviour
{
    [SerializeField, Tooltip("Explicitly generated particle and FMOD prefab policy.")] private ObjectPoolObject _definition;
    private readonly List<string> _checks = new List<string>();
    private readonly List<Bank> _banks = new List<Bank>();
    public static bool Complete { get; private set; }
    public static string Failure { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetState() { Complete = false; Failure = null; }
    private IEnumerator Start()
    {
        var run = Run();
        while (true)
        {
            bool next;
            try { next = run.MoveNext(); }
            catch (Exception error) { Failure = error.ToString(); Finish(); yield break; }
            if (!next) break;
            yield return run.Current;
        }
        Finish();
    }
    private IEnumerator Run()
    {
        yield return null;
        // Banks are explicitly copied synthetic fixtures. Core/adapter never acquires them on the user's behalf.
        var system = RuntimeManager.StudioSystem;
        system.getCoreSystem(out var core); Require(core.getVersion(out uint version)); Check(version == 0x00020314, "FMOD Unity runtime is exactly 2.03.14");
        foreach (string file in Directory.GetFiles(Path.Combine(Application.streamingAssetsPath, "PoolingFmodBanks"), "*.bank"))
        { Require(system.loadBankFile(file, LOAD_BANK_FLAGS.NORMAL, out var bank)); _banks.Add(bank); Require(bank.loadSampleData()); }
        Require(system.flushSampleLoading());
        Require(system.getBus("bus:/", out var master)); Require(master.setVolume(0));
        Require(system.getEvent("event:/Geurts/Interface/ValidationTone", out var tone)); Require(tone.getID(out var toneId));
        var prefabAdapter = _definition.Prefab.GetComponentInChildren<ObjectPoolFmodCompletion>();
        typeof(ObjectPoolFmodCompletion).GetField("_event", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(prefabAdapter, new EventReference { Guid = toneId });
        var provider = ObjectPoolingRuntime.Service as ObjectPoolingService; Check(provider != null, "God owns the real pooling service");
        var request = new ForgePoolSpawnRequest(gameObject.scene, Vector3.zero, Quaternion.identity);
        Check(provider.TrySpawn(_definition, request, out var lease).Success, "Particle plus FMOD effect spawns");
        provider.TryGetInstance(lease, out var instance); var adapter = instance.GetComponentInChildren<ObjectPoolFmodCompletion>();
        Check(adapter.SetPaused(lease, true), "Owned FMOD event pauses");
        yield return new WaitForSecondsRealtime(.5f);
        Check(provider.TryGetInstance(lease, out _).Success && adapter.GetCompletion(lease) == FORGE_POOL_COMPLETION_STATE.PAUSED, "Completed particles wait for paused FMOD");
        Check(adapter.SetPaused(lease, false), "Owned FMOD event resumes");
        float deadline = Time.realtimeSinceStartup + 8;
        while (provider.TryGetInstance(lease, out _).Success && Time.realtimeSinceStartup < deadline) yield return null;
        Check(!provider.TryGetInstance(lease, out _).Success, "Natural real FMOD completion returns combined effect");
        yield return null; yield return null; Require(system.flushCommands());
        Check(!adapter.Play(lease), "Returned FMOD generation cannot restart");
        Require(tone.getInstanceCount(out int remaining)); Check(remaining == 0, "Natural completion releases every owned FMOD instance");

        // Reusing the same Unity clone must not give the old generation control over its new event.
        Check(provider.TrySpawn(_definition, request, out var second).Success, "FMOD clone reuses");
        provider.TryGetInstance(second, out var reused); Check(reused == instance, "FMOD reuse retains the actual Unity clone");
        adapter.PoolReturning(lease, FORGE_POOL_RETURN_REASON.EXPLICIT);
        Check(adapter.GetCompletion(second) != FORGE_POOL_COMPLETION_STATE.FAILED && !adapter.SetPaused(lease, true), "Stale cleanup and pause do not control the new generation");
        Check(provider.TryReturn(second).Success, "Forced pool return is accepted"); yield return null; yield return null; Require(system.flushCommands());
        Require(tone.getInstanceCount(out remaining)); Check(remaining == 0 && !adapter.Play(second), "Forced return stops/releases only its owned event");

        // The adapter must not stop another system's instance of the same event.
        Require(system.getEvent("event:/Geurts/Ambience/ValidationLoop", out var loop)); Require(loop.createInstance(out var unrelated));
        Require(unrelated.set3DAttributes(RuntimeUtils.To3DAttributes(gameObject))); Require(unrelated.start());
        for (int i = 0; i < 100; i++)
        {
            Check(provider.TrySpawn(_definition, request, out var cycle).Success, "FMOD cycle spawn " + i);
            provider.TryReturn(cycle); yield return null; yield return null;
        }
        Require(system.flushCommands()); Require(tone.getInstanceCount(out remaining)); Check(remaining == 0, "100 real Unity pool cycles leave no FMOD event instances");
        Require(unrelated.getPlaybackState(out var unrelatedState)); Check(unrelatedState != PLAYBACK_STATE.STOPPED, "Unrelated FMOD event remains playing");
        Check(provider.TrySpawn(_definition, request, out var stopping).Success, "Audio shutdown fixture spawns");
        provider.TryGetInstance(stopping, out var stoppingObject); var stoppingAdapter = stoppingObject.GetComponentInChildren<ObjectPoolFmodCompletion>();
        Check(stoppingAdapter.SetPaused(stopping, true), "Audio shutdown fixture owns an active paused event");
        BrickHost.Current.SetEnabled(Geurts.GameForge.Audio.AudioBrick.PackageId, false); yield return null; yield return null; Require(system.flushCommands());
        Require(tone.getInstanceCount(out remaining)); Check(remaining == 0 && !stoppingAdapter.Play(stopping), "Audio shutdown releases pooled FMOD playback and rejects restart");
        Require(unrelated.getPlaybackState(out unrelatedState)); Check(unrelatedState != PLAYBACK_STATE.STOPPED, "Audio shutdown preserves unrelated FMOD playback");
        BrickHost.Current.SetEnabled(Geurts.GameForge.Audio.AudioBrick.PackageId, true); yield return null;
        Require(unrelated.stop(global::FMOD.Studio.STOP_MODE.IMMEDIATE)); Require(unrelated.release());
        BrickHost.Current.SetEnabled(ObjectPoolingBrick.PackageId, false); yield return null; Require(system.flushCommands());
        Require(tone.getInstanceCount(out remaining)); Check(remaining == 0, "Service shutdown releases adapter resources");
    }
    private static void Require(RESULT result) { if (result != RESULT.OK) throw new InvalidOperationException("FMOD fixture: " + result); }
    private void Check(bool success, string label) { if (!success) throw new InvalidOperationException(label); _checks.Add("PASS " + label); }
    private void Finish()
    {
        foreach (var bank in _banks) bank.unload(); _banks.Clear();
        Complete = true;
        string report = null; string[] args = Environment.GetCommandLineArgs(); for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-poolFmodReport") report = args[i + 1];
        report ??= Path.Combine(Application.persistentDataPath, "PoolingFmodProbe.txt"); Directory.CreateDirectory(Path.GetDirectoryName(report));
        _checks.Insert(0, (Failure == null ? "PASS" : "FAIL") + " checks=" + _checks.Count + " Unity=" + Application.unityVersion);
        if (Failure != null) _checks.Add(Failure); File.WriteAllLines(report, _checks);
#if !UNITY_EDITOR
        Application.Quit(Failure == null ? 0 : 1);
#endif
    }
}
