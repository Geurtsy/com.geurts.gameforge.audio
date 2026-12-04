// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.God;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.Audio
{
    /// <summary>Shared main-thread playback ownership with exactly one selected backend.</summary>
    public sealed class AudioService : IForgeAudioPlayback, IDisposable
    {
        /// <summary>Tracks one managed voice, its lifetime owner and generation for stale-handle rejection.</summary>
        private sealed class Slot
        {
            public uint Generation;
            public bool Active, Paused;
            public IAudioVoice Voice;
            public AudioSoundDefinition Sound;
            public UnityEngine.Object Owner;
            public SceneHandle Scene;
            public bool Persistent;
            public Action<AudioHandle, AUDIO_COMPLETION_REASON> Completed;
            public AUDIO_COMPLETION_REASON Reason;
            public float EmitterGain, RequestGain, Envelope = 1;
        }
        private static long _nextGeneration;
        private readonly long _generation = Interlocked.Increment(ref _nextGeneration);
        private readonly int _thread = Environment.CurrentManagedThreadId;
        private const int MaximumManagedVoices = 256;
        private const int SlotsPerWord = 32;
        private readonly Slot[] _slots = new Slot[MaximumManagedVoices];
        private readonly uint[] _activeVoiceWords = new uint[MaximumManagedVoices / SlotsPerWord];
        private readonly int[] _pauseCounts = new int[6];
        private readonly Dictionary<AudioSoundDefinition, SnapshotEntry> _snapshots = new Dictionary<AudioSoundDefinition, SnapshotEntry>();
        private readonly Dictionary<object, Action> _externalPlayback = new Dictionary<object, Action>();
        /// <summary>Explicit project setup for optional FMOD pooling; defaults to disabled.</summary>
        public bool FmodObjectPoolingEnabled { get; }
        private readonly Dictionary<string, AudioSoundDefinition> _empty = new Dictionary<string, AudioSoundDefinition>(StringComparer.Ordinal);
        private Dictionary<string, AudioSoundDefinition> _library;
        private IAudioBackend _backend;
        public string BackendId => _backend?.Id ?? _project?.BackendId ?? string.Empty;
        internal IAudioBackend Backend => _backend;
        private AudioBootstrapBinding _binding;
        private Component _activeListener;
        private AudioProjectConfiguration _project;
        private CancellationTokenSource _preparation;
        private AudioDriver _driver;
        private double _nextMaintenance;
        private bool _disposed, _cleanupFailed;
        private bool _focused = true;
        private float _focusGain = 1;
        public AudioPreferences Preferences { get; }
        public MusicController Music { get; private set; }
        public AudioLayerController Ambience { get; private set; }
        public DialogueController Dialogue { get; private set; }
        public static AudioService Current
        {
            get { return BrickHost.Current != null && BrickHost.Current.TryGet<IForgeAudioPlayback>(out var provider) ? provider as AudioService : null; }
        }
        public FORGE_AUDIO_STATE State { get; private set; } = FORGE_AUDIO_STATE.UNCONFIGURED;
        public string LastError { get; private set; } = string.Empty;
        public int ActiveCount { get; private set; }
        public int BankCount => _backend?.BankCount ?? 0;
        public AudioProjectConfiguration Project => _project;
        public long BindingRevision { get; private set; }
        public event Action<FORGE_AUDIO_STATE> StateChanged;
        internal bool SettingsControlled { get; private set; }

        /// <summary>Initializes bounded voice storage and scoped Audio preferences before a backend is bound.</summary>
        /// <param name="defaultPayload">The saved Audio defaults and optional FMOD pooling setting.</param>
        internal AudioService(string defaultPayload = "{}")
        {
            var pooling = Newtonsoft.Json.Linq.JObject.Parse(defaultPayload)["fmodObjectPoolingEnabled"];
            if (pooling != null && pooling.Type != Newtonsoft.Json.Linq.JTokenType.Boolean)
                throw new ArgumentException("FMOD Object Pooling setup must be a boolean.", nameof(defaultPayload));
            FmodObjectPoolingEnabled = pooling != null && (bool)pooling;
            for (int i = 0; i < _slots.Length; i++) _slots[i] = new Slot();
            _library = _empty;
            Preferences = new AudioPreferences(new BrickSettingsStore(Path.Combine(Application.persistentDataPath, "GeurtsGameForge")), defaultPayload,
                () => Application.isPlaying && !_disposed && State != FORGE_AUDIO_STATE.SERVER_SUPPRESSED, () => Time.realtimeSinceStartupAsDouble);
            Preferences.Changed += _ => ApplyMix();
#if UNITY_SERVER
            State = FORGE_AUDIO_STATE.SERVER_SUPPRESSED;
#endif
        }

        /// <summary>Subscribes the runtime service to scene teardown and offers registered bootstrap bindings.</summary>
        internal void Activate()
        {
            CheckThread();
            if (!Application.isPlaying || State == FORGE_AUDIO_STATE.SERVER_SUPPRESSED) return;
            SceneManager.sceneUnloaded += SceneUnloaded;
            AudioBootstrapBinding.BindRegistered(this);
        }

        /// <summary>Rejects audio ownership operations outside the service's Unity main thread.</summary>
        internal void CheckThread() { if (Environment.CurrentManagedThreadId != _thread) throw new InvalidOperationException("Audio operations require the Unity main thread."); }
        /// <summary>Publishes a service transition and isolates exceptions from its observers.</summary>
        /// <param name="state">The new Audio service state.</param>
        private void SetState(FORGE_AUDIO_STATE state) { if (State == state) return; State = state; try { StateChanged?.Invoke(state); } catch (Exception error) { LogFailure("State observer", error); } }
        /// <summary>Creates a structured result without performing native playback work.</summary>
        /// <param name="status">The outcome of the Audio operation.</param>
        /// <param name="message">An optional explanation of the result.</param>
        /// <returns>The result returned to the caller.</returns>
        private ForgeAudioResult Result(FORGE_AUDIO_STATUS status, string message = null) => new ForgeAudioResult(status, message);

        /// <summary>Binds an explicit bootstrap owner. Duplicate owners cannot replace active audio.</summary>
        /// <param name="owner">Caller-supplied AudioBootstrapBinding input selecting the owner for this operation.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public ForgeAudioResult Bind(AudioBootstrapBinding owner)
        {
            CheckThread();
            if (_disposed || State == FORGE_AUDIO_STATE.SERVER_SUPPRESSED) return Result(FORGE_AUDIO_STATUS.AUDIO_UNAVAILABLE);
            if (!Application.isPlaying) return Result(FORGE_AUDIO_STATUS.AUDIO_NOT_READY, "Audio binding requires Play Mode.");
            if (_cleanupFailed) return Result(FORGE_AUDIO_STATUS.NATIVE_FAILURE, "Previous backend cleanup failed. Restart Audio after resolving the reported native error before acquiring new playback.");
            if (!owner || !owner.Project) return Result(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, "Assign an Audio Project Definition.");
            string ownership = AudioSourceRules.BindingOwnership(owner.gameObject);
            if (ownership != null) return Result(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, ownership);
            if (_binding) return _binding == owner ? Result(FORGE_AUDIO_STATUS.ACCEPTED) : Result(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, "Audio is already bound by " + _binding.name + "; rejected " + owner.name + ".");
            IAudioBackend backend;
            try { backend = AudioBackends.Create(owner.Project.BackendId); }
            catch (Exception error) { LastError = error.Message; SetState(FORGE_AUDIO_STATE.FAILED); return Result(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, LastError); }
            string validation = backend.Validate(owner.Project, backend.ResolveListener(owner.Listener, owner.BackendListeners));
            if (validation != null) { backend.Dispose(); LastError = validation; SetState(FORGE_AUDIO_STATE.FAILED); return Result(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, validation); }
            return BeginBinding(owner, backend);
        }

        /// <summary>Acquires the runtime host for an accepted bootstrap owner and begins backend preparation.</summary>
        /// <param name="owner">The retained bootstrap binding.</param>
        /// <param name="backend">The backend already validated for the requested binding.</param>
        /// <returns>The synchronous result of starting the binding.</returns>
        private ForgeAudioResult BeginBinding(AudioBootstrapBinding owner, IAudioBackend backend)
        {
            GameObject host = null;
            try
            {
            _binding = owner; _project = owner.Project; _backend = backend; _activeListener = backend.ResolveListener(owner.Listener, owner.BackendListeners); BindingRevision++; LastError = string.Empty;
            _project.Library.TryBuild(out _library, out _);
            host = ForgeBootstrap.CreateRuntimeHost("CTRL_Audio_Runtime"); host.hideFlags = HideFlags.DontSave;
            host.transform.SetParent(owner.transform, false);
            _driver = host.AddComponent<AudioDriver>(); _driver.Service = this;
            Music = new MusicController(this, _driver);
            Ambience = new AudioLayerController(this, _driver, FORGE_AUDIO_CATEGORY.AMBIENCE, 1f);
            Dialogue = new DialogueController(this);
            _preparation = new CancellationTokenSource();
            SetState(FORGE_AUDIO_STATE.INITIALISING); _ = Prepare(_preparation.Token);
            return Result(FORGE_AUDIO_STATUS.ACCEPTED);
            }
            catch (Exception error)
            {
                // If adding the driver failed, the host is not yet tracked by ReleaseContent.
                if (host && !_driver) UnityEngine.Object.Destroy(host);
                ReleaseContent(); LastError = error.Message; SetState(FORGE_AUDIO_STATE.FAILED); LogFailure("Audio binding", error);
                return Result(FORGE_AUDIO_STATUS.NATIVE_FAILURE, error.Message);
            }
        }

        /// <summary>Initializes the selected backend, applies the mix and reports readiness or a preparation failure.</summary>
        /// <param name="token">The lifetime token for this binding attempt.</param>
        /// <returns>The task that completes when preparation or cleanup finishes.</returns>
        private async Task Prepare(CancellationToken token)
        {
            try
            {
                await _backend.Initialize(_project, _backend.ResolveListener(_binding.Listener, _binding.BackendListeners), _driver.transform, token);
                token.ThrowIfCancellationRequested(); ApplyMix(); SetState(FORGE_AUDIO_STATE.READY);
                AudioEmitter.ServiceReady(this); AudioAmbienceZone.RefreshDesired();
            }
            catch (OperationCanceledException) { }
            catch (Exception error)
            {
                if (token.IsCancellationRequested) return;
                LastError = error.Message; ReleaseContent(); SetState(FORGE_AUDIO_STATE.FAILED); LogFailure("Backend preparation", error);
            }
        }

        /// <summary>Validates the new backend before stopping the old one. Selection is runtime-only; assignments and asset selection remain unchanged.</summary>
        /// <param name="id">Stable identity selecting the requested owner, definition or authored route; existing saved identities are retained.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public ForgeAudioResult SwitchBackend(string id)
        {
            CheckThread();
            if (!_binding || State != FORGE_AUDIO_STATE.READY) return Result(FORGE_AUDIO_STATUS.AUDIO_NOT_READY);
            string ownership = AudioSourceRules.BindingOwnership(_binding.gameObject);
            if (ownership != null) return Result(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, ownership);
            if (id == BackendId) return Result(FORGE_AUDIO_STATUS.ACCEPTED);
            IAudioBackend candidate;
            try { candidate = AudioBackends.Create(id); }
            catch (Exception error) { return Result(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, error.Message); }
            string validation = candidate.Validate(_project, candidate.ResolveListener(_binding.Listener, _binding.BackendListeners));
            if (validation != null) { candidate.Dispose(); return Result(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, validation); }
            var binding = _binding; ReleaseContent();
            if (_cleanupFailed) { candidate.Dispose(); SetState(FORGE_AUDIO_STATE.FAILED); return Result(FORGE_AUDIO_STATUS.NATIVE_FAILURE, LastError); }
            return BeginBinding(binding, candidate);
        }

        /// <summary>Prepares the selected backend assignment without starting playback. Dispose the returned interest.</summary>
        /// <param name="sound">Caller-supplied AudioSoundDefinition input selecting the sound for this operation.</param>
        /// <param name="cancellation">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public Task<IDisposable> PrepareSoundAsync(AudioSoundDefinition sound, CancellationToken cancellation = default)
        {
            CheckThread(); if (_disposed || _backend == null || State != FORGE_AUDIO_STATE.READY) throw new InvalidOperationException("Audio is not ready.");
            return _backend.PrepareSound(sound, cancellation);
        }

        /// <summary>Submits a shared one-shot; accepted instances are service-owned until completion.</summary>
        /// <param name="request">Explicit selected inputs and arguments for this operation; no implicit project-wide scope is added.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public ForgeAudioResult PlayOneShot(ForgeAudioRequest request)
        {
            CheckThread();
            if (_disposed) return new ForgeAudioResult(FORGE_AUDIO_STATUS.AUDIO_UNAVAILABLE, "Audio has stopped.", request.CorrelationId);
            if (request.SoundId == null || !_library.TryGetValue(request.SoundId, out var sound)) return new ForgeAudioResult(FORGE_AUDIO_STATUS.SOUND_NOT_FOUND, "Unknown sound ID.", request.CorrelationId);
            if (sound.Loop) return new ForgeAudioResult(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, "Controlled loops require an explicit owner.", request.CorrelationId);
            var result = TryPlay(sound, new AudioPlayRequest { Owner = _driver, Persistent = true, OwnerLimit = 256, HasPosition = request.HasPosition, Position = request.Position }, out _);
            return new ForgeAudioResult(result.Status, result.Explanation, request.CorrelationId);
        }

        /// <summary>Validates and starts without loading banks. Every partial failure releases its own native instance.</summary>
        /// <param name="sound">Caller-supplied AudioSoundDefinition input selecting the sound for this operation.</param>
        /// <param name="request">Explicit selected inputs and arguments for this operation; no implicit project-wide scope is added.</param>
        /// <param name="handle">Caller-supplied AudioHandle input selecting the handle for this operation.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public ForgeAudioResult TryPlay(AudioSoundDefinition sound, AudioPlayRequest request, out AudioHandle handle)
        {
            CheckThread();
            handle = default;
            if (_disposed || State == FORGE_AUDIO_STATE.SERVER_SUPPRESSED) return Result(FORGE_AUDIO_STATUS.AUDIO_UNAVAILABLE);
            if (State != FORGE_AUDIO_STATE.READY) return Result(FORGE_AUDIO_STATUS.AUDIO_NOT_READY);
            if (!sound || sound.ValidateShared() != null || request == null || !request.Owner) return Result(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, "A valid sound and living owner are required.");
            if (!AudioValidation.Gain(request.Gain) || !AudioValidation.Gain(request.EmitterGain) || !AudioValidation.Finite(request.Position) || request.OwnerLimit < 1 || request.OwnerLimit > 256) return Result(FORGE_AUDIO_STATUS.INVALID_PARAMETER);
            if (sound.Spatial && !ListenerReady()) return Result(FORGE_AUDIO_STATUS.LISTENER_UNAVAILABLE);
            if (sound.Spatial && !request.HasPosition && !request.Attachment) return Result(FORGE_AUDIO_STATUS.INVALID_PARAMETER, "Spatial playback needs a position or attachment.");
            int free = 0, definitionCount = 0, ownerCount = 0;
            int capacity = Math.Min(_slots.Length, _project.ManagedCapacity);
            int definitionLimit = sound.ConcurrentLimit, ownerLimit = request.OwnerLimit;
            var owner = request.Owner;
            for (int i = NextActiveVoice(0); i < capacity; i = NextActiveVoice(i + 1))
            {
                var slot = _slots[i];
                if (i == free) free++;
                // A reached limit is conclusive even if an earlier slot was free.
                if ((slot.Sound == sound && ++definitionCount == definitionLimit) ||
                    (slot.Owner == owner && ++ownerCount == ownerLimit))
                    return Result(FORGE_AUDIO_STATUS.VOICE_LIMIT_REACHED);
            }
            if (free >= capacity) return Result(FORGE_AUDIO_STATUS.VOICE_LIMIT_REACHED);
            IAudioVoice voice = null;
            try
            {
                var result = _backend.Play(sound, request, sound.Gain * request.Gain * request.EmitterGain * request.Envelope * _focusGain,
                    _pauseCounts[(int)sound.Category] > 0, out voice);
                if (!result.Accepted) { voice?.Dispose(); return result; }
                if (voice == null) return Result(FORGE_AUDIO_STATUS.NATIVE_FAILURE, "Backend accepted playback without an owned voice.");
                var component = request.Owner as Component;
                var gameObject = request.Owner as GameObject;
                var scene = component ? component.gameObject.scene.handle : gameObject ? gameObject.scene.handle : SceneHandle.None;
                var slot = _slots[free]; if (++slot.Generation == 0) slot.Generation++;
                slot.Voice = voice; slot.Sound = sound; slot.Owner = request.Owner;
                slot.Persistent = request.Persistent; slot.Completed = request.Completed; slot.Paused = false;
                slot.Reason = AUDIO_COMPLETION_REASON.NATURAL; slot.EmitterGain = request.EmitterGain; slot.RequestGain = request.Gain; slot.Envelope = request.Envelope;
                slot.Scene = scene;
                SetSlotActive(free, true);
                handle = new AudioHandle(_generation, free, slot.Generation);
                return result;
            }
            catch (Exception error) { voice?.Dispose(); LogFailure("Playback", error); return Result(FORGE_AUDIO_STATUS.NATIVE_FAILURE, error.Message); }
        }

        /// <summary>Resolves an active voice slot only when both handle generations still match.</summary>
        /// <param name="handle">The managed handle to verify.</param>
        /// <param name="slot">Receives the active voice slot on success.</param>
        /// <returns>Whether the handle still identifies a live voice.</returns>
        private bool TrySlot(AudioHandle handle, out Slot slot)
        {
            CheckThread(); slot = null;
            if (_disposed || handle.ServiceGeneration != _generation || handle.Slot < 0 || handle.Slot >= _slots.Length) return false;
            var candidate = _slots[handle.Slot];
            if (!candidate.Active || candidate.Generation != handle.SlotGeneration) return false;
            slot = candidate; return true;
        }
        /// <summary>Checks the complete managed handle identity; stale or released handles are inactive.</summary>
        /// <param name="handle">Caller-supplied AudioHandle input selecting the handle for this operation.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public bool IsActive(AudioHandle handle) => TrySlot(handle, out _);
        /// <summary>Requests stop for a generation-valid handle; already completed or reused handles return a structured rejection.</summary>
        /// <param name="handle">Caller-supplied AudioHandle input selecting the handle for this operation.</param>
        /// <param name="immediate">Caller-supplied bool input selecting the immediate for this operation.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public ForgeAudioResult TryStop(AudioHandle handle, bool immediate = false)
        {
            if (!TrySlot(handle, out var slot)) return Result(FORGE_AUDIO_STATUS.STALE_HANDLE);
            slot.Reason = AUDIO_COMPLETION_REASON.REQUESTED_STOP;
            if (immediate) { Complete(handle.Slot, slot.Reason); return Result(FORGE_AUDIO_STATUS.ACCEPTED); }
            return slot.Voice.Stop(false);
        }
        /// <summary>Changes one instance's pause intent without overriding other pause owners or listener loss.</summary>
        /// <param name="handle">Caller-supplied AudioHandle input selecting the handle for this operation.</param>
        /// <param name="paused">Caller-supplied bool input selecting the paused for this operation.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public ForgeAudioResult TryPause(AudioHandle handle, bool paused)
        {
            if (!TrySlot(handle, out var slot)) return Result(FORGE_AUDIO_STATUS.STALE_HANDLE);
            slot.Paused = paused;
            return slot.Voice.Pause(paused || _pauseCounts[(int)slot.Sound.Category] > 0 || (slot.Sound.Spatial && !ListenerReady()));
        }
        /// <summary>Changes the request gain factor while preserving definition, emitter and transition-envelope factors.</summary>
        /// <param name="handle">Caller-supplied AudioHandle input selecting the handle for this operation.</param>
        /// <param name="multiplier">Caller-supplied float input selecting the multiplier for this operation.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public ForgeAudioResult TrySetVolume(AudioHandle handle, float multiplier)
        {
            if (!TrySlot(handle, out var slot)) return Result(FORGE_AUDIO_STATUS.STALE_HANDLE);
            if (!AudioValidation.Gain(multiplier)) return Result(FORGE_AUDIO_STATUS.INVALID_PARAMETER);
            slot.RequestGain = multiplier;
            return slot.Voice.SetGain(slot.Sound.Gain * slot.EmitterGain * slot.RequestGain * slot.Envelope * _focusGain);
        }
        /// <summary>Writes the owned voice's temporary gain envelope and refreshes its backend gain.</summary>
        /// <param name="handle">The voice whose gain envelope will change.</param>
        /// <param name="envelope">The normalized transition gain.</param>
        internal void SetEnvelope(AudioHandle handle, float envelope)
        { if (TrySlot(handle, out var slot)) { slot.Envelope = Mathf.Clamp01(envelope); slot.Voice.SetGain(slot.Sound.Gain * slot.EmitterGain * slot.RequestGain * slot.Envelope * _focusGain); } }
        /// <summary>Validates an exact authored local numeric value or label before updating the owned instance.</summary>
        /// <param name="handle">Caller-supplied AudioHandle input selecting the handle for this operation.</param>
        /// <param name="name">Caller-supplied string input selecting the name for this operation.</param>
        /// <param name="value">The float value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public ForgeAudioResult TrySetParameter(AudioHandle handle, string name, float value)
        {
            if (!TrySlot(handle, out var slot)) return Result(FORGE_AUDIO_STATUS.STALE_HANDLE);
            return slot.Voice.SetParameter(new AudioParameterValue { Name = name, Value = value });
        }
        /// <summary>Applies an exact backend-specific label, or reports an unsupported operation.</summary>
        /// <param name="handle">Caller-supplied AudioHandle input selecting the handle for this operation.</param>
        /// <param name="name">Caller-supplied string input selecting the name for this operation.</param>
        /// <param name="label">Caller-supplied string input selecting the label for this operation.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public ForgeAudioResult TrySetParameter(AudioHandle handle, string name, string label)
        {
            if (!TrySlot(handle, out var slot)) return Result(FORGE_AUDIO_STATUS.STALE_HANDLE);
            return slot.Voice.SetParameter(new AudioParameterValue { Name = name, Label = label, Kind = AUDIO_PARAMETER_VALUE_KIND.LABEL });
        }
        /// <summary>Applies a backend-specific global numeric parameter.</summary>
        /// <param name="name">Caller-supplied string input selecting the name for this operation.</param>
        /// <param name="value">The float value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public ForgeAudioResult TrySetGlobalParameter(string name, float value)
        { CheckThread(); return State != FORGE_AUDIO_STATE.READY ? Result(FORGE_AUDIO_STATUS.AUDIO_NOT_READY) : _backend.SetGlobalParameter(new AudioParameterValue { Name = name, Value = value }); }
        /// <summary>Applies a backend-specific global labeled parameter.</summary>
        /// <param name="name">Caller-supplied string input selecting the name for this operation.</param>
        /// <param name="label">Caller-supplied string input selecting the label for this operation.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public ForgeAudioResult TrySetGlobalParameter(string name, string label)
        { CheckThread(); return State != FORGE_AUDIO_STATE.READY ? Result(FORGE_AUDIO_STATUS.AUDIO_NOT_READY) : _backend.SetGlobalParameter(new AudioParameterValue { Name = name, Label = label, Kind = AUDIO_PARAMETER_VALUE_KIND.LABEL }); }

        /// <summary>Each owner releases only its category pause interests.</summary>
        /// <param name="categories">Caller-supplied FORGE_AUDIO_CATEGORY[] input selecting the categories for this operation.</param>
        /// <returns>The IDisposable result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public IDisposable AcquirePause(params FORGE_AUDIO_CATEGORY[] categories)
        {
            CheckThread();
            if (_disposed) throw new ObjectDisposedException(nameof(AudioService));
            if (categories == null || categories.Length == 0) categories = new[] { FORGE_AUDIO_CATEGORY.SOUND_EFFECTS, FORGE_AUDIO_CATEGORY.AMBIENCE, FORGE_AUDIO_CATEGORY.DIALOGUE };
            var unique = new HashSet<FORGE_AUDIO_CATEGORY>(categories);
            foreach (var category in unique) if (!AudioValidation.Category(category) || category == FORGE_AUDIO_CATEGORY.MASTER) throw new ArgumentException("Pause content categories explicitly.");
            foreach (var category in unique) _pauseCounts[(int)category]++;
            return new PauseLease(this, unique);
        }
        /// <summary>Holds one reference-counted pause interest for the selected content categories.</summary>
        private sealed class PauseLease : IDisposable
        {
            private AudioService _service; private readonly HashSet<FORGE_AUDIO_CATEGORY> _categories;
            /// <summary>Retains the categories affected by this pause interest.</summary>
            /// <param name="service">The owner of category pause counts.</param>
            /// <param name="categories">The content categories paused for this lease.</param>
            internal PauseLease(AudioService service, HashSet<FORGE_AUDIO_CATEGORY> categories) { this._service = service; this._categories = categories; }
            /// <summary>Releases only this owner's resources; repeated disposal is safe.</summary>
            public void Dispose() { if (_service == null) return; _service.CheckThread(); foreach (var category in _categories) _service._pauseCounts[(int)category]--; _service = null; }
        }
        /// <summary>Checks whether the selected backend has a usable listener for spatial playback.</summary>
        /// <returns>Whether the backend reports its listener ready.</returns>
        private bool ListenerReady() => _backend != null && _backend.ListenerReady;

        /// <summary>Advances frame-driven fades and performs throttled maintenance for owned voices and zones.</summary>
        internal void Tick()
        {
            Preferences.Tick();
            Music?.Tick(Time.unscaledDeltaTime);
            Ambience?.Tick(Time.unscaledDeltaTime);
            Dialogue?.Tick();
            float targetFocus = _project && _project.MuteWhenUnfocused && !_focused ? 0 : 1;
            float newFocus = Mathf.MoveTowards(_focusGain, targetFocus, Time.unscaledDeltaTime / .2f);
            if (newFocus != _focusGain)
            {
                _focusGain = newFocus;
                // Retain the focus envelope during silence so the next voice starts at the current gain.
                if (ActiveCount > 0)
                {
                    for (int i = NextActiveVoice(0); i < _slots.Length; i = NextActiveVoice(i + 1))
                    {
                        var slot = _slots[i];
                        slot.Voice.SetGain(slot.Sound.Gain * slot.EmitterGain * slot.RequestGain * slot.Envelope * _focusGain);
                    }
                }
            }
            if (_disposed) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < _nextMaintenance) return;
            _nextMaintenance = now + .05;
            AudioAmbienceZone.RefreshDesired();
            if (ActiveCount == 0) return;
            bool? unityListenerReady = null;
            for (int i = NextActiveVoice(0); i < _slots.Length; i = NextActiveVoice(i + 1))
            {
                var slot = _slots[i];
                AUDIO_COMPLETION_REASON? completion = null;
                if (!slot.Persistent && (!slot.Owner ||
                    (slot.Owner is Behaviour behaviour && !behaviour.isActiveAndEnabled) ||
                    (slot.Owner is GameObject gameObject && !gameObject.activeInHierarchy)))
                    completion = AUDIO_COMPLETION_REASON.OWNER_RELEASED;
                else if (!slot.Voice.Poll(out bool completed).Accepted) completion = AUDIO_COMPLETION_REASON.NATIVE_FAILURE;
                else if (completed) completion = slot.Reason;

                if (completion.HasValue)
                {
                    Complete(i, completion.Value);
                    // A completion observer can change listener enablement or replace the backend.
                    unityListenerReady = null;
                    continue;
                }

                bool paused = slot.Paused || _pauseCounts[(int)slot.Sound.Category] > 0;
                if (!paused && slot.Sound.Spatial)
                {
                    // The built-in listener observation is shared only within this synchronous pass.
                    // Other backends retain their own per-voice readiness calls.
                    paused = _backend is UnityAudioBackend
                        ? !(unityListenerReady ??= ListenerReady())
                        : !ListenerReady();
                }
                slot.Voice.Pause(paused);
            }
        }

        /// <summary>Records application focus for the next owned gain update.</summary>
        /// <param name="hasFocus">Whether the application has focus.</param>
        internal void Focus(bool hasFocus) { _focused = hasFocus; }
        /// <summary>Checks whether a transform belongs to the configured listener hierarchy.</summary>
        /// <param name="candidate">The transform to match against the active listener.</param>
        /// <returns>Whether the candidate is the listener transform or its descendant.</returns>
        internal bool MatchesListener(Transform candidate) => _activeListener && candidate && (candidate == _activeListener.transform || candidate.IsChildOf(_activeListener.transform));
        /// <summary>Ref-counts a single authored snapshot instance; last release stops only this service's instance.</summary>
        /// <param name="definition">Caller-supplied AudioSoundDefinition input selecting the definition for this operation.</param>
        /// <param name="lease">Caller-supplied IDisposable input selecting the lease for this operation.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public ForgeAudioResult AcquireSnapshot(AudioSoundDefinition definition, out IDisposable lease)
        {
            CheckThread(); lease = null;
            if (State != FORGE_AUDIO_STATE.READY) return Result(FORGE_AUDIO_STATUS.AUDIO_NOT_READY);
            if (!definition || !definition.Loop || definition.Spatial) return Result(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, "A two-dimensional authored snapshot is required.");
            try
            {
                var validation = _backend.ValidateSnapshot(definition); if (!validation.Accepted) return validation;
                if (!_snapshots.TryGetValue(definition, out var entry) || !IsActive(entry.Handle))
                {
                    var result = TryPlay(definition, new AudioPlayRequest { Owner = _driver, OwnerLimit = 256, Persistent = true }, out var handle);
                    if (!result.Accepted) return result;
                    entry = new SnapshotEntry { Handle = handle }; _snapshots[definition] = entry;
                }
                entry.Interests++; lease = new SnapshotLease(this, definition, entry);
                return Result(FORGE_AUDIO_STATUS.ACCEPTED);
            }
            catch (Exception error) { return Result(FORGE_AUDIO_STATUS.NATIVE_FAILURE, error.Message); }
        }
        /// <summary>Tracks one shared snapshot voice and the owners holding interests in it.</summary>
        private sealed class SnapshotEntry { internal AudioHandle Handle; internal int Interests; }
        /// <summary>Owns one interest in a shared snapshot and stops the voice when the last interest ends.</summary>
        private sealed class SnapshotLease : IDisposable
        {
            private AudioService _service; private readonly AudioSoundDefinition _definition; private readonly SnapshotEntry _entry;
            /// <summary>Retains the precise snapshot generation for one lease.</summary>
            /// <param name="service">The Audio service that owns the voice.</param>
            /// <param name="definition">The authored snapshot definition.</param>
            /// <param name="entry">The current shared entry for the snapshot.</param>
            internal SnapshotLease(AudioService service, AudioSoundDefinition definition, SnapshotEntry entry) { this._service = service; this._definition = definition; this._entry = entry; }
            /// <summary>Releases only this owner's resources; repeated disposal is safe.</summary>
            public void Dispose()
            {
                if (_service == null) return; _service.CheckThread();
                if (--_entry.Interests == 0) { _service.TryStop(_entry.Handle); if (_service._snapshots.TryGetValue(_definition, out var current) && ReferenceEquals(current, _entry)) _service._snapshots.Remove(_definition); }
                _service = null;
            }
        }
        /// <summary>Applies Audio-owned preferences to the selected backend when Settings does not control the mix.</summary>
        private void ApplyMix()
        {
            if (_backend == null || SettingsControlled) return;
            for (int i = 0; i < 6; i++)
            {
                var category = (FORGE_AUDIO_CATEGORY)i;
                var result = _backend.SetVolume(category, Preferences.GetMuted(category) ? 0 : Preferences.GetVolume(category));
                if (!result.Accepted) LastError = result.Explanation;
            }
        }
        /// <summary>Changes mix control ownership after observing the currently effective backend values.</summary>
        /// <param name="controlled">Whether the optional Settings provider owns category gain.</param>
        internal void SetSettingsControl(bool controlled)
        {
            CheckThread(); if (SettingsControlled == controlled) return;
            if (_backend != null && State == FORGE_AUDIO_STATE.READY) for (int i = 0; i < 6; i++)
                if (_backend.ReadVolume((FORGE_AUDIO_CATEGORY)i, out float volume).Accepted) Preferences.ObserveExternalGain((FORGE_AUDIO_CATEGORY)i, volume);
            SettingsControlled = controlled; Preferences.SetExternalControl(controlled);
        }
        /// <summary>Reads the selected backend's actual owned category control, excluding temporary voice envelopes.</summary>
        /// <param name="category">Caller-supplied FORGE_AUDIO_CATEGORY input selecting the category for this operation.</param>
        /// <param name="volume">Caller-supplied float input selecting the volume for this operation.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public ForgeAudioResult ReadCategoryVolume(FORGE_AUDIO_CATEGORY category, out float volume)
        {
            CheckThread(); volume = 0;
            if (!AudioValidation.Category(category)) return Result(FORGE_AUDIO_STATUS.INVALID_PARAMETER);
            if (_disposed || _backend == null || State != FORGE_AUDIO_STATE.READY) return Result(FORGE_AUDIO_STATUS.AUDIO_NOT_READY, "Configure the selected Audio backend and wait for readiness before applying sound settings. State: " + State);
            return _backend.ReadVolume(category, out volume);
        }
        /// <summary>Writes and verifies a Settings-owned category gain before updating its observed value.</summary>
        /// <param name="category">The category to update.</param>
        /// <param name="volume">The normalized gain requested by Settings.</param>
        internal void ApplySettingVolume(FORGE_AUDIO_CATEGORY category, float volume)
        {
            CheckThread(); if (!SettingsControlled) throw new InvalidOperationException("The Settings provider is no longer connected.");
            if (!AudioValidation.Finite(volume) || volume < 0 || volume > 1) throw new ArgumentOutOfRangeException(nameof(volume));
            var available = ReadCategoryVolume(category, out _); if (!available.Accepted) throw new InvalidOperationException(available.Explanation);
            var written = _backend.SetVolume(category, volume); if (!written.Accepted) throw new InvalidOperationException(written.Explanation);
            var read = ReadCategoryVolume(category, out float effective);
            if (!read.Accepted || Math.Abs(effective - volume) > .0001f) throw new InvalidOperationException("Backend did not retain the requested category gain: " + read.Explanation);
            Preferences.ObserveExternalGain(category, effective);
        }

        /// <summary>Immediately releases this owner's nonpersistent playback when its lifetime ends.</summary>
        /// <param name="owner">Caller-supplied UnityEngine.Object input selecting the owner for this operation.</param>
        public void ReleaseOwner(UnityEngine.Object owner)
        {
            CheckThread();
            for (int i = NextActiveVoice(0); i < _slots.Length; i = NextActiveVoice(i + 1)) if (_slots[i].Owner == owner && !_slots[i].Persistent) Complete(i, AUDIO_COMPLETION_REASON.OWNER_RELEASED);
        }
        /// <summary>Counts currently active managed instances belonging to this owner on demand.</summary>
        /// <param name="owner">Caller-supplied UnityEngine.Object input selecting the owner for this operation.</param>
        /// <returns>The int result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public int CountOwner(UnityEngine.Object owner)
        {
            CheckThread();
            int count = 0;
            for (int i = NextActiveVoice(0); i < _slots.Length; i = NextActiveVoice(i + 1))
                if (_slots[i].Owner == owner) count++;
            return count;
        }
        /// <summary>Inspects this service's metadata, samples and bank interests without acquiring a bank or starting playback.</summary>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public string DescribeBackend() { CheckThread(); return _backend?.Describe() ?? "Audio is unconfigured; no backend resources acquired."; }
        /// <summary>Requests stop for every active instance owned by the supplied object without affecting other owners.</summary>
        /// <param name="owner">Caller-supplied UnityEngine.Object input selecting the owner for this operation.</param>
        /// <param name="immediate">Caller-supplied bool input selecting the immediate for this operation.</param>
        public void StopOwner(UnityEngine.Object owner, bool immediate = false)
        { CheckThread(); for (int i = NextActiveVoice(0); i < _slots.Length; i = NextActiveVoice(i + 1)) if (_slots[i].Owner == owner) TryStop(new AudioHandle(_generation, i, _slots[i].Generation), immediate); }
        /// <summary>Updates pause intent only for instances belonging to the supplied owner.</summary>
        /// <param name="owner">Caller-supplied UnityEngine.Object input selecting the owner for this operation.</param>
        /// <param name="paused">Caller-supplied bool input selecting the paused for this operation.</param>
        public void PauseOwner(UnityEngine.Object owner, bool paused)
        { CheckThread(); for (int i = NextActiveVoice(0); i < _slots.Length; i = NextActiveVoice(i + 1)) if (_slots[i].Owner == owner) TryPause(new AudioHandle(_generation, i, _slots[i].Generation), paused); }
        /// <summary>Bounded, on-demand diagnostic inventory; no native handles or arbitrary file paths are exposed.</summary>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public string DescribeActive()
        {
            CheckThread(); var text = new StringBuilder();
            for (int i = NextActiveVoice(0); i < _slots.Length; i = NextActiveVoice(i + 1)) { var slot = _slots[i]; text.Append(i).Append(": ").Append(slot.Sound.Id).Append("; owner=").Append(slot.Owner ? slot.Owner.name : "released").Append("; localGain=").Append(slot.Sound.Gain * slot.EmitterGain * slot.RequestGain * slot.Envelope).AppendLine(); }
            return text.Length == 0 ? "No owned active sounds." : text.ToString();
        }
        /// <summary>Completes nonpersistent voices owned by the unloaded scene.</summary>
        /// <param name="scene">The scene that Unity has unloaded.</param>
        private void SceneUnloaded(Scene scene) { for (int i = NextActiveVoice(0); i < _slots.Length; i = NextActiveVoice(i + 1)) if (!_slots[i].Persistent && _slots[i].Scene == scene.handle) Complete(i, AUDIO_COMPLETION_REASON.SCENE_UNLOADED); }
        /// <summary>Resolves the next occupied index from live state, preserving order when callbacks start or stop voices.</summary>
        /// <param name="start">First index that can be visited during this pass.</param>
        /// <returns>The next occupied index, or the slot count when the pass is exhausted.</returns>
        private int NextActiveVoice(int start)
        {
            if (start >= _slots.Length || ActiveCount == 0) return _slots.Length;
            if (_slots[start].Active) return start;

            int word = start / SlotsPerWord;
            int offset = start % SlotsPerWord;
            uint remaining = _activeVoiceWords[word] >> offset;
            while (remaining == 0)
            {
                if (++word == _activeVoiceWords.Length) return _slots.Length;
                remaining = _activeVoiceWords[word];
                offset = 0;
            }
            while ((remaining & 1) == 0)
            {
                remaining >>= 1;
                offset++;
            }
            return word * SlotsPerWord + offset;
        }

        /// <summary>Changes the slot and its occupancy index before backend or completion callbacks can reenter.</summary>
        /// <param name="index">Index of the changed slot.</param>
        /// <param name="active">Whether the slot now owns a voice.</param>
        private void SetSlotActive(int index, bool active)
        {
            _slots[index].Active = active;
            int word = index / SlotsPerWord;
            uint bit = 1u << (index % SlotsPerWord);
            if (active) _activeVoiceWords[word] |= bit;
            else _activeVoiceWords[word] &= ~bit;
            ActiveCount += active ? 1 : -1;
        }

        /// <summary>Releases one voice slot and notifies its completion observer after clearing ownership.</summary>
        /// <param name="index">The index of the active voice slot.</param>
        /// <param name="reason">The reason presented to the completion observer.</param>
        private void Complete(int index, AUDIO_COMPLETION_REASON reason)
        {
            var slot = _slots[index]; if (!slot.Active) return;
            var handle = new AudioHandle(_generation, index, slot.Generation);
            var callback = slot.Completed; var voice = slot.Voice;
            SetSlotActive(index, false);
            slot.Completed = null; slot.Voice = null; slot.Owner = null; slot.Sound = null;
            try { voice?.Dispose(); } catch (Exception error) { _cleanupFailed = true; LastError = error.Message; LogFailure("Instance cleanup", error); }
            try { callback?.Invoke(handle, reason); } catch (Exception error) { LogFailure("Completion observer", error); }
        }

        /// <summary>Releases Audio for the matching bootstrap binding and offers remaining registered owners.</summary>
        /// <param name="owner">The bootstrap binding leaving service.</param>
        internal void Unbind(AudioBootstrapBinding owner)
        {
            CheckThread(); if (_binding != owner) return;
            SetState(FORGE_AUDIO_STATE.STOPPING); ReleaseContent();
            if (!_disposed) { SetState(FORGE_AUDIO_STATE.UNCONFIGURED); AudioBootstrapBinding.BindRegistered(this); }
        }
        /// <summary>Stops owned transitions, voices, and external playback before releasing the selected backend.</summary>
        private void ReleaseContent()
        {
            // Completion observers cannot start replacement work while this binding is being torn down.
            SetState(FORGE_AUDIO_STATE.STOPPING);
            var external = new List<Action>(_externalPlayback.Values); _externalPlayback.Clear();
            foreach (var stop in external) try { stop(); } catch (Exception error) { _cleanupFailed = true; LastError = error.Message; LogFailure("External owned playback cleanup", error); }
            Music?.Reset(); Ambience?.Reset();
            Dialogue?.Reset(); _snapshots.Clear();
            _preparation?.Cancel(); _preparation?.Dispose(); _preparation = null;
            for (int i = NextActiveVoice(0); i < _slots.Length; i = NextActiveVoice(i + 1)) Complete(i, AUDIO_COMPLETION_REASON.SERVICE_STOPPED);
            try { _backend?.Dispose(); } catch (Exception error) { _cleanupFailed = true; LastError = error.Message; LogFailure("Backend cleanup", error); }
            _backend = null; _binding = null; _activeListener = null; _project = null; _library = _empty;
            if (_driver) { _driver.Service = null; UnityEngine.Object.Destroy(_driver.gameObject); } _driver = null;
            Music = null; Ambience = null; Dialogue = null;
        }
        /// <summary>Releases only this owner's resources; repeated disposal is safe.</summary>
        public void Dispose()
        {
            CheckThread(); if (_disposed) return;
            Preferences.Dispose();
            _disposed = true; SetState(FORGE_AUDIO_STATE.STOPPING);
            ReleaseContent(); SceneManager.sceneUnloaded -= SceneUnloaded;
            if (_driver) { _driver.Service = null; UnityEngine.Object.Destroy(_driver.gameObject); }
            SetState(FORGE_AUDIO_STATE.STOPPED);
            StateChanged = null;
            AudioAmbienceZone.ServiceStopped(this);
        }
        /// <summary>Reports a scoped Audio operation failure through shared developer logging.</summary>
        /// <param name="action">The Audio operation that failed.</param>
        /// <param name="error">The reported exception.</param>
        internal static void LogFailure(string action, Exception error) => ForgeLog.Warning(action + ": " + error.Message, FORGE_AUDIENCE.DEVELOPER, null, "Audio");
        /// <summary>Registers backend-specific playback that must be stopped before this service releases its backend.</summary>
        /// <param name="owner">The identity for the external playback interest.</param>
        /// <param name="stop">The callback that releases this owner's playback.</param>
        internal void RegisterExternalPlayback(object owner, Action stop)
        {
            CheckThread(); if (_disposed || State != FORGE_AUDIO_STATE.READY) throw new InvalidOperationException("Audio must be ready before external owned playback.");
            _externalPlayback[owner] = stop;
        }
        /// <summary>Removes an external playback interest after its owner has released it.</summary>
        /// <param name="owner">The owner whose registration should be removed.</param>
        internal void UnregisterExternalPlayback(object owner) { CheckThread(); _externalPlayback.Remove(owner); }
    }
}
