// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FMOD.Studio;
using FMODUnity;
using Geurts.GameForge.God;
using UnityEngine;
using UnityEngine.SceneManagement;
using STOP_MODE = FMOD.Studio.STOP_MODE;

namespace Geurts.GameForge.Audio
{
    /// <summary>Scoped main-thread FMOD ownership. Never creates or disposes the shared vendor system.</summary>
    public sealed class AudioService : IForgeAudioPlayback, IDisposable
    {
        private sealed class Slot
        {
            public uint Generation;
            public bool Active, Paused;
            public EventInstance Instance;
            public SoundDefinition Sound;
            public UnityEngine.Object Owner;
            public SceneHandle Scene;
            public bool Persistent;
            public AudioBankLease Banks;
            public Action<AudioHandle, AUDIO_COMPLETION_REASON> Completed;
            public AUDIO_COMPLETION_REASON Reason;
            public float EmitterGain, RequestGain, Envelope = 1;
            public AudioEventMetadata Metadata;
        }
        private static long _nextGeneration;
        private readonly long _generation = Interlocked.Increment(ref _nextGeneration);
        private readonly int _thread = Environment.CurrentManagedThreadId;
        private readonly Slot[] _slots = new Slot[256];
        private readonly int[] _pauseCounts = new int[6];
        private readonly Dictionary<SoundDefinition, SnapshotEntry> _snapshots = new Dictionary<SoundDefinition, SnapshotEntry>();
        private readonly List<AudioBankLease> _startupLeases = new List<AudioBankLease>();
        private readonly List<Geurts.GameForge.ObjectPooling.FMOD.ObjectPoolFmodCompletion> _poolPlayback = new List<Geurts.GameForge.ObjectPooling.FMOD.ObjectPoolFmodCompletion>();
        /// <summary>Explicit project setup for optional FMOD pooling; defaults to disabled.</summary>
        public bool FmodObjectPoolingEnabled { get; }
        private readonly Dictionary<string, SoundDefinition> _empty = new Dictionary<string, SoundDefinition>(StringComparer.Ordinal);
        private readonly Dictionary<FMOD.GUID, AudioEventMetadata> _metadata = new Dictionary<FMOD.GUID, AudioEventMetadata>();
        private Dictionary<string, SoundDefinition> _library;
        private AudioBanks _banks;
        private AudioBootstrapBinding _binding;
        private AudioProjectDefinition _project;
        private CancellationTokenSource _preparation;
        private AudioDriver _driver;
        private double _nextMaintenance;
        private bool _disposed;
        private readonly VCA[] _mixers = new VCA[6];
        private readonly float[] _originalMix = new float[6];
        private bool _mixReady, _focused = true;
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
        public int BankCount => _banks?.Count ?? 0;
        public AudioProjectDefinition Project => _project;
        public long BindingRevision { get; private set; }
        public event Action<FORGE_AUDIO_STATE> StateChanged;
        internal bool SettingsControlled { get; private set; }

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

        internal void Activate()
        {
            CheckThread();
            if (!Application.isPlaying || State == FORGE_AUDIO_STATE.SERVER_SUPPRESSED) return;
            var host = new GameObject("Geurts Audio Runtime") { hideFlags = HideFlags.DontSave };
            UnityEngine.Object.DontDestroyOnLoad(host);
            _driver = host.AddComponent<AudioDriver>();
            _driver.Service = this;
            Music = new MusicController(this, _driver);
            Ambience = new AudioLayerController(this, _driver, FORGE_AUDIO_CATEGORY.AMBIENCE, 1f);
            Dialogue = new DialogueController(this);
            SceneManager.sceneUnloaded += SceneUnloaded;
            AudioBootstrapBinding.BindRegistered(this);
        }

        internal void CheckThread() { if (Environment.CurrentManagedThreadId != _thread) throw new InvalidOperationException("Audio operations require the Unity main thread."); }
        private void SetState(FORGE_AUDIO_STATE state) { if (State == state) return; State = state; try { StateChanged?.Invoke(state); } catch (Exception error) { LogFailure("State observer", error); } }
        private ForgeAudioResult Result(FORGE_AUDIO_STATUS status, string message = null) => new ForgeAudioResult(status, message);

