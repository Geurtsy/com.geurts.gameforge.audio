// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.God;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Geurts.GameForge.Audio
{
    /// <summary>Player overrides in God's envelope. Never writes shared ProjectSettings or source assets.</summary>
    public sealed class AudioPreferences : IForgeAudioPreferences, IDisposable
    {
        /// <summary>Describes the supported Audio settings payload for validation and packaging.</summary>
        [Serializable] internal sealed class PayloadShape
        {
            /// <summary>Creates the serializable Audio payload used by the settings contract.</summary>
            public PayloadShape() { }
            public CategoryShape audioDefaults, audioPlayerOverrides;
            public bool fmodObjectPoolingEnabled;
        }
        /// <summary>Describes the six named category values in an Audio settings payload.</summary>
        [Serializable] internal sealed class CategoryShape
        { public ValueShape MASTER, MUSIC, SOUND_EFFECTS, AMBIENCE, INTERFACE, DIALOGUE; }
        /// <summary>Describes the persisted volume and mute flag for one audio category.</summary>
        [Serializable] internal sealed class ValueShape { public float volume; public bool muted; }
        private readonly BrickSettingsStore _store;
        private readonly Func<bool> _writable;
        private readonly Func<double> _clock;
        private readonly int _thread = Environment.CurrentManagedThreadId;
        private readonly float[] _defaults = { .8f, 1, 1, 1, 1, 1 };
        private readonly bool[] _defaultMuted = new bool[6];
        private readonly float[] _volumes = new float[6];
        private readonly bool[] _muted = new bool[6];
        private readonly bool[] _volumeOverride = new bool[6], _muteOverride = new bool[6];
        private bool _disposed, _dirty;
        internal bool ExternallyControlled { get; private set; }
        private double _saveAt;
        public FORGE_AUDIO_SAVE_STATE SaveState { get; private set; } = FORGE_AUDIO_SAVE_STATE.SAVED;
        public event Action<FORGE_AUDIO_CATEGORY> Changed;
        public event Action<FORGE_AUDIO_SAVE_STATE> SaveStateChanged;

        /// <summary>Inject an isolated store and clock for repeatable tests; runtime supplies persistentDataPath.</summary>
        public AudioPreferences(BrickSettingsStore playerStore, string defaultPayload, Func<bool> writable, Func<double> clock)
        {
            _store = playerStore ?? throw new ArgumentNullException(nameof(playerStore));
            _store.RegisterValidation(AudioBrick.PackageId, ValidateSavedPayload);
            this._writable = writable ?? throw new ArgumentNullException(nameof(writable));
            this._clock = clock ?? throw new ArgumentNullException(nameof(clock));
            try { ReadValues(Container(Parse(defaultPayload), "audioDefaults"), _defaults, _defaultMuted, null, null); }
            catch (Exception error) { AudioService.LogFailure("Audio defaults", error); }
            Array.Copy(_defaults, _volumes, 6); Array.Copy(_defaultMuted, _muted, 6);
            try { ReadValues(Container(Parse(_store.Read(AudioBrick.PackageId).json), "audioPlayerOverrides"), _volumes, _muted, _volumeOverride, _muteOverride); }
            catch (Exception error) { SetSaveState(FORGE_AUDIO_SAVE_STATE.FAILED); AudioService.LogFailure("Read player audio preferences", error); }
        }

        /// <summary>Parses the Audio JSON payload while rejecting duplicate property names.</summary>
        /// <param name="json">The serialized Audio payload, with null treated as an empty object.</param>
        /// <returns>The parsed settings object.</returns>
        private static JObject Parse(string json) => JObject.Parse(json ?? "{}", new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
        /// <summary>Rejects malformed stored defaults or player overrides before the owning store accepts them.</summary>
        /// <param name="json">The complete saved Audio settings object.</param>
        internal static void ValidateSavedPayload(string json)
        {
            BrickSettingsStore.ValidateJson<PayloadShape>(json);
            var payload = Parse(json); var volumes = new float[6]; var muted = new bool[6];
            ReadValues(Container(payload, "audioDefaults"), volumes, muted, null, null);
            ReadValues(Container(payload, "audioPlayerOverrides"), volumes, muted, new bool[6], new bool[6]);
        }
        /// <summary>Reads a named optional object section from the Audio settings payload.</summary>
        /// <param name="payload">The parsed Audio settings object.</param>
        /// <param name="key">The expected section name.</param>
        /// <returns>The section object, or null when absent.</returns>
        private static JObject Container(JObject payload, string key)
        { var value = payload[key]; if (value != null && !(value is JObject)) throw new JsonException(key + " must be an object."); return value as JObject; }
        /// <summary>Validates all included categories before applying their values and override flags.</summary>
        /// <param name="payload">The optional defaults or player override object.</param>
        /// <param name="volumes">The staged collection of normalized volume values.</param>
        /// <param name="muted">The staged collection of mute flags.</param>
        /// <param name="volumeFlags">Optional destination for authored volume flags.</param>
        /// <param name="muteFlags">Optional destination for authored mute flags.</param>
        private static void ReadValues(JObject payload, float[] volumes, bool[] muted, bool[] volumeFlags, bool[] muteFlags)
        {
            if (payload == null) return;
            // Validate into scratch storage so a malformed later category cannot partially apply a record.
            var candidateVolumes = (float[])volumes.Clone();
            var candidateMuted = (bool[])muted.Clone();
            var candidateVolumeFlags = volumeFlags == null ? null : (bool[])volumeFlags.Clone();
            var candidateMuteFlags = muteFlags == null ? null : (bool[])muteFlags.Clone();
            for (int i = 0; i < 6; i++)
            {
                var category = payload[((FORGE_AUDIO_CATEGORY)i).ToString()];
                if (category == null) continue;
                if (!(category is JObject)) throw new JsonException("Audio category must be an object.");
                if (category["volume"] != null)
                {
                    if (category["volume"].Type != JTokenType.Float && category["volume"].Type != JTokenType.Integer) throw new JsonException("Audio volume must be numeric.");
                    float value = category["volume"].Value<float>();
                    if (!AudioValidation.Finite(value) || value < 0 || value > 1) throw new JsonException("Audio volume is outside 0 to 1.");
                    candidateVolumes[i] = value; if (candidateVolumeFlags != null) candidateVolumeFlags[i] = true;
                }
                if (category["muted"] != null)
                {
                    if (category["muted"].Type != JTokenType.Boolean) throw new JsonException("Audio mute must be boolean.");
                    candidateMuted[i] = category["muted"].Value<bool>(); if (candidateMuteFlags != null) candidateMuteFlags[i] = true;
                }
            }
            Array.Copy(candidateVolumes, volumes, 6); Array.Copy(candidateMuted, muted, 6);
            if (volumeFlags != null) Array.Copy(candidateVolumeFlags, volumeFlags, 6);
            if (muteFlags != null) Array.Copy(candidateMuteFlags, muteFlags, 6);
        }
        /// <summary>Rejects preference operations outside the owning Unity main thread.</summary>
        private void CheckThread() { if (_thread != Environment.CurrentManagedThreadId) throw new InvalidOperationException("Audio preferences require the Unity main thread."); }
        private bool Available => !_disposed && !ExternallyControlled && _writable();
        /// <summary>Returns the authored effective default gain for a category.</summary>
        /// <param name="category">The content or master category to read.</param>
        /// <returns>The authored gain, or zero for a muted default.</returns>
        internal float AuthoredDefault(FORGE_AUDIO_CATEGORY category) => _defaultMuted[(int)category] ? 0 : _defaults[(int)category];
        // Taking ownership is inert: retained standalone files are never copied into Settings or rewritten.
        /// <summary>Transitions preference ownership and cancels any pending local save.</summary>
        /// <param name="controlled">Whether an external Settings provider owns volume changes.</param>
        internal void SetExternalControl(bool controlled)
        {
            CheckThread();
            ExternallyControlled = controlled;
            _dirty = false;
            SetSaveState(FORGE_AUDIO_SAVE_STATE.SAVED);
        }
        /// <summary>Hydrates an externally owned effective gain without scheduling a standalone save.</summary>
        /// <param name="category">The category updated by the external Settings owner.</param>
        /// <param name="value">The effective normalized gain.</param>
        internal void ObserveExternalGain(FORGE_AUDIO_CATEGORY category, float value)
        {
            CheckThread();
            _volumes[(int)category] = value; _muted[(int)category] = false;
            // Hydration never raises the legacy mutation notification or schedules persistence.
        }
        /// <summary>Reads the effective normalized player volume for a known category on the main thread.</summary>
        /// <param name="category">Caller-supplied FORGE_AUDIO_CATEGORY input selecting the category for this operation.</param>
        /// <returns>The float result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public float GetVolume(FORGE_AUDIO_CATEGORY category) { CheckThread(); if (!AudioValidation.Category(category)) throw new ArgumentOutOfRangeException(nameof(category)); return _volumes[(int)category]; }
        /// <summary>Reads the independent player mute flag for a known category on the main thread.</summary>
        /// <param name="category">Caller-supplied FORGE_AUDIO_CATEGORY input selecting the category for this operation.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public bool GetMuted(FORGE_AUDIO_CATEGORY category) { CheckThread(); if (!AudioValidation.Category(category)) throw new ArgumentOutOfRangeException(nameof(category)); return _muted[(int)category]; }
        /// <summary>Validates and applies an ordinary player volume preference; persistence status remains separately observable.</summary>
        /// <param name="category">Caller-supplied FORGE_AUDIO_CATEGORY input selecting the category for this operation.</param>
        /// <param name="volume">Caller-supplied float input selecting the volume for this operation.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public ForgeAudioResult SetVolume(FORGE_AUDIO_CATEGORY category, float volume)
        {
            CheckThread();
            if (!Available) return new ForgeAudioResult(FORGE_AUDIO_STATUS.AUDIO_UNAVAILABLE);
            if (!AudioValidation.Category(category) || !AudioValidation.Finite(volume) || volume < 0 || volume > 1) return new ForgeAudioResult(FORGE_AUDIO_STATUS.INVALID_PARAMETER);
            int i = (int)category; bool changed = _volumes[i] != volume;
            if (changed || !_volumeOverride[i]) { _volumes[i] = volume; _volumeOverride[i] = true; MarkPending(); }
            if (changed) Notify(category);
            return new ForgeAudioResult(FORGE_AUDIO_STATUS.ACCEPTED);
        }
        /// <summary>Applies a separate player mute flag while retaining the chosen volume.</summary>
        /// <param name="category">Caller-supplied FORGE_AUDIO_CATEGORY input selecting the category for this operation.</param>
        /// <param name="value">The bool value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public ForgeAudioResult SetMuted(FORGE_AUDIO_CATEGORY category, bool value)
        {
            CheckThread();
            if (!Available) return new ForgeAudioResult(FORGE_AUDIO_STATUS.AUDIO_UNAVAILABLE);
            if (!AudioValidation.Category(category)) return new ForgeAudioResult(FORGE_AUDIO_STATUS.INVALID_PARAMETER);
            int i = (int)category; bool changed = _muted[i] != value;
            if (changed || !_muteOverride[i]) { _muted[i] = value; _muteOverride[i] = true; MarkPending(); }
            if (changed) Notify(category);
            return new ForgeAudioResult(FORGE_AUDIO_STATUS.ACCEPTED);
        }
        /// <summary>Removes Audio player overrides so current project defaults apply; source assets remain unchanged.</summary>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public ForgeAudioResult ResetPreferences()
        {
            CheckThread();
            if (!Available) return new ForgeAudioResult(FORGE_AUDIO_STATUS.AUDIO_UNAVAILABLE);
            for (int i = 0; i < 6; i++)
            {
                bool changed = _volumes[i] != _defaults[i] || _muted[i] != _defaultMuted[i];
                _volumes[i] = _defaults[i]; _muted[i] = _defaultMuted[i]; _volumeOverride[i] = false; _muteOverride[i] = false;
                if (changed) Notify((FORGE_AUDIO_CATEGORY)i);
            }
            MarkPending(); return new ForgeAudioResult(FORGE_AUDIO_STATUS.ACCEPTED);
        }
        /// <summary>Marks player preferences pending and sets the coalesced save deadline.</summary>
        private void MarkPending() { _dirty = true; _saveAt = _clock() + .5; SetSaveState(FORGE_AUDIO_SAVE_STATE.PENDING); }
        /// <summary>Notifies observers of the committed in-memory category value.</summary>
        /// <param name="category">The changed Audio category.</param>
        private void Notify(FORGE_AUDIO_CATEGORY category) { try { Changed?.Invoke(category); } catch (Exception error) { AudioService.LogFailure("Preference observer", error); } }
        /// <summary>Updates persistence status and notifies observers when the state changes.</summary>
        /// <param name="state">The new Audio preference persistence state.</param>
        private void SetSaveState(FORGE_AUDIO_SAVE_STATE value)
        {
            if (SaveState == value) return; SaveState = value;
            try { SaveStateChanged?.Invoke(value); } catch (Exception error) { AudioService.LogFailure("Save observer", error); }
        }
        /// <summary>Flushes a dirty pending preference when its scheduled deadline has elapsed.</summary>
        internal void Tick() { if (!_disposed && _dirty && SaveState == FORGE_AUDIO_SAVE_STATE.PENDING && _clock() >= _saveAt) Flush(); }
        /// <summary>Attempts one fresh-envelope save and reports failure without erasing malformed existing data.</summary>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public ForgeAudioResult Flush()
        {
            CheckThread();
            if (!Available) return new ForgeAudioResult(FORGE_AUDIO_STATUS.AUDIO_UNAVAILABLE);
            if (!_dirty) return new ForgeAudioResult(SaveState == FORGE_AUDIO_SAVE_STATE.FAILED ? FORGE_AUDIO_STATUS.SAVE_FAILED : FORGE_AUDIO_STATUS.ACCEPTED);
            try
            {
                // Parse the latest payload before every write, preserving foreign fields and refusing malformed bytes.
                var payload = Parse(_store.Read(AudioBrick.PackageId).json);
                var overrides = payload["audioPlayerOverrides"] as JObject;
                if (payload["audioPlayerOverrides"] != null && overrides == null) throw new JsonException("Audio overrides must be an object.");
                overrides = overrides ?? new JObject();
                for (int i = 0; i < 6; i++)
                {
                    string key = ((FORGE_AUDIO_CATEGORY)i).ToString();
                    var category = overrides[key] as JObject;
                    if (overrides[key] != null && category == null) throw new JsonException("Audio category must be an object.");
                    category = category ?? new JObject();
                    if (_volumeOverride[i]) category["volume"] = _volumes[i]; else category.Remove("volume");
                    if (_muteOverride[i]) category["muted"] = _muted[i]; else category.Remove("muted");
                    if (category.HasValues) overrides[key] = category; else overrides.Remove(key);
                }
                if (overrides.HasValues) payload["audioPlayerOverrides"] = overrides; else payload.Remove("audioPlayerOverrides");
                _store.SaveJson<PayloadShape>(AudioBrick.PackageId, payload.ToString(Formatting.None));
                _dirty = false; SetSaveState(FORGE_AUDIO_SAVE_STATE.SAVED);
                return new ForgeAudioResult(FORGE_AUDIO_STATUS.ACCEPTED);
            }
            catch (Exception error)
            {
                SetSaveState(FORGE_AUDIO_SAVE_STATE.FAILED);
                AudioService.LogFailure("Save player audio preferences", error);
                return new ForgeAudioResult(FORGE_AUDIO_STATUS.SAVE_FAILED, "Player audio preferences could not be saved; existing data was retained.");
            }
        }
        /// <summary>Releases only this owner's resources; repeated disposal is safe.</summary>
        public void Dispose() { CheckThread(); if (_disposed) return; if (_dirty) Flush(); _disposed = true; Changed = null; SaveStateChanged = null; }
    }
}
