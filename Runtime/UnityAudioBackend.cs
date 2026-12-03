// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.God;
using UnityEngine;

namespace Geurts.GameForge.Audio
{
    /// <summary>Clip playback scoped to the bootstrap scene; never changes global listener or mixer state.</summary>
    internal sealed class UnityAudioBackend : IAudioBackend
    {
        private Transform _root;
        private AudioListener _listener;
        private AudioListener[] _listeners = Array.Empty<AudioListener>();
        private float _preparationTimeout;
        private readonly float[] _volumes = { 1, 1, 1, 1, 1, 1 };
        private readonly List<Voice> _voices = new List<Voice>();
        public string Id => AudioBackends.UnityId;
        public string Limitations => "Unity uses AudioClips, AudioSource spatial falloff and optional authored mixer routing. FMOD banks, events, parameters and snapshots are unsupported. Stop has no authored FMOD fade; local gains above one clamp to one. Edit Mode audition uses Unity's clip Inspector; runtime audition requires Play Mode.";
        public int BankCount => 0;
        /// <summary>Checks the selected listener and confirms exactly one active listener in the loaded inventory.</summary>
        public bool ListenerReady
        {
            get
            {
                if (!_listener || !_listener.isActiveAndEnabled)
                    return false;

                // Read live state so enablement changes take effect even when the loaded scene inventory is stable.
                bool foundSelectedListener = false;
                foreach (var listener in _listeners)
                {
                    if (listener == _listener)
                        foundSelectedListener = true;
                    else if (listener && listener.isActiveAndEnabled)
                        return false;
                }
                return foundSelectedListener;
            }
        }
        /// <summary>Selects the authored Unity listener from the preferred and alternate bindings.</summary>
        /// <param name="preferred">The primary listener assigned to the binding.</param>
        /// <param name="additional">Alternative backend listeners assigned to the binding.</param>
        /// <returns>The selected Unity AudioListener, or null when unassigned.</returns>
        public Component ResolveListener(Component preferred, Component[] additional) => preferred as AudioListener ?? additional?.OfType<AudioListener>().FirstOrDefault();
        /// <summary>Returns the first source or listener issue for the selected Unity configuration.</summary>
        /// <param name="configuration">The authored Audio project configuration.</param>
        /// <param name="listener">The listener resolved by the Unity backend.</param>
        /// <returns>The first actionable issue, or null when valid.</returns>
        public string Validate(AudioProjectConfiguration configuration, Component listener) => AudioSourceRules.First(AudioSourceRules.Unity(configuration, listener));
        /// <summary>Binds the owned playback root and refreshes listeners while its scenes remain loaded.</summary>
        /// <param name="configuration">The validated Unity Audio configuration.</param>
        /// <param name="listener">The selected Unity listener.</param>
        /// <param name="root">The transform owning this backend's voice objects.</param>
        /// <param name="cancellation">The binding lifetime token.</param>
        /// <returns>The completed task after synchronous initialization.</returns>
        public Task Initialize(AudioProjectConfiguration configuration, Component listener, Transform root, CancellationToken cancellation)
        { cancellation.ThrowIfCancellationRequested(); _root = root; _preparationTimeout = configuration.PreparationTimeout; _listener = listener as AudioListener; RefreshListeners(); UnityEngine.SceneManagement.SceneManager.sceneLoaded += SceneLoaded; UnityEngine.SceneManagement.SceneManager.sceneUnloaded += SceneUnloaded; return Task.CompletedTask; }
        /// <summary>Includes dormant scene listeners so later activation participates in spatial readiness.</summary>
        private void RefreshListeners() => _listeners = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include);
        /// <summary>Refreshes listener inventory after a scene adds AudioListeners.</summary>
        /// <param name="scene">The loaded scene.</param>
        /// <param name="mode">The mode used to load the scene.</param>
        private void SceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => RefreshListeners();
        /// <summary>Refreshes listener inventory after a scene removes AudioListeners.</summary>
        /// <param name="scene">The unloaded scene.</param>
        private void SceneUnloaded(UnityEngine.SceneManagement.Scene scene) => RefreshListeners();
        /// <summary>Loads the assigned Unity clip and waits up to the configured timeout for usable audio data.</summary>
        /// <param name="sound">The authored Unity sound containing a clip.</param>
        /// <param name="cancellation">The preparation lifetime token.</param>
        /// <returns>A disposable preparation interest for the loaded clip.</returns>
        public async Task<IDisposable> PrepareSound(AudioSoundDefinition sound, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested(); if (!sound || !sound.Clip) throw new InvalidOperationException("Assign the Unity clip before playback.");
            if (sound.Clip.loadState == AudioDataLoadState.Unloaded && !sound.Clip.LoadAudioData()) throw new InvalidOperationException("Unity rejected audio data preparation for '" + sound.Id + "'.");
            double deadline = Time.realtimeSinceStartupAsDouble + _preparationTimeout;
            while (sound.Clip.loadState == AudioDataLoadState.Loading) { cancellation.ThrowIfCancellationRequested(); if (Time.realtimeSinceStartupAsDouble > deadline) throw new TimeoutException("Unity clip preparation timed out: " + sound.Id); await Task.Yield(); }
            cancellation.ThrowIfCancellationRequested(); if (sound.Clip.loadState != AudioDataLoadState.Loaded) throw new InvalidOperationException("Unity audio data failed to prepare: " + sound.Id);
            return NoResources.Instance;
        }
        /// <summary>Represents a completed Unity clip preparation that acquires no releasable native bank.</summary>
        private sealed class NoResources : IDisposable
        {
            internal static readonly NoResources Instance = new NoResources();