        /// <summary>Binds an explicit bootstrap owner. Duplicate owners cannot replace active audio.</summary>
        public ForgeAudioResult Bind(AudioBootstrapBinding owner)
        {
            CheckThread();
            if (_disposed || State == FORGE_AUDIO_STATE.SERVER_SUPPRESSED) return Result(FORGE_AUDIO_STATUS.AUDIO_UNAVAILABLE);
            if (!Application.isPlaying) return Result(FORGE_AUDIO_STATUS.AUDIO_NOT_READY, "Audio binding requires Play Mode.");
            if (!owner || !owner.Project) return Result(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, "Assign an Audio Project Definition.");
            if (_binding) return _binding == owner ? Result(FORGE_AUDIO_STATUS.ACCEPTED) : Result(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, "Audio is already bound by " + _binding.name + "; rejected " + owner.name + ".");
            string error = owner.Project.Validate();
            if (error != null) { LastError = error; SetState(FORGE_AUDIO_STATE.FAILED); return Result(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, error); }
            _binding = owner;
            BindingRevision++;
            _project = owner.Project;
            _project.Library.TryBuild(out _library, out _);
            _banks = new AudioBanks { ContentChanged = _metadata.Clear };
            _preparation = new CancellationTokenSource();
            SetState(FORGE_AUDIO_STATE.INITIALISING);
            _ = Prepare(_preparation.Token);
            return Result(FORGE_AUDIO_STATUS.ACCEPTED);
        }

