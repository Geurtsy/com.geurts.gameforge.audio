// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Geurts.GameForge.Audio;
using Geurts.GameForge.God;
using Geurts.GameForge.ObjectPooling;
using UnityEngine;
using UnityEngine.SceneManagement;
#if GEURTS_AUDIO_FMOD_VALIDATION
using FMODUnity;
#endif

/// <summary>Opt-in disposable-project probe of the real service and real selected backends; never listening evidence.</summary>
public sealed class AudioBackendProbe : MonoBehaviour
{
    public static bool Complete { get; private set; }
    public static string Failure { get; private set; }
    private readonly List<string> _checks = new List<string>();
    private readonly List<UnityEngine.Object> _assets = new List<UnityEngine.Object>();
    private AudioService _service;
    private GameObject _bootstrap, _owner;
    private Scene _content;
    private AudioBootstrapBinding _binding;
    private AudioSoundDefinition _sound;
    private AudioProjectConfiguration _configuration;
    private float _deadline;
    [SerializeField, Tooltip("Disposable prefab policy for real optional pooling checks.")] private ObjectPoolObject _poolDefinition;
#if GEURTS_AUDIO_FMOD_VALIDATION
    [SerializeField, Tooltip("Disposable legacy FMOD completion policy.")] private ObjectPoolObject _fmodPoolDefinition;
#endif
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetProbeState() { Complete = false; Failure = null; }
    private IEnumerator Start()
    {
        _deadline = Time.realtimeSinceStartup + 60;
        var stack = new Stack<IEnumerator>(); stack.Push(Run());
        while (stack.Count > 0)
        {
            object current;
            try
            {
                if (Time.realtimeSinceStartup > _deadline) throw new TimeoutException("Audio backend probe deadline.");
                var run = stack.Peek(); if (!run.MoveNext()) { stack.Pop(); continue; }
                current = run.Current; if (current is IEnumerator nested) { stack.Push(nested); continue; }
            }
            catch (Exception error) { Failure = error.ToString(); break; }
            yield return current;
        }
        _service?.Dispose(); if (_bootstrap) Destroy(_bootstrap); if (_owner) Destroy(_owner); foreach (var asset in _assets) if (asset) Destroy(asset);
        if (_content.IsValid() && _content.isLoaded) yield return SceneManager.UnloadSceneAsync(_content);
        Complete = true;
        string report = Environment.GetEnvironmentVariable("GEURTS_AUDIO_PLAYER_EVIDENCE");
        if (!string.IsNullOrEmpty(report)) File.WriteAllText(report, JsonUtility.ToJson(new Report { unity = Application.unityVersion, failure = Failure, checks = _checks.ToArray(), backend =
#if GEURTS_AUDIO_FMOD_VALIDATION
            "Unity and FMOD"
#else
            "Unity without FMOD"
#endif
        }, true));
        if (!Application.isEditor) Application.Quit(Failure == null ? 0 : 1);
    }
    private IEnumerator Run()
    {
        yield return null;
        _service = AudioService.Current; Check(_service != null, "God owns the running production Audio service");
        _configuration = Asset<AudioProjectConfiguration>(); _sound = Asset<AudioSoundDefinition>(); var library = Asset<SoundLibrary>();
        // This hidden operation fixture verifies category gain independently of desktop focus.
        // Physical focus/output-device behavior remains a separate acceptance requirement.
        _configuration.MuteWhenUnfocused = false;
        _sound.Id = "validation_clip"; _sound.Category = FORGE_AUDIO_CATEGORY.INTERFACE;
        _sound.Clip = AudioClip.Create("SND_Audio_ValidationTone", 44100, 1, 44100, false); _assets.Add(_sound.Clip);
        var samples = new float[44100]; for (int i = 0; i < samples.Length; i++) samples[i] = .01f * Mathf.Sin(i * 2 * Mathf.PI * 440 / 44100); _sound.Clip.SetData(samples, 0);
        library.Sounds = new[] { _sound }; _configuration.Library = library;
        Scene bootstrapScene = ForgeBootstrap.RequireOwnershipScene();
        _content = SceneManager.CreateScene("SCN_Audio_ValidationContent"); SceneManager.SetActiveScene(_content);
        var wrong = new GameObject("CTRL_Audio_RejectedBinding"); wrong.SetActive(false); var wrongBinding = wrong.AddComponent<AudioBootstrapBinding>(); wrongBinding.Project = _configuration;
        var rejected = _service.Bind(wrongBinding);
        Check(!rejected.Accepted && rejected.Status == FORGE_AUDIO_STATUS.INVALID_CONFIGURATION && _service.State == FORGE_AUDIO_STATE.UNCONFIGURED && !wrong.transform.Find("CTRL_Audio_Runtime"), "Content-scene binding rejects before acquiring a backend or runtime host");
        Destroy(wrong); yield return null;
        _bootstrap = new GameObject("CTRL_Audio_ValidationBinding"); _bootstrap.SetActive(false); SceneManager.MoveGameObjectToScene(_bootstrap, bootstrapScene); var listener = _bootstrap.AddComponent<AudioListener>();
        _binding = _bootstrap.AddComponent<AudioBootstrapBinding>(); _binding.Project = _configuration; _binding.Listener = listener;
        _bootstrap.SetActive(true);
        _owner = new GameObject("AUD_Audio_ValidationOwner");
        Check(_configuration.BackendId == AudioBackends.UnityId, "New configuration selects Unity even when FMOD is installed");
        Check(_service.Bind(_binding).Accepted, "Unity binding accepted without native bank configuration");
        yield return Ready();
        Check(_service.BackendId == AudioBackends.UnityId && _service.BankCount == 0, "Exactly Unity is selected with no owned native banks");
        Check(_bootstrap.transform.Find("CTRL_Audio_Runtime") != null, "Audio runtime is a bootstrap child, not a persistent global object");
        Check(_bootstrap.transform.Find("CTRL_Audio_Runtime").gameObject.scene == bootstrapScene && SceneManager.GetActiveScene() == _content, "Audio runtime belongs to the ordinary retained bootstrap while content is active");
        yield return Ownership("Unity");
        yield return UnityControllers();
        yield return PoolOwnership("Unity");
        _sound.Mode = AUDIO_PLAYBACK_MODE.LOOP_2D;
        Check(_service.TryPlay(_sound, new AudioPlayRequest { Owner = _owner }, out var oldVoice).Accepted, "Unity loop starts before backend-switch test");
        var unavailable = _service.SwitchBackend("unknown_backend");
        Check(!unavailable.Accepted && _service.IsActive(oldVoice) && _configuration.BackendId == AudioBackends.UnityId && _sound.Clip, "Rejected selection retains existing playback, selection and clip assignment");
#if GEURTS_AUDIO_FMOD_VALIDATION
        Check(!RuntimeManager.IsInitialized, "Selecting Unity did not initialize FMOD RuntimeManager");
        var legacy = Asset<AudioProjectDefinition>(); var native = Asset<SoundDefinition>(); var group = Asset<AudioBankGroup>();
        group.Id = "validation_banks"; group.Banks = new[] { "Master", "Master.strings", "GeurtsMix", "GeurtsInterface", "GeurtsMusic", "GeurtsSoundEffects", "GeurtsDialogue", "GeurtsAmbience" };
        legacy.Library = library; legacy.StartupGroups = new[] { group };
        string[] names = { "Master", "Music", "SoundEffects", "Ambience", "Interface", "Dialogue" }; legacy.Categories = new AudioCategoryMapping[6];
        for (int i = 0; i < 6; i++) legacy.Categories[i] = new AudioCategoryMapping { Category = (FORGE_AUDIO_CATEGORY)i, VcaPath = "vca:/Geurts" + names[i] };
        native.Id = "native_SND_Audio_ValidationTone"; native.Category = _sound.Category; native.Mode = AUDIO_PLAYBACK_MODE.ONE_SHOT_2D; native.BankGroup = group;
        // Explicit native lookup happens only as part of choosing/preparing the FMOD test, after Unity independence was checked.
        var studio = _bootstrap.AddComponent<StudioListener>(); _binding.BackendListeners = new Component[] { studio };
        foreach (string file in Directory.GetFiles(Environment.GetEnvironmentVariable("GEURTS_AUDIO_TEST_BANKS") ?? Application.streamingAssetsPath, "*.bank"))
            Require(RuntimeManager.StudioSystem.loadBankFile(file, FMOD.Studio.LOAD_BANK_FLAGS.NORMAL, out _));
        Require(RuntimeManager.StudioSystem.getEvent("event:/Geurts/Interface/ValidationTone", out var description)); Require(description.getID(out var id)); native.Event = new EventReference { Guid = id };
        // Release the temporary lookup system's external bank interests; selected backend owns its own subsequent acquisitions.
        Require(RuntimeManager.StudioSystem.unloadAll()); Require(RuntimeManager.StudioSystem.flushCommands());
        _sound.Mode = AUDIO_PLAYBACK_MODE.ONE_SHOT_2D; _sound.BackendAssignments = new ScriptableObject[] { native }; _configuration.BackendConfigurations = new ScriptableObject[] { legacy };
        Check(legacy.BackendId == AudioBackends.FmodId, "Legacy FMOD configuration retains FMOD without a new serialized selection");
        Check(_service.SwitchBackend(AudioBackends.FmodId).Accepted, "Explicit switch accepts separate FMOD assignment and configuration");
        Check(!_service.IsActive(oldVoice) && _service.ActiveCount == 0, "Switch releases every old Unity voice before FMOD preparation");
        yield return Ready();
        Require(RuntimeManager.CoreSystem.getVersion(out uint version)); Check(version == 0x00020314, "FMOD runtime is exactly 2.03.14");
        Check(_service.BackendId == AudioBackends.FmodId && _sound.Clip && _sound.BackendAssignments[0] == native, "FMOD selection retains separate Unity and FMOD assignments");
        yield return Ownership("FMOD");
        yield return PoolOwnership("FMOD");
        yield return NativePoolOwnership(id);
        Check(_service.SwitchBackend(AudioBackends.UnityId).Accepted, "Switch back to Unity retains assignments and uses its explicit listener"); yield return Ready();
        Check(_service.BankCount == 0 && native.Event.Guid.Equals(id) && _sound.Clip, "FMOD cleanup releases owned banks without deleting event or clip assignments");
#endif
        _sound.Mode = AUDIO_PLAYBACK_MODE.LOOP_2D;
        Check(_service.TryPlay(_sound, new AudioPlayRequest { Owner = _owner }, out var stopHandle).Accepted, "Shutdown loop starts");
        BrickHost.Current.SetEnabled(AudioBrick.PackageId, false); Check(!_service.IsActive(stopHandle) && _service.ActiveCount == 0 && _service.State == FORGE_AUDIO_STATE.STOPPED && AudioService.Current == null, "God disable releases voices, withdraws Audio capability and invalidates handles");
        yield return null; Check(_bootstrap.transform.childCount == 0, "Bootstrap runtime child is destroyed on shutdown");
        BrickHost.Current.SetEnabled(AudioBrick.PackageId, true); var restarted = AudioService.Current;
        Check(restarted != null && restarted != _service && _bootstrap.transform.childCount == 1, "God re-enable reacquires one fresh bootstrap-owned Audio service and runtime host");
        BrickHost.Current.SetEnabled(AudioBrick.PackageId, false); yield return null;
        Check(_bootstrap.transform.childCount == 0 && AudioService.Current == null, "Second God disable releases only the reacquired Audio resources");
    }
    private IEnumerator Ready() { while (_service.State == FORGE_AUDIO_STATE.INITIALISING) yield return null; Check(_service.State == FORGE_AUDIO_STATE.READY, "Selected backend reaches readiness: " + _service.LastError); }
    private IEnumerator Ownership(string backend)
    {
        _sound.Mode = AUDIO_PLAYBACK_MODE.ONE_SHOT_2D;
        int completions = 0; AUDIO_COMPLETION_REASON reason = default;
        Check(_service.TryPlay(_sound, new AudioPlayRequest { Owner = _owner, Completed = (_, why) => { completions++; reason = why; } }, out var handle).Accepted, backend + " owned one-shot starts");
        Check(_service.TryPause(handle, true).Accepted, backend + " pause accepted"); yield return new WaitForSecondsRealtime(.2f);
        Check(_service.IsActive(handle) && completions == 0, backend + " paused one-shot is not completed");
        Check(_service.TrySetVolume(handle, .35f).Accepted && _service.TryPause(handle, false).Accepted, backend + " local gain and resume accepted");
        float deadline = Time.realtimeSinceStartup + 5; while (_service.IsActive(handle) && Time.realtimeSinceStartup < deadline) yield return null;
        Check(completions == 1 && reason == AUDIO_COMPLETION_REASON.NATURAL && !_service.IsActive(handle), backend + " natural completion fires once and invalidates its handle");
        Check(!_service.TryStop(handle).Accepted, backend + " stale stop is rejected");
        _sound.Mode = AUDIO_PLAYBACK_MODE.LOOP_2D; _sound.Category = FORGE_AUDIO_CATEGORY.MUSIC;
#if GEURTS_AUDIO_FMOD_VALIDATION
        var assignment = _sound.BackendAssignments.Length > 0 ? _sound.BackendAssignments[0] as SoundDefinition : null;
        if (backend == "FMOD")
        {
            // The synthetic fixture has a separate authored loop; changing mode cannot turn a one-shot event into a loop.
            Require(RuntimeManager.StudioSystem.getEvent("event:/Geurts/Music/ValidationMusicA", out var loop)); Require(loop.getID(out var loopId)); assignment.Event = new EventReference { Guid = loopId }; assignment.Mode = AUDIO_PLAYBACK_MODE.LOOP_2D; _sound.Category = FORGE_AUDIO_CATEGORY.MUSIC; assignment.Category = _sound.Category;
        }
#endif
        Check(_service.TryPlay(_sound, new AudioPlayRequest { Owner = _owner }, out var owned).Accepted, backend + " explicitly authored loop starts");
        _service.Preferences.SetVolume(FORGE_AUDIO_CATEGORY.MUSIC, .31f);
        Check(_service.ReadCategoryVolume(FORGE_AUDIO_CATEGORY.MUSIC, out float volume).Accepted && Math.Abs(volume - .31f) < .0001f, backend + " category gain reads back actual owned control");
        if (backend == "Unity")
        {
            var source = _bootstrap.GetComponentInChildren<AudioSource>();
            Check(Math.Abs(source.volume - _service.Preferences.GetVolume(FORGE_AUDIO_CATEGORY.MASTER) * .31f) < .0001f, "Unity category and master controls reach the actual owned AudioSource");
        }
        _service.Preferences.SetMuted(FORGE_AUDIO_CATEGORY.MUSIC, true); Check(_service.ReadCategoryVolume(FORGE_AUDIO_CATEGORY.MUSIC, out volume).Accepted && volume == 0, backend + " mute retains chosen volume while output control is zero");
        if (backend == "Unity") Check(_bootstrap.GetComponentInChildren<AudioSource>().volume == 0, "Unity mute silences the actual owned AudioSource");
        _service.Preferences.SetMuted(FORGE_AUDIO_CATEGORY.MUSIC, false); Check(_service.Preferences.GetVolume(FORGE_AUDIO_CATEGORY.MUSIC) == .31f, backend + " unmute restores chosen volume");
        Check(_service.TryStop(owned, true).Accepted && !_service.IsActive(owned), backend + " immediate stop releases only owned voice");
        Check(_service.TryPlay(_sound, new AudioPlayRequest { Owner = _owner }, out owned).Accepted, backend + " replacement voice starts");
        _service.ReleaseOwner(_owner); Check(!_service.IsActive(owned), backend + " owner release cleans its voice");
        var scene = SceneManager.CreateScene("SCN_Audio_OwnerContent"); var sceneOwner = new GameObject("AUD_Audio_ContentOwner"); SceneManager.MoveGameObjectToScene(sceneOwner, scene);
        Check(_service.TryPlay(_sound, new AudioPlayRequest { Owner = sceneOwner }, out var sceneVoice).Accepted, backend + " scene-owned voice starts");
        yield return SceneManager.UnloadSceneAsync(scene); Check(!_service.IsActive(sceneVoice), backend + " scene unload releases scene-owned voice");
        _sound.Mode = AUDIO_PLAYBACK_MODE.ONE_SHOT_2D; _sound.Category = FORGE_AUDIO_CATEGORY.INTERFACE;
#if GEURTS_AUDIO_FMOD_VALIDATION
        if (backend == "FMOD") { Require(RuntimeManager.StudioSystem.getEvent("event:/Geurts/Interface/ValidationTone", out var tone)); Require(tone.getID(out var toneId)); assignment.Event = new EventReference { Guid = toneId }; assignment.Mode = _sound.Mode; assignment.Category = _sound.Category = FORGE_AUDIO_CATEGORY.INTERFACE; }
#endif
    }
    private IEnumerator UnityControllers()
    {
        var first = Asset<AudioSoundDefinition>(); first.Id = "unity_music_first"; first.Clip = _sound.Clip; first.Category = FORGE_AUDIO_CATEGORY.MUSIC; first.Mode = AUDIO_PLAYBACK_MODE.LOOP_2D;
        var second = Asset<AudioSoundDefinition>(); second.Id = "unity_music_second"; second.Clip = _sound.Clip; second.Category = first.Category; second.Mode = first.Mode;
        var task = _service.Music.PlayCue(first); while (!task.IsCompleted) yield return null; Check(task.GetAwaiter().GetResult().Accepted, "Unity music prepares and starts a clip cue");
        yield return new WaitForSecondsRealtime(1.7f);
        task = _service.Music.PlayCue(second); while (!task.IsCompleted) yield return null; Check(task.GetAwaiter().GetResult().Accepted && _service.ActiveCount <= 2, "Unity music replacement owns at most two voices");
        yield return new WaitForSecondsRealtime(1.7f); Check(_service.Music.CurrentCue == second && _service.ActiveCount == 1, "Unity music returns its outgoing voice");
        Check(_service.Music.SetIntensity("intensity", .5f).Status == FORGE_AUDIO_STATUS.INVALID_PARAMETER, "Unity music rejects FMOD intensity instead of inventing a mixer parameter");
        _service.Music.Stop(); yield return new WaitForSecondsRealtime(1.7f);
        first.Category = FORGE_AUDIO_CATEGORY.AMBIENCE; task = _service.Ambience.Play(first); while (!task.IsCompleted) yield return null; Check(task.GetAwaiter().GetResult().Accepted, "Unity ambience prepares a clip bed");
        yield return new WaitForSecondsRealtime(1.2f); _service.Ambience.Stop(); yield return new WaitForSecondsRealtime(1.2f);
        first.Mode = AUDIO_PLAYBACK_MODE.ONE_SHOT_2D; first.Category = FORGE_AUDIO_CATEGORY.DIALOGUE; var order = new List<string>();
        task = _service.Dialogue.Enqueue(new DialogueLine { Sound = first, Owner = _owner, SubtitleKey = "first", Started = order.Add }); while (!task.IsCompleted) yield return null; Check(task.GetAwaiter().GetResult().Accepted, "Unity dialogue prepares its first line");
        task = _service.Dialogue.Enqueue(new DialogueLine { Sound = first, Owner = _owner, SubtitleKey = "second", Started = order.Add }); while (!task.IsCompleted) yield return null; Check(task.GetAwaiter().GetResult().Accepted, "Unity dialogue prepares its second line");
        float deadline = Time.realtimeSinceStartup + 5; while ((order.Count < 2 || _service.ActiveCount != 0) && Time.realtimeSinceStartup < deadline) yield return null;
        Check(order.Count == 2 && order[0] == "first" && order[1] == "second" && _service.ActiveCount == 0, "Unity dialogue preserves order and releases both clip voices without a snapshot");
    }
    private T Asset<T>() where T : ScriptableObject { var asset = ScriptableObject.CreateInstance<T>(); _assets.Add(asset); return asset; }
    private IEnumerator PoolOwnership(string backend)
    {
        Check(BrickHost.Current.TryGet<IForgeObjectPooling>(out var poolFacade), backend + " optional Object Pooling provider is present"); var pool = (ObjectPoolingService)poolFacade;
        _poolDefinition.Prefab.GetComponent<AudioPoolCompletion>().Sound = _sound;
        var spawn = new ForgePoolSpawnRequest(gameObject.scene, Vector3.zero, Quaternion.identity);
        Check(pool.TrySpawn(_poolDefinition, spawn, out var lease).Success, backend + " shared Audio completion starts after successful pool activation");
        Check(pool.TryGetInstance(lease, out var instance).Success, backend + " active pooled generation resolves"); var completion = instance.GetComponent<AudioPoolCompletion>();
        Check(completion.SetPaused(lease, true), backend + " pooled selected-backend voice pauses"); yield return new WaitForSecondsRealtime(.3f);
        Check(pool.TryGetInstance(lease, out _).Success && completion.GetCompletion(lease) == FORGE_POOL_COMPLETION_STATE.PAUSED, backend + " pause prevents automatic pool completion");
        Check(completion.SetPaused(lease, false), backend + " pooled voice resumes");
        float deadline = Time.realtimeSinceStartup + 5; while (pool.TryGetInstance(lease, out _).Success && Time.realtimeSinceStartup < deadline) yield return null;
        Check(!pool.TryGetInstance(lease, out _).Success, backend + " natural selected-backend completion returns the lease");
        for (int i = 0; i < 20; i++) { yield return null; Check(pool.TrySpawn(_poolDefinition, spawn, out lease).Success, backend + " pooled reuse " + i); Check(pool.TryReturn(lease).Success, backend + " explicit pooled return " + i); }
        yield return null;
        Check(_service.ActiveCount == 0, backend + " repeated pooled returns leave no owned voices");
    }
#if GEURTS_AUDIO_FMOD_VALIDATION
    private IEnumerator NativePoolOwnership(FMOD.GUID toneId)
    {
        var prefab = _fmodPoolDefinition.Prefab.GetComponent<Geurts.GameForge.ObjectPooling.FMOD.ObjectPoolFmodCompletion>();
        typeof(Geurts.GameForge.ObjectPooling.FMOD.ObjectPoolFmodCompletion).GetField("_event", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(prefab, new EventReference { Guid = toneId });
        Check(BrickHost.Current.TryGet<IForgeObjectPooling>(out var facade) && _service.FmodObjectPoolingEnabled, "Legacy FMOD pooling is explicitly enabled with an optional pool provider");
        var pool = (ObjectPoolingService)facade; var request = new ForgePoolSpawnRequest(gameObject.scene, Vector3.zero, Quaternion.identity);
        Check(pool.TrySpawn(_fmodPoolDefinition, request, out var lease).Success && pool.TryGetInstance(lease, out _).Success, "Legacy native completion starts through its real pool lease");
        pool.TryGetInstance(lease, out var instance); var adapter = instance.GetComponent<Geurts.GameForge.ObjectPooling.FMOD.ObjectPoolFmodCompletion>();
        Check(adapter.SetPaused(lease, true), "Legacy native pool voice pauses"); yield return new WaitForSecondsRealtime(.3f);
        Check(adapter.GetCompletion(lease) == FORGE_POOL_COMPLETION_STATE.PAUSED && pool.TryGetInstance(lease, out _).Success, "Legacy pause never triggers natural pool return");
        Check(adapter.SetPaused(lease, false), "Legacy pool voice resumes"); float deadline = Time.realtimeSinceStartup + 5;
        while (pool.TryGetInstance(lease, out _).Success && Time.realtimeSinceStartup < deadline) yield return null;
        Check(!pool.TryGetInstance(lease, out _).Success && !adapter.Play(lease), "Legacy natural completion returns and invalidates the old generation");
        for (int i = 0; i < 100; i++) { yield return null; if (!pool.TrySpawn(_fmodPoolDefinition, request, out lease).Success || !pool.TryReturn(lease).Success) throw new InvalidOperationException("Legacy native reuse cycle " + i); }
        yield return null; Require(RuntimeManager.StudioSystem.flushCommands()); Require(RuntimeManager.StudioSystem.getEvent("event:/Geurts/Interface/ValidationTone", out var tone)); Require(tone.getInstanceCount(out int count));
        Check(count == 0, "100 legacy native pool reuse cycles release every owned event instance");
        var externalBanks = ((AudioProjectDefinition)_configuration.BackendConfigurations[0]).StartupGroups[0].Banks; foreach (string bank in externalBanks) RuntimeManager.LoadBank(bank, true);
        Require(RuntimeManager.StudioSystem.getEvent("event:/Geurts/Music/ValidationMusicA", out var loop)); Require(loop.createInstance(out var unrelated)); Require(unrelated.start());
        Check(pool.TrySpawn(_fmodPoolDefinition, request, out lease).Success, "Legacy pool owns an active voice before backend replacement"); pool.TryGetInstance(lease, out instance); adapter = instance.GetComponent<Geurts.GameForge.ObjectPooling.FMOD.ObjectPoolFmodCompletion>();
        Check(adapter.SetPaused(lease, true), "Legacy pool active voice pauses before backend replacement");
        Check(_service.SwitchBackend(AudioBackends.UnityId).Accepted, "Backend replacement releases registered legacy native playback before Unity starts"); yield return Ready();
        Require(RuntimeManager.StudioSystem.flushCommands()); Require(tone.getInstanceCount(out count)); Check(count == 0 && !adapter.Play(lease), "Legacy native playback cannot restart under selected Unity backend");
        Require(unrelated.getPlaybackState(out var state)); Check(state != FMOD.Studio.PLAYBACK_STATE.STOPPED, "Backend replacement preserves another owner's FMOD playback");
        Require(unrelated.stop(FMOD.Studio.STOP_MODE.IMMEDIATE)); Require(unrelated.release()); foreach (string bank in externalBanks) RuntimeManager.UnloadBank(bank); pool.TryReturn(lease); yield return null;
    }
#endif
    private void Check(bool condition, string label) { if (!condition) throw new InvalidOperationException(label); _checks.Add(label); }
#if GEURTS_AUDIO_FMOD_VALIDATION
    private static void Require(FMOD.RESULT result) { if (result != FMOD.RESULT.OK) throw new InvalidOperationException("FMOD: " + result); }
#endif
    [Serializable] private sealed class Report { public string unity, backend, failure; public string[] checks; }
}
