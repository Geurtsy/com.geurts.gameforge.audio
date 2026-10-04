// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FMODUnity;
using Geurts.GameForge.Audio;
using Geurts.GameForge.God;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Disposable Windows-player acceptance fixture using real FMOD banks and public Audio ownership APIs.</summary>
public sealed class AudioPlayerProbe : MonoBehaviour
{
    private readonly List<string> _checks = new List<string>();
    private readonly List<UnityEngine.Object> _assets = new List<UnityEngine.Object>();
    private AudioService _audio;
    private AudioBootstrapBinding _binding;
    private string _evidence;
    public static bool Complete { get; private set; }
    public static string Failure { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetProbeState() { Complete = false; Failure = null; }
    private async void Start()
    {
        _evidence = Environment.GetEnvironmentVariable("GEURTS_AUDIO_PLAYER_EVIDENCE") ?? Path.Combine(Application.persistentDataPath, "audio-validation.txt");
        try { await Run(); File.WriteAllLines(_evidence, new[] { "PASS", "Unity=" + Application.unityVersion, "Audio=" + AudioBrick.PackageVersion }.Concat(_checks)); if (!Application.isEditor) Application.Quit(0); }
        catch (Exception error) { Failure = error.ToString(); File.WriteAllText(_evidence, "FAIL\n" + error + "\n" + string.Join("\n", _checks)); if (!Application.isEditor) Application.Quit(1); }
        finally { _audio?.Dispose(); Complete = true; }
    }
    private void Require(bool condition, string check) { if (!condition) throw new InvalidOperationException(check); _checks.Add(check); }
    private static void Native(FMOD.RESULT result) { if (result != FMOD.RESULT.OK) throw new InvalidOperationException("FMOD: " + result); }
    private async Task Until(Func<bool> condition, string operation, double seconds = 10)
    {
        double deadline = Time.realtimeSinceStartupAsDouble + seconds;
        while (!condition()) { if (Time.realtimeSinceStartupAsDouble > deadline) throw new TimeoutException(operation); await Task.Yield(); }
    }
    private T Asset<T>() where T : ScriptableObject { var result = ScriptableObject.CreateInstance<T>(); _assets.Add(result); return result; }
    private async Task Run()
    {
        await Until(() => AudioService.Current != null, "Audio discovery"); _audio = AudioService.Current;
        Require(_audio.State == FORGE_AUDIO_STATE.UNCONFIGURED, "Registration does not acquire native content.");
        var names = new[] { "Master", "Master.strings", "GeurtsMix", "GeurtsInterface", "GeurtsSoundEffects", "GeurtsMusic", "GeurtsAmbience", "GeurtsDialogue" };
        foreach (string name in names) RuntimeManager.LoadBank(name, true);
        Native(RuntimeManager.StudioSystem.flushSampleLoading());
        var group = Asset<AudioBankGroup>(); group.Id = "Validation"; group.Banks = names; group.PreloadSamples = true;
        var paths = new[] { "Interface/ValidationTone", "SoundEffects/ValidationPositional", "Music/ValidationMusicA", "Music/ValidationMusicB", "Ambience/ValidationAmbienceBed", "Ambience/ValidationLoop", "Dialogue/ValidationDialogueA", "Dialogue/ValidationDialogueB" };
        var categories = new[] { FORGE_AUDIO_CATEGORY.INTERFACE, FORGE_AUDIO_CATEGORY.SOUND_EFFECTS, FORGE_AUDIO_CATEGORY.MUSIC, FORGE_AUDIO_CATEGORY.MUSIC, FORGE_AUDIO_CATEGORY.AMBIENCE, FORGE_AUDIO_CATEGORY.AMBIENCE, FORGE_AUDIO_CATEGORY.DIALOGUE, FORGE_AUDIO_CATEGORY.DIALOGUE };
        var sounds = new SoundDefinition[paths.Length];
        for (int i = 0; i < paths.Length; i++)
        {
            var sound = Asset<SoundDefinition>(); sounds[i] = sound; sound.Id = paths[i]; sound.Category = categories[i]; sound.BankGroup = group;
            Native(RuntimeManager.StudioSystem.getEvent("event:/Geurts/" + paths[i], out var description)); Native(description.getID(out var guid)); Native(description.is3D(out bool spatial)); Native(description.isOneshot(out bool oneShot));
            sound.Event = new EventReference { Guid = guid }; sound.Mode = oneShot ? (spatial ? AUDIO_PLAYBACK_MODE.ONE_SHOT_3D : AUDIO_PLAYBACK_MODE.ONE_SHOT_2D) : (spatial ? AUDIO_PLAYBACK_MODE.LOOP_3D : AUDIO_PLAYBACK_MODE.LOOP_2D);
        }
        var duck = Asset<SoundDefinition>(); duck.Id = "DialogueDuck"; duck.Category = FORGE_AUDIO_CATEGORY.DIALOGUE; duck.BankGroup = group; duck.Mode = AUDIO_PLAYBACK_MODE.LOOP_2D;
        Native(RuntimeManager.StudioSystem.getEvent("snapshot:/GeurtsDialogueDuck", out var duckDescription)); Native(duckDescription.getID(out var duckGuid)); duck.Event = new EventReference { Guid = duckGuid };
        var library = Asset<SoundLibrary>(); library.Sounds = sounds.Concat(new[] { duck }).ToArray();
        var project = Asset<AudioProjectDefinition>(); project.Library = library; project.StartupGroups = new[] { group }; project.DialogueDuckSnapshot = duck; project.ManagedCapacity = 4; project.MuteWhenUnfocused = false;
        var categoryNames = new[] { "Master", "Music", "SoundEffects", "Ambience", "Interface", "Dialogue" };
        project.Categories = categoryNames.Select((name, index) => new AudioCategoryMapping { Category = (FORGE_AUDIO_CATEGORY)index, VcaPath = "vca:/Geurts" + name }).ToArray();
        var host = new GameObject("CTRL_Audio_FmodValidationBinding"); host.SetActive(false); SceneManager.MoveGameObjectToScene(host, ForgeBootstrap.RequireOwnershipScene()); _binding = host.AddComponent<AudioBootstrapBinding>(); _binding.Project = project; _binding.Listener = host.AddComponent<StudioListener>(); host.SetActive(true);
        await Until(() => _audio.State == FORGE_AUDIO_STATE.READY || _audio.State == FORGE_AUDIO_STATE.FAILED, "Startup preparation");
        Require(_audio.State == FORGE_AUDIO_STATE.READY, "Explicit native bank preparation reaches Ready: " + _audio.LastError);
        foreach (string name in names) RuntimeManager.UnloadBank(name);
        Require(_audio.BankCount == 8, "Audio owns eight startup bank interests after external fixture leases are returned.");
        Require(_audio.PlayOneShot(new ForgeAudioRequest("missing")).Status == FORGE_AUDIO_STATUS.SOUND_NOT_FOUND, "Unknown IDs reject without instances.");
        var owner = new GameObject("Validation sound owner");
        int callbacks = 0; AUDIO_COMPLETION_REASON reason = default;
        var request = new AudioPlayRequest { Owner = owner, OwnerLimit = 4, Completed = (_, value) => { callbacks++; reason = value; } };
        Require(_audio.TryPlay(sounds[0], request, out var shot).Accepted, "Actual two-dimensional one-shot starts.");
        await Until(() => !_audio.IsActive(shot), "Natural one-shot completion");
        Require(callbacks == 1 && reason == AUDIO_COMPLETION_REASON.NATURAL, "Natural completion calls the owner exactly once.");
        Require(_audio.TryStop(shot).Status == FORGE_AUDIO_STATUS.STALE_HANDLE, "Completed handles cannot control later instances.");
        Require(_audio.TryPlay(sounds[5], new AudioPlayRequest { Owner = owner }, out _).Status == FORGE_AUDIO_STATUS.INVALID_PARAMETER, "Spatial sounds require explicit position or attachment.");
        var spatialRequest = new AudioPlayRequest { Owner = owner, HasPosition = true, Position = Vector3.forward * 2, OwnerLimit = 4 };
        Require(_audio.TryPlay(sounds[5], spatialRequest, out var loop).Accepted, "Actual spatial loop starts with a single listener.");
        Require(_audio.TryPause(loop, true).Accepted, "Handle pause is accepted."); await Task.Delay(100);
        Native(RuntimeManager.GetEventDescription(sounds[5].Event).getInstanceList(out var instances)); Native(instances.Single().getPaused(out bool paused)); Require(paused, "Pause reaches the real native instance.");
        using (_audio.AcquirePause(FORGE_AUDIO_CATEGORY.AMBIENCE))
        {
            _audio.TryPause(loop, false); await Task.Delay(100); Native(instances.Single().getPaused(out paused)); Require(paused, "Owner unpause cannot override an active category pause lease.");
        }
        await Task.Delay(100); Native(instances.Single().getPaused(out paused)); Require(!paused, "Returning the last category pause lease resumes the instance.");
        project.MuteWhenUnfocused = true;
        Native(RuntimeManager.StudioSystem.getVCA("vca:/GeurtsMaster", out var masterVca)); Native(masterVca.getVolume(out float masterBefore));
        _binding.transform.Find("CTRL_Audio_Runtime").gameObject.SendMessage("OnApplicationFocus", false);
        await Task.Delay(300); Native(instances.Single().getVolume(out float focusVolume)); Native(masterVca.getVolume(out float masterAfter));
        Require(Math.Abs(focusVolume) < .0001f && Math.Abs(masterBefore - masterAfter) < .0001f, "Focus attenuation silences owned instances without changing Settings-controllable VCA gain.");
        _binding.transform.Find("CTRL_Audio_Runtime").gameObject.SendMessage("OnApplicationFocus", true); await Task.Delay(300);
        Native(instances.Single().getVolume(out focusVolume)); Require(focusVolume > .99f, "Focus restoration restores the instance envelope."); project.MuteWhenUnfocused = false;
        _audio.ReleaseOwner(owner); Require(!_audio.IsActive(loop), "Owner release stops only owned instances immediately.");
        var limits = new List<AudioHandle>(); for (int i = 0; i < 4; i++) { Require(_audio.TryPlay(sounds[5], spatialRequest, out var handle).Accepted, "Capacity slot " + i + " starts."); limits.Add(handle); }
        Require(_audio.TryPlay(sounds[5], spatialRequest, out _).Status == FORGE_AUDIO_STATUS.VOICE_LIMIT_REACHED, "Managed capacity rejects excess voices.");
        foreach (var handle in limits) _audio.TryStop(handle, true);
        Require(_audio.TryPlay(sounds[5], spatialRequest, out var replacement).Accepted, "A returned capacity slot can be reused.");
        Require(_audio.TryStop(limits[0]).Status == FORGE_AUDIO_STATUS.STALE_HANDLE && _audio.IsActive(replacement), "Slot reuse cannot revive an earlier generation."); _audio.TryStop(replacement, true);
        var scene = SceneManager.CreateScene("Audio validation owner scene"); var sceneOwner = new GameObject("Scene owner"); SceneManager.MoveGameObjectToScene(sceneOwner, scene);
        Require(_audio.TryPlay(sounds[5], new AudioPlayRequest { Owner = sceneOwner, HasPosition = true }, out var sceneLoop).Accepted, "Scene-owned playback starts.");
        var unload = SceneManager.UnloadSceneAsync(scene); await Until(() => unload.isDone, "Scene unload"); Require(!_audio.IsActive(sceneLoop), "Scene unload releases its owned playback.");
        var cancel = new CancellationToken(true); bool cancelled = false; try { using (await _audio.AcquireBankGroupAsync(group, cancel)) { } } catch (OperationCanceledException) { cancelled = true; }
        Require(cancelled && _audio.BankCount == 8, "Cancelled bank acquisition preserves existing interests.");
        Require((await _audio.Music.PlayCue(sounds[2])).Accepted, "Music prepares and starts a real cue."); await Task.Delay(1600);
        Require((await _audio.Music.PlayCue(sounds[3])).Accepted, "Music prepares a replacement cue."); Require(_audio.ActiveCount <= 2, "Music transition keeps at most two managed instances."); await Task.Delay(1700);
        Require(_audio.Music.CurrentCue == sounds[3] && _audio.ActiveCount == 1, "Music transition returns its outgoing instance."); _audio.Music.Stop(); await Task.Delay(1700);
        Require((await _audio.Ambience.Play(sounds[4])).Accepted, "Ambience prepares and starts its real category."); await Task.Delay(1100); _audio.Ambience.Stop(); await Task.Delay(1100);
        var order = new List<string>();
        Require((await _audio.Dialogue.Enqueue(new DialogueLine { Owner = owner, Sound = sounds[6], SubtitleKey = "first", Started = order.Add })).Accepted, "Dialogue queues its first prepared line.");
        Require((await _audio.Dialogue.Enqueue(new DialogueLine { Owner = owner, Sound = sounds[7], SubtitleKey = "second", Started = order.Add })).Accepted, "Dialogue queues its second prepared line.");
        await Until(() => order.Count == 2 && _audio.ActiveCount == 0, "Ordered dialogue completion", 12);
        Require(order.SequenceEqual(new[] { "first", "second" }), "Dialogue preparation preserves requested order and returns ducking ownership.");
        long before = GC.GetAllocatedBytesForCurrentThread(); var timer = Stopwatch.StartNew();
        for (int i = 0; i < 1000; i++) { if (!_audio.TryPlay(sounds[5], spatialRequest, out var stress).Accepted) throw new InvalidOperationException("Stress start failed"); _audio.TryStop(stress, true); if (i % 100 == 0) await Task.Yield(); }
        timer.Stop(); Native(RuntimeManager.StudioSystem.flushCommands()); Native(RuntimeManager.GetEventDescription(sounds[5].Event).getInstanceCount(out int remaining));
        Require(remaining == 0 && _audio.ActiveCount == 0, "One thousand wrapper start/stop cycles leave zero native and managed instances."); _checks.Add("Wrapper1000 elapsedMs=" + timer.ElapsedMilliseconds + "; allocatedBytes=" + (GC.GetAllocatedBytesForCurrentThread() - before));
        host.SetActive(false); Require(_audio.State == FORGE_AUDIO_STATE.UNCONFIGURED && _audio.ActiveCount == 0 && _audio.BankCount == 0, "Unbinding releases all owned content.");
        host.SetActive(true); await Until(() => _audio.State == FORGE_AUDIO_STATE.READY, "Rebind"); Require(_audio.BankCount == 8, "Repeated binding restores exactly one set of owned banks.");
        var retained = _audio; BrickHost.Current.Unregister(AudioBrick.PackageId); Require(retained.State == FORGE_AUDIO_STATE.STOPPED && retained.ActiveCount == 0 && retained.BankCount == 0, "Brick stop withdraws playback and releases native ownership.");
        Require(retained.PlayOneShot(new ForgeAudioRequest(sounds[0].Id)).Status == FORGE_AUDIO_STATUS.AUDIO_UNAVAILABLE, "Retained provider rejects playback after shutdown.");
        UnityEngine.Object.Destroy(host); UnityEngine.Object.Destroy(owner); foreach (var asset in _assets) UnityEngine.Object.Destroy(asset);
    }
}