        private async Task Prepare(CancellationToken token)
        {
            try
            {
                foreach (var group in _project.StartupGroups)
                {
                    var lease = await _banks.Acquire(group, _project.PreparationTimeout, token);
                    if (token.IsCancellationRequested) { lease.Dispose(); return; }
                    _startupLeases.Add(lease);
                }
                if (!token.IsCancellationRequested)
                {
                    foreach (var mapping in _project.Categories)
                    {
                        int i = (int)mapping.Category;
                        Check(RuntimeManager.StudioSystem.getVCA(mapping.VcaPath, out _mixers[i]));
                        Check(_mixers[i].getVolume(out _originalMix[i]));
                    }
                    _mixReady = true;
                    ApplyMix();
                    SetState(FORGE_AUDIO_STATE.READY);
                    AudioEmitter.ServiceReady(this);
                    AudioAmbienceZone.RefreshDesired();
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception error)
            {
                if (token.IsCancellationRequested) return;
                LastError = error.Message;
                ReleaseContent();
                SetState(FORGE_AUDIO_STATE.FAILED);
                LogFailure("Startup preparation", error);
            }
        }

        /// <summary>Acquires an explicit preparation lease. Native metadata loading may block this call before its first await.</summary>
        public Task<AudioBankLease> AcquireBankGroupAsync(AudioBankGroup group, CancellationToken cancellation = default)
        {
            CheckThread();
            if (_disposed || _banks == null || _project == null) throw new InvalidOperationException("Audio is not configured.");
            return _banks.Acquire(group, _project.PreparationTimeout, cancellation);
        }

        /// <summary>Submits a shared one-shot; accepted instances are service-owned until completion.</summary>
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
        public ForgeAudioResult TryPlay(SoundDefinition sound, AudioPlayRequest request, out AudioHandle handle)
        {
            CheckThread();
            handle = default;
            if (_disposed || State == FORGE_AUDIO_STATE.SERVER_SUPPRESSED) return Result(FORGE_AUDIO_STATUS.AUDIO_UNAVAILABLE);
            if (State != FORGE_AUDIO_STATE.READY) return Result(FORGE_AUDIO_STATUS.AUDIO_NOT_READY);
            if (!sound || sound.Validate() != null || request == null || !request.Owner) return Result(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, "A valid sound and living owner are required.");
            if (!AudioValidation.Gain(request.Gain) || !AudioValidation.Gain(request.EmitterGain) || !AudioValidation.Finite(request.Position) || request.OwnerLimit < 1 || request.OwnerLimit > 256) return Result(FORGE_AUDIO_STATUS.INVALID_PARAMETER);
            if (sound.Spatial && !ListenerReady()) return Result(FORGE_AUDIO_STATUS.LISTENER_UNAVAILABLE);
            if (sound.Spatial && !request.HasPosition && !request.Attachment) return Result(FORGE_AUDIO_STATUS.INVALID_PARAMETER, "Spatial playback needs a position or attachment.");
            int free = -1, definitionCount = 0, ownerCount = 0;
            for (int i = 0; i < _project.ManagedCapacity; i++)
            {
                var slot = _slots[i];
                if (!slot.Active) { if (free < 0) free = i; continue; }
                if (slot.Sound == sound) definitionCount++;
                if (slot.Owner == request.Owner) ownerCount++;
            }
            if (free < 0 || definitionCount >= sound.ConcurrentLimit || ownerCount >= request.OwnerLimit) return Result(FORGE_AUDIO_STATUS.VOICE_LIMIT_REACHED);
            EventInstance instance = default;
            AudioBankLease lease = null;
            try
            {
                if (!_banks.Ready(sound.BankGroup)) return Result(FORGE_AUDIO_STATUS.BANK_NOT_READY);
                if (!_metadata.TryGetValue(sound.Event.Guid, out var metadata)) { metadata = new AudioEventMetadata(RuntimeManager.GetEventDescription(sound.Event)); _metadata.Add(sound.Event.Guid, metadata); }
                var description = metadata.Description;
                if (metadata.Spatial != sound.Spatial || metadata.OneShot == sound.Loop) return Result(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, "Declared playback mode does not match built FMOD metadata.");
                var validation = metadata.Validate(sound.Parameters);
                if (!validation.Accepted) return validation;
                validation = metadata.Validate(request.Parameters);
                if (!validation.Accepted) return validation;
                lease = _banks.Retain(sound.BankGroup);
                Check(description.createInstance(out instance));
                Check(instance.setVolume(sound.Gain * request.Gain * request.EmitterGain * request.Envelope * _focusGain));
                SetParameters(instance, sound.Parameters); SetParameters(instance, request.Parameters);
                if (sound.Spatial)
                {
                    Check(instance.set3DAttributes(RuntimeUtils.To3DAttributes(request.Attachment ? request.Attachment.position : request.Position)));
                    if (request.Attachment) RuntimeManager.AttachInstanceToGameObject(instance, request.Attachment.gameObject);
                }
                Check(instance.setPaused(_pauseCounts[(int)sound.Category] > 0));
                Check(instance.start());
                var slot = _slots[free];
                if (++slot.Generation == 0) slot.Generation++;
                slot.Active = true; slot.Instance = instance; slot.Sound = sound; slot.Owner = request.Owner;
                slot.Metadata = metadata;
                slot.Persistent = request.Persistent; slot.Banks = lease; slot.Completed = request.Completed; slot.Paused = false;
                slot.Reason = AUDIO_COMPLETION_REASON.NATURAL;
                slot.EmitterGain = request.EmitterGain; slot.RequestGain = request.Gain; slot.Envelope = request.Envelope;
                var component = request.Owner as Component;
                var gameObject = request.Owner as GameObject;
                slot.Scene = component ? component.gameObject.scene.handle : gameObject ? gameObject.scene.handle : SceneHandle.None;
                ActiveCount++;
                handle = new AudioHandle(_generation, free, slot.Generation);
                return Result(FORGE_AUDIO_STATUS.ACCEPTED);
            }
            catch (EventNotFoundException) { CleanupPartial(instance, lease); return Result(FORGE_AUDIO_STATUS.EVENT_NOT_FOUND); }
            catch (Exception error) { CleanupPartial(instance, lease); LogFailure("Playback", error); return Result(FORGE_AUDIO_STATUS.NATIVE_FAILURE, error.Message); }
        }

        private static void SetParameters(EventInstance instance, AudioParameterValue[] values)
        { foreach (var value in values) Check(value.Kind == AUDIO_PARAMETER_VALUE_KIND.LABEL ? instance.setParameterByNameWithLabel(value.Name, value.Label) : instance.setParameterByName(value.Name, value.Value)); }
        internal static void Check(FMOD.RESULT result) { if (result != FMOD.RESULT.OK) throw new InvalidOperationException("FMOD: " + result); }
        private static void CleanupPartial(EventInstance instance, AudioBankLease lease)
        {
            try
            {
                if (instance.isValid())
                {
                    RuntimeManager.DetachInstanceFromGameObject(instance);
                    var stopped = instance.stop(STOP_MODE.IMMEDIATE);
                    var released = instance.release();
                    if (stopped != FMOD.RESULT.OK || released != FMOD.RESULT.OK) LogFailure("Native instance cleanup", new InvalidOperationException("Stop=" + stopped + "; release=" + released));
                }
            }
            finally { lease?.Dispose(); }
        }

        private bool TrySlot(AudioHandle handle, out Slot slot)
        {
            CheckThread(); slot = null;
            if (_disposed || handle.ServiceGeneration != _generation || handle.Slot < 0 || handle.Slot >= _slots.Length) return false;
            var candidate = _slots[handle.Slot];
            if (!candidate.Active || candidate.Generation != handle.SlotGeneration) return false;
            slot = candidate; return true;
        }
        /// <summary>Checks the complete managed handle identity; stale or released handles are inactive.</summary>
        public bool IsActive(AudioHandle handle) => TrySlot(handle, out _);
        /// <summary>Requests stop for a generation-valid handle; already completed or reused handles return a structured rejection.</summary>
        public ForgeAudioResult TryStop(AudioHandle handle, bool immediate = false)
        {
            if (!TrySlot(handle, out var slot)) return Result(FORGE_AUDIO_STATUS.STALE_HANDLE);
            slot.Reason = AUDIO_COMPLETION_REASON.REQUESTED_STOP;
            if (immediate) { Complete(handle.Slot, slot.Reason); return Result(FORGE_AUDIO_STATUS.ACCEPTED); }
            return NativeResult(slot.Instance.stop(STOP_MODE.ALLOWFADEOUT));
        }
        /// <summary>Changes one instance's pause intent without overriding other pause owners or listener loss.</summary>
        public ForgeAudioResult TryPause(AudioHandle handle, bool paused)
        {
            if (!TrySlot(handle, out var slot)) return Result(FORGE_AUDIO_STATUS.STALE_HANDLE);
            slot.Paused = paused;
            return NativeResult(slot.Instance.setPaused(paused || _pauseCounts[(int)slot.Sound.Category] > 0 || (slot.Sound.Spatial && !ListenerReady())));
        }
        /// <summary>Changes the request gain factor while preserving definition, emitter and transition-envelope factors.</summary>
        public ForgeAudioResult TrySetVolume(AudioHandle handle, float multiplier)
        {
            if (!TrySlot(handle, out var slot)) return Result(FORGE_AUDIO_STATUS.STALE_HANDLE);
            if (!AudioValidation.Gain(multiplier)) return Result(FORGE_AUDIO_STATUS.INVALID_PARAMETER);
            slot.RequestGain = multiplier;
            return NativeResult(slot.Instance.setVolume(slot.Sound.Gain * slot.EmitterGain * slot.RequestGain * slot.Envelope * _focusGain));
        }
        internal void SetEnvelope(AudioHandle handle, float envelope)
        { if (TrySlot(handle, out var slot)) { slot.Envelope = Mathf.Clamp01(envelope); slot.Instance.setVolume(slot.Sound.Gain * slot.EmitterGain * slot.RequestGain * slot.Envelope * _focusGain); } }
        /// <summary>Validates an exact authored local numeric value or label before updating the owned instance.</summary>
        public ForgeAudioResult TrySetParameter(AudioHandle handle, string name, float value)
        {
            if (!TrySlot(handle, out var slot)) return Result(FORGE_AUDIO_STATUS.STALE_HANDLE);
            var validation = slot.Metadata.Validate(new[] { new AudioParameterValue { Name = name, Value = value } });
            return validation.Accepted ? NativeResult(slot.Instance.setParameterByName(name, value)) : validation;
        }
        /// <summary>Validates an exact authored local numeric value or label before updating the owned instance.</summary>
        public ForgeAudioResult TrySetParameter(AudioHandle handle, string name, string label)
        {
            if (!TrySlot(handle, out var slot)) return Result(FORGE_AUDIO_STATUS.STALE_HANDLE);
            var validation = slot.Metadata.Validate(new[] { new AudioParameterValue { Name = name, Kind = AUDIO_PARAMETER_VALUE_KIND.LABEL, Label = label } });
            return validation.Accepted ? NativeResult(slot.Instance.setParameterByNameWithLabel(name, label)) : validation;
        }
        /// <summary>Global numeric values are deliberately separate from per-instance parameters.</summary>
        public ForgeAudioResult TrySetGlobalParameter(string name, float value)
        {
            CheckThread();
            if (State != FORGE_AUDIO_STATE.READY) return Result(_disposed ? FORGE_AUDIO_STATUS.AUDIO_UNAVAILABLE : FORGE_AUDIO_STATUS.AUDIO_NOT_READY);
            if (string.IsNullOrEmpty(name) || !AudioValidation.Finite(value)) return Result(FORGE_AUDIO_STATUS.INVALID_PARAMETER);
            var system = RuntimeManager.StudioSystem;
            if (system.getParameterDescriptionByName(name, out var parameter) != FMOD.RESULT.OK || (parameter.flags & PARAMETER_FLAGS.GLOBAL) == 0 || (parameter.flags & (PARAMETER_FLAGS.READONLY | PARAMETER_FLAGS.AUTOMATIC | PARAMETER_FLAGS.LABELED)) != 0 || value < parameter.minimum || value > parameter.maximum || ((parameter.flags & PARAMETER_FLAGS.DISCRETE) != 0 && value != Mathf.Round(value))) return Result(FORGE_AUDIO_STATUS.INVALID_PARAMETER);
            return NativeResult(system.setParameterByName(name, value));
        }
        private ForgeAudioResult NativeResult(FMOD.RESULT result) => Result(result == FMOD.RESULT.OK ? FORGE_AUDIO_STATUS.ACCEPTED : FORGE_AUDIO_STATUS.NATIVE_FAILURE, result.ToString());

        /// <summary>Applies an exact authored label to a writable global parameter on the main thread.</summary>
        public ForgeAudioResult TrySetGlobalParameter(string name, string label)
        {
            CheckThread();
            if (State != FORGE_AUDIO_STATE.READY) return Result(_disposed ? FORGE_AUDIO_STATUS.AUDIO_UNAVAILABLE : FORGE_AUDIO_STATUS.AUDIO_NOT_READY);
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(label)) return Result(FORGE_AUDIO_STATUS.INVALID_PARAMETER);
            var system = RuntimeManager.StudioSystem;
            if (system.getParameterDescriptionByName(name, out var parameter) != FMOD.RESULT.OK || (parameter.flags & (PARAMETER_FLAGS.GLOBAL | PARAMETER_FLAGS.LABELED)) != (PARAMETER_FLAGS.GLOBAL | PARAMETER_FLAGS.LABELED) || (parameter.flags & (PARAMETER_FLAGS.READONLY | PARAMETER_FLAGS.AUTOMATIC)) != 0) return Result(FORGE_AUDIO_STATUS.INVALID_PARAMETER);
            for (int i = 0; i <= parameter.maximum - parameter.minimum; i++)
                if (system.getParameterLabelByName(name, i, out string candidate) == FMOD.RESULT.OK && candidate == label) return NativeResult(system.setParameterByNameWithLabel(name, label));
            return Result(FORGE_AUDIO_STATUS.INVALID_PARAMETER, "Unknown authored global label.");
        }