            /// <summary>Creates the shared completion token for preparations without native resources.</summary>
            private NoResources() { }

            /// <summary>Ends a preparation interest with no native bank to release.</summary>
            public void Dispose() { }
        }
        /// <summary>Configures and starts one backend-owned AudioSource for the validated Unity clip.</summary>
        /// <param name="sound">The authored Unity clip and playback settings.</param>
        /// <param name="request">The owning playback request and attachment.</param>
        /// <param name="gain">The temporary voice gain before category mixing.</param>
        /// <param name="paused">Whether the voice should start paused.</param>
        /// <param name="voice">Receives the native voice owner when accepted.</param>
        /// <returns>The admission result or the reason playback could not start.</returns>
        public ForgeAudioResult Play(AudioSoundDefinition sound, AudioPlayRequest request, float gain, bool paused, out IAudioVoice voice)
        {
            voice = null;
            if (!sound.Clip) return new ForgeAudioResult(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, "This sound has no Unity clip assignment.");
            if (request.Parameters == null || request.Parameters.Length != 0 || sound.Parameters.Length != 0) return new ForgeAudioResult(FORGE_AUDIO_STATUS.INVALID_PARAMETER, "Unity clips do not expose FMOD event parameters.");
            if (sound.Clip.loadState == AudioDataLoadState.Failed) return new ForgeAudioResult(FORGE_AUDIO_STATUS.NATIVE_FAILURE, "Unity could not load this clip's audio data.");
            if (sound.Clip.loadState != AudioDataLoadState.Loaded) return new ForgeAudioResult(FORGE_AUDIO_STATUS.AUDIO_NOT_READY, "PrepareSoundAsync must finish loading this Unity clip before playback.");
            GameObject host = null;
            try
            {
                host = new GameObject("AUD_Audio_Voice") { hideFlags = HideFlags.DontSave };
                Transform voiceTransform = host.transform;
                voiceTransform.SetParent(_root, false);
                var source = host.AddComponent<AudioSource>(); source.playOnAwake = false;
                source.clip = sound.Clip; source.loop = sound.Loop; source.outputAudioMixerGroup = sound.Output;
                source.spatialBlend = sound.Spatial ? 1 : 0; source.minDistance = sound.MinimumDistance; source.maxDistance = sound.MaximumDistance;
                source.dopplerLevel = 0; source.volume = Mathf.Clamp01(gain * Mix(sound.Category));
                Vector3 position = request.Attachment ? request.Attachment.position : request.Position;
                voiceTransform.position = position;
                var owned = new Voice(this, source, voiceTransform, sound.Category, request.Attachment, position, gain);
                _voices.Add(owned); source.Play(); owned.Pause(paused); voice = owned;
                return new ForgeAudioResult(FORGE_AUDIO_STATUS.ACCEPTED);
            }
            catch (Exception error) { if (host) UnityEngine.Object.Destroy(host); return new ForgeAudioResult(FORGE_AUDIO_STATUS.NATIVE_FAILURE, error.Message); }
        }
        /// <summary>Computes the master and category gain product for a voice.</summary>
        /// <param name="category">The voice's content category.</param>
        /// <returns>The product of the two owned gains.</returns>
        private float Mix(FORGE_AUDIO_CATEGORY category) => _volumes[0] * _volumes[(int)category];
        /// <summary>Reads the backend's current category base gain.</summary>
        /// <param name="category">The category to read.</param>
        /// <param name="value">Receives the selected normalized gain.</param>
        /// <returns>The successful gain read result.</returns>
        public ForgeAudioResult ReadVolume(FORGE_AUDIO_CATEGORY category, out float value)
        { value = _volumes[(int)category]; return new ForgeAudioResult(FORGE_AUDIO_STATUS.ACCEPTED); }
        /// <summary>Writes an owned category gain and refreshes voices that use it.</summary>
        /// <param name="category">The category to change.</param>
        /// <param name="value">The normalized base gain.</param>
        /// <returns>The successful gain update result.</returns>
        public ForgeAudioResult SetVolume(FORGE_AUDIO_CATEGORY category, float value)
        {
            _volumes[(int)category] = value;
            foreach (var voice in _voices)
                if (category == FORGE_AUDIO_CATEGORY.MASTER || voice.Category == category)
                    voice.RefreshGain();
            return new ForgeAudioResult(FORGE_AUDIO_STATUS.ACCEPTED);
        }
        /// <summary>Reports the Unity backend's unsupported snapshot operation without creating playback.</summary>
        /// <param name="sound">The authored snapshot definition supplied by the caller.</param>
        /// <returns>The unsupported snapshot result.</returns>
        public ForgeAudioResult ValidateSnapshot(AudioSoundDefinition sound) => new ForgeAudioResult(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, "Unity clips have no FMOD snapshot equivalent.");
        /// <summary>Rejects a global native event parameter on the built-in Unity backend.</summary>
        /// <param name="parameter">The native parameter request.</param>
        /// <returns>The unsupported parameter result.</returns>
        public ForgeAudioResult SetGlobalParameter(AudioParameterValue parameter) => new ForgeAudioResult(FORGE_AUDIO_STATUS.INVALID_PARAMETER, "Unity clips have no FMOD global parameters.");
        /// <summary>Reports the count of owned Unity AudioSources and the absence of native bank ownership.</summary>
        /// <returns>The read-only backend description.</returns>
        public string Describe() => "Unity AudioSource voices: " + _voices.Count + ". No native banks owned.";
        /// <summary>Withdraws scene listeners and disposes all AudioSources owned by this backend.</summary>
        public void Dispose() { UnityEngine.SceneManagement.SceneManager.sceneLoaded -= SceneLoaded; UnityEngine.SceneManagement.SceneManager.sceneUnloaded -= SceneUnloaded; while (_voices.Count > 0) _voices[_voices.Count - 1].Dispose(); _root = null; _listener = null; _listeners = Array.Empty<AudioListener>(); }
        /// <summary>Owns one Unity AudioSource and applies its pose, gain, pause and cleanup policy.</summary>
        private sealed class Voice : IAudioVoice
        {
            private UnityAudioBackend _backend;
            private AudioSource _source;
            /// <summary>The category used by this voice's mix.</summary>
            internal FORGE_AUDIO_CATEGORY Category { get; }
            private readonly Transform _voiceTransform;
            private readonly Transform _attachment;
            private Vector3 _lastAttachmentPosition;
            private float _gain;
            private bool _paused, _stopped;
            /// <summary>Retains the AudioSource, mix category, attachment and gain for one owned voice.</summary>
            /// <param name="backend">The backend that tracks this voice.</param>
            /// <param name="source">The Unity AudioSource owned by the voice.</param>
            /// <param name="voiceTransform">The owned source transform cached at admission.</param>
            /// <param name="category">The content category used to compute its mix gain.</param>
            /// <param name="attachment">The optional transform the voice follows.</param>
            /// <param name="position">The world position assigned at admission.</param>
            /// <param name="gain">The temporary voice gain before mixing.</param>
            internal Voice(UnityAudioBackend backend, AudioSource source, Transform voiceTransform, FORGE_AUDIO_CATEGORY category,
                Transform attachment, Vector3 position, float gain)
            {
                _backend = backend; _source = source; _voiceTransform = voiceTransform;
                Category = category; _attachment = attachment; _lastAttachmentPosition = position; _gain = gain;
            }
            /// <summary>Updates the voice attachment position and reports whether the source finished or stopped.</summary>
            /// <param name="completed">Receives whether playback is finished.</param>
            /// <returns>The successful polling result.</returns>
            public ForgeAudioResult Poll(out bool completed)
            {
                if (_source && _attachment)
                {
                    Vector3 position = _attachment.position;
                    // A stationary attachment may still need correction if the voice or its parent moved.
                    if (!_lastAttachmentPosition.Equals(position) || !_voiceTransform.position.Equals(position))
                    {
                        _voiceTransform.position = position;
                        _lastAttachmentPosition = position;
                    }
                }
                completed = _stopped || !_source || (!_paused && !_source.isPlaying && _source.clip.loadState == AudioDataLoadState.Loaded);
                return new ForgeAudioResult(FORGE_AUDIO_STATUS.ACCEPTED);
            }
            /// <summary>Stops the owned AudioSource and marks the voice finished.</summary>
            /// <param name="immediate">The common backend stop flag. Unity stops immediately either way.</param>
            /// <returns>The successful stop result.</returns>
            public ForgeAudioResult Stop(bool immediate) { _stopped = true; if (_source) _source.Stop(); return new ForgeAudioResult(FORGE_AUDIO_STATUS.ACCEPTED); }
            /// <summary>Applies or releases an owned AudioSource pause when the requested state changes.</summary>
            /// <param name="paused">Whether playback should be paused.</param>
            /// <returns>The successful pause update result.</returns>
            public ForgeAudioResult Pause(bool paused) { if (paused != _paused && _source) { if (paused) _source.Pause(); else _source.UnPause(); } _paused = paused; return new ForgeAudioResult(FORGE_AUDIO_STATUS.ACCEPTED); }
            /// <summary>Applies the current voice gain and backend mix to the owned AudioSource.</summary>
            internal void RefreshGain() { if (_source && _backend != null) _source.volume = Mathf.Clamp01(_gain * _backend.Mix(Category)); }
            /// <summary>Updates the temporary voice gain and refreshes the mixed source volume.</summary>
            /// <param name="gain">The new voice gain before category mixing.</param>
            /// <returns>The successful gain update result.</returns>
            public ForgeAudioResult SetGain(float gain) { _gain = gain; RefreshGain(); return new ForgeAudioResult(FORGE_AUDIO_STATUS.ACCEPTED); }
            /// <summary>Rejects a native event parameter on a built-in Unity clip voice.</summary>
            /// <param name="parameter">The native parameter the caller attempted to change.</param>
            /// <returns>The unsupported parameter result.</returns>
            public ForgeAudioResult SetParameter(AudioParameterValue parameter) => new ForgeAudioResult(FORGE_AUDIO_STATUS.INVALID_PARAMETER, "Unity clips do not expose FMOD parameters.");
            /// <summary>Stops and destroys this owned AudioSource and removes the voice from its backend inventory.</summary>
            public void Dispose() { if (_source) { _source.Stop(); UnityEngine.Object.Destroy(_source.gameObject); } _source = null; _backend?._voices.Remove(this); _backend = null; }
        }
    }
}