        /// <summary>Each owner releases only its category pause interests.</summary>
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
        private sealed class PauseLease : IDisposable
        {
            private AudioService _service; private readonly HashSet<FORGE_AUDIO_CATEGORY> _categories;
            internal PauseLease(AudioService service, HashSet<FORGE_AUDIO_CATEGORY> categories) { this._service = service; this._categories = categories; }
            /// <summary>Releases only this owner's resources; repeated disposal is safe.</summary>
            public void Dispose() { if (_service == null) return; _service.CheckThread(); foreach (var category in _categories) _service._pauseCounts[(int)category]--; _service = null; }
        }
        private bool ListenerReady() => _binding && _binding.Listener && _binding.Listener.isActiveAndEnabled && StudioListener.ListenerCount == 1;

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
                // Focus is a temporary instance envelope, never a competing write to a Settings-owned VCA.
                foreach (var slot in _slots) if (slot.Active)
                    slot.Instance.setVolume(slot.Sound.Gain * slot.EmitterGain * slot.RequestGain * slot.Envelope * _focusGain);
            }
            if (_disposed || Time.realtimeSinceStartupAsDouble < _nextMaintenance) return;
            _nextMaintenance = Time.realtimeSinceStartupAsDouble + .05;
            AudioAmbienceZone.RefreshDesired();
            for (int i = 0; i < _slots.Length; i++)
            {
                var slot = _slots[i]; if (!slot.Active) continue;
                bool dead = !slot.Owner || (slot.Owner is Behaviour behaviour && !behaviour.isActiveAndEnabled) || (slot.Owner is GameObject gameObject && !gameObject.activeInHierarchy);
                if (!slot.Persistent && dead) { Complete(i, AUDIO_COMPLETION_REASON.OWNER_RELEASED); continue; }
                if (slot.Instance.getPlaybackState(out var state) != FMOD.RESULT.OK) { Complete(i, AUDIO_COMPLETION_REASON.NATIVE_FAILURE); continue; }
                if (state == PLAYBACK_STATE.STOPPED) { Complete(i, slot.Reason); continue; }
                slot.Instance.setPaused(slot.Paused || _pauseCounts[(int)slot.Sound.Category] > 0 || (slot.Sound.Spatial && !ListenerReady()));
            }
        }

        internal void Focus(bool hasFocus) { _focused = hasFocus; }
        internal bool MatchesListener(Transform candidate) => _binding && _binding.Listener && candidate && (candidate == _binding.Listener.transform || candidate.IsChildOf(_binding.Listener.transform));
        /// <summary>Ref-counts a single authored snapshot instance; last release stops only this service's instance.</summary>
        public ForgeAudioResult AcquireSnapshot(SoundDefinition definition, out IDisposable lease)
        {
            CheckThread(); lease = null;
            if (State != FORGE_AUDIO_STATE.READY) return Result(FORGE_AUDIO_STATUS.AUDIO_NOT_READY);
            if (!definition || !definition.Loop || definition.Spatial) return Result(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, "A two-dimensional authored snapshot is required.");
            try
            {
                if (!_banks.Ready(definition.BankGroup)) return Result(FORGE_AUDIO_STATUS.BANK_NOT_READY);
                var description = RuntimeManager.GetEventDescription(definition.Event);
                Check(description.isSnapshot(out bool snapshot));
                if (!snapshot) return Result(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, "The event is not a snapshot.");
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
        private sealed class SnapshotEntry { internal AudioHandle Handle; internal int Interests; }
        private sealed class SnapshotLease : IDisposable
        {
            private AudioService _service; private readonly SoundDefinition _definition; private readonly SnapshotEntry _entry;
            internal SnapshotLease(AudioService service, SoundDefinition definition, SnapshotEntry entry) { this._service = service; this._definition = definition; this._entry = entry; }
            /// <summary>Releases only this owner's resources; repeated disposal is safe.</summary>
            public void Dispose()
            {
                if (_service == null) return; _service.CheckThread();
                if (--_entry.Interests == 0) { _service.TryStop(_entry.Handle); if (_service._snapshots.TryGetValue(_definition, out var current) && ReferenceEquals(current, _entry)) _service._snapshots.Remove(_definition); }
                _service = null;
            }
        }
        private void ApplyMix()
        {
            if (!_mixReady || SettingsControlled) return;
            for (int i = 0; i < _mixers.Length; i++)
            {
                var category = (FORGE_AUDIO_CATEGORY)i;
                float value = Preferences.GetMuted(category) ? 0 : Preferences.GetVolume(category);
                var result = _mixers[i].setVolume(value);
                if (result != FMOD.RESULT.OK) { LastError = "Audio mix failed: " + result; }
            }
        }

        internal void SetSettingsControl(bool controlled)
        {
            CheckThread();
            if (SettingsControlled == controlled) return;
            // Capture the current native mix into the compatibility UI without writing effects or files.
            if (_mixReady) for (int i = 0; i < _mixers.Length; i++)
                if (_mixers[i].getVolume(out float volume) == FMOD.RESULT.OK)
                    Preferences.ObserveExternalGain((FORGE_AUDIO_CATEGORY)i, volume);
            SettingsControlled = controlled;
            Preferences.SetExternalControl(controlled);
        }

        /// <summary>Reads the actual FMOD VCA base gain, excluding downstream snapshots and temporary focus envelopes.</summary>
        /// <param name="category">Explicitly configured category.</param>
        /// <param name="volume">Native gain when accepted; zero otherwise.</param>
        /// <returns>Actual native success or an actionable unavailable/failure result.</returns>
        public ForgeAudioResult ReadCategoryVolume(FORGE_AUDIO_CATEGORY category, out float volume)
        {
            CheckThread(); volume = 0;
            if (!AudioValidation.Category(category)) return Result(FORGE_AUDIO_STATUS.INVALID_PARAMETER);
            if (_disposed || !_mixReady || State != FORGE_AUDIO_STATE.READY)
                return Result(FORGE_AUDIO_STATUS.AUDIO_NOT_READY, "Prepare Audio startup banks and category VCAs before applying sound settings. State: " + State + ".");
            var result = _mixers[(int)category].getVolume(out volume);
            return result == FMOD.RESULT.OK ? Result(FORGE_AUDIO_STATUS.ACCEPTED) : Result(FORGE_AUDIO_STATUS.NATIVE_FAILURE, "FMOD VCA read failed: " + result);
        }

        internal void ApplySettingVolume(FORGE_AUDIO_CATEGORY category, float volume)
        {
            CheckThread();
            if (!SettingsControlled) throw new InvalidOperationException("The Settings provider is no longer connected.");
            if (!AudioValidation.Finite(volume) || volume < 0 || volume > 1) throw new ArgumentOutOfRangeException(nameof(volume));
            var available = ReadCategoryVolume(category, out _);
            if (!available.Accepted) throw new InvalidOperationException(available.Explanation);
            Check(_mixers[(int)category].setVolume(volume));
            var read = ReadCategoryVolume(category, out float effective);
            if (!read.Accepted || Math.Abs(effective - volume) > .0001f)
                throw new InvalidOperationException(read.Accepted ? "FMOD did not retain the requested VCA gain." : read.Explanation);
            Preferences.ObserveExternalGain(category, effective);
        }

        /// <summary>Immediately releases this owner's nonpersistent playback when its lifetime ends.</summary>
        public void ReleaseOwner(UnityEngine.Object owner)
        {
            CheckThread();
            for (int i = 0; i < _slots.Length; i++) if (_slots[i].Active && _slots[i].Owner == owner && !_slots[i].Persistent) Complete(i, AUDIO_COMPLETION_REASON.OWNER_RELEASED);
        }
        /// <summary>Counts currently active managed instances belonging to this owner on demand.</summary>
        public int CountOwner(UnityEngine.Object owner)
        { CheckThread(); int count = 0; foreach (var slot in _slots) if (slot.Active && slot.Owner == owner) count++; return count; }
        /// <summary>Inspects this service's metadata, samples and bank interests without acquiring a bank or starting playback.</summary>
        public string DescribeBankGroup(AudioBankGroup group) { CheckThread(); return _banks?.Describe(group) ?? "Audio is unconfigured; no banks acquired."; }
        /// <summary>Requests stop for every active instance owned by the supplied object without affecting other owners.</summary>
        public void StopOwner(UnityEngine.Object owner, bool immediate = false)
        { CheckThread(); for (int i = 0; i < _slots.Length; i++) if (_slots[i].Active && _slots[i].Owner == owner) TryStop(new AudioHandle(_generation, i, _slots[i].Generation), immediate); }
        /// <summary>Updates pause intent only for instances belonging to the supplied owner.</summary>
        public void PauseOwner(UnityEngine.Object owner, bool paused)
        { CheckThread(); for (int i = 0; i < _slots.Length; i++) if (_slots[i].Active && _slots[i].Owner == owner) TryPause(new AudioHandle(_generation, i, _slots[i].Generation), paused); }
        /// <summary>Bounded, on-demand diagnostic inventory; no native handles or arbitrary file paths are exposed.</summary>
        public string DescribeActive()
        {
            CheckThread(); var text = new StringBuilder();
            for (int i = 0; i < _slots.Length; i++) if (_slots[i].Active) { var slot = _slots[i]; text.Append(i).Append(": ").Append(slot.Sound.Id).Append("; owner=").Append(slot.Owner ? slot.Owner.name : "released").Append("; localGain=").Append(slot.Sound.Gain * slot.EmitterGain * slot.RequestGain * slot.Envelope).AppendLine(); }
            return text.Length == 0 ? "No owned active sounds." : text.ToString();
        }
        private void SceneUnloaded(Scene scene) { for (int i = 0; i < _slots.Length; i++) if (_slots[i].Active && !_slots[i].Persistent && _slots[i].Scene == scene.handle) Complete(i, AUDIO_COMPLETION_REASON.SCENE_UNLOADED); }
        private void Complete(int index, AUDIO_COMPLETION_REASON reason)
        {
            var slot = _slots[index]; if (!slot.Active) return;
            var handle = new AudioHandle(_generation, index, slot.Generation);
            var callback = slot.Completed; var instance = slot.Instance; var lease = slot.Banks;
            slot.Active = false; slot.Completed = null; slot.Banks = null; slot.Owner = null; slot.Sound = null; ActiveCount--;
            slot.Metadata = null;
            try { CleanupPartial(instance, lease); } catch (Exception error) { LogFailure("Instance cleanup", error); }
            try { callback?.Invoke(handle, reason); } catch (Exception error) { LogFailure("Completion observer", error); }
        }

        internal void Unbind(AudioBootstrapBinding owner)
        {
            CheckThread(); if (_binding != owner) return;
            SetState(FORGE_AUDIO_STATE.STOPPING); ReleaseContent();
            if (!_disposed) { SetState(FORGE_AUDIO_STATE.UNCONFIGURED); AudioBootstrapBinding.BindRegistered(this); }
        }
        private void ReleaseContent()
        {
            // Completion observers cannot start replacement work while this binding is being torn down.
            SetState(FORGE_AUDIO_STATE.STOPPING);
            while (_poolPlayback.Count > 0)
            {
                var owner = _poolPlayback[_poolPlayback.Count - 1];
                _poolPlayback.RemoveAt(_poolPlayback.Count - 1);
                try { if (owner) owner.AudioStopped(); } catch (Exception error) { LogFailure("Pooled FMOD cleanup", error); }
            }
            Music?.Reset(); Ambience?.Reset();
            Dialogue?.Reset(); _snapshots.Clear();
            _preparation?.Cancel(); _preparation?.Dispose(); _preparation = null;
            for (int i = 0; i < _slots.Length; i++) if (_slots[i].Active) Complete(i, AUDIO_COMPLETION_REASON.SERVICE_STOPPED);
            if (_mixReady) for (int i = 0; i < _mixers.Length; i++) _mixers[i].setVolume(_originalMix[i]);
            _mixReady = false;
            foreach (var lease in _startupLeases) try { lease.Dispose(); } catch (Exception error) { LogFailure("Startup bank cleanup", error); }
            _startupLeases.Clear(); _banks?.Dispose(); _banks = null; _binding = null; _project = null; _library = _empty;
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
        internal static void LogFailure(string action, Exception error) => ForgeLog.Warning(action + ": " + error.Message, FORGE_AUDIENCE.DEVELOPER, null, "Audio");
        internal void RegisterPoolPlayback(Geurts.GameForge.ObjectPooling.FMOD.ObjectPoolFmodCompletion owner)
        {
            CheckThread();
            if (_disposed || State == FORGE_AUDIO_STATE.STOPPING || State == FORGE_AUDIO_STATE.STOPPED || State == FORGE_AUDIO_STATE.SERVER_SUPPRESSED)
                throw new InvalidOperationException("Audio cannot start pooled playback while stopped or server-suppressed.");
            if (!_poolPlayback.Contains(owner)) _poolPlayback.Add(owner);
        }
        internal void UnregisterPoolPlayback(Geurts.GameForge.ObjectPooling.FMOD.ObjectPoolFmodCompletion owner) { CheckThread(); _poolPlayback.Remove(owner); }
    }
}
