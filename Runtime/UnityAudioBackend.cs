// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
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
        public bool ListenerReady => _listener && _listener.isActiveAndEnabled && _listeners.Count(item => item && item.isActiveAndEnabled) == 1;
        public Component ResolveListener(Component preferred, Component[] additional) => preferred as AudioListener ?? additional?.OfType<AudioListener>().FirstOrDefault();
        public string Validate(AudioProjectConfiguration configuration, Component listener)
        {
            string error = configuration.ValidateShared(); if (error != null) return error;
            if (!(listener is AudioListener unityListener) || !unityListener.isActiveAndEnabled) return "Assign an enabled Unity AudioListener to this backend's bootstrap binding.";
            if (configuration.DialogueDuckSnapshot) return "Unity has no FMOD snapshot equivalent. Retain the snapshot assignment and use FMOD, or explicitly clear this optional selection before choosing Unity.";
            foreach (var sound in configuration.Library.Sounds)
            {
                if (!sound.Clip) return "Assign a Unity AudioClip to '" + sound.Id + "'. Its FMOD assignment was retained and cannot be used as a clip.";
                if (!AudioValidation.Finite(sound.MinimumDistance) || !AudioValidation.Finite(sound.MaximumDistance) || sound.MinimumDistance < 0 || sound.MaximumDistance <= sound.MinimumDistance) return "Fix Unity spatial distances for '" + sound.Id + "'.";
                if (sound.Parameters.Length != 0) return "'" + sound.Id + "' has FMOD parameter defaults. Unity cannot apply these; choose FMOD or move its defaults to the separate FMOD assignment.";
                if (sound.Spatial && !(listener is AudioListener)) return "Assign a Unity AudioListener to the bootstrap binding for spatial clips.";
            }
            return null;
        }
        public Task Initialize(AudioProjectConfiguration configuration, Component listener, Transform root, CancellationToken cancellation)
        { cancellation.ThrowIfCancellationRequested(); _root = root; _preparationTimeout = configuration.PreparationTimeout; _listener = listener as AudioListener; RefreshListeners(); UnityEngine.SceneManagement.SceneManager.sceneLoaded += SceneLoaded; UnityEngine.SceneManagement.SceneManager.sceneUnloaded += SceneUnloaded; return Task.CompletedTask; }
        private void RefreshListeners() => _listeners = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude);
        private void SceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => RefreshListeners();
        private void SceneUnloaded(UnityEngine.SceneManagement.Scene scene) => RefreshListeners();
        public async Task<IDisposable> PrepareSound(AudioSoundDefinition sound, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested(); if (!sound || !sound.Clip) throw new InvalidOperationException("Assign the Unity clip before playback.");
            if (sound.Clip.loadState == AudioDataLoadState.Unloaded && !sound.Clip.LoadAudioData()) throw new InvalidOperationException("Unity rejected audio data preparation for '" + sound.Id + "'.");
            double deadline = Time.realtimeSinceStartupAsDouble + _preparationTimeout;
            while (sound.Clip.loadState == AudioDataLoadState.Loading) { cancellation.ThrowIfCancellationRequested(); if (Time.realtimeSinceStartupAsDouble > deadline) throw new TimeoutException("Unity clip preparation timed out: " + sound.Id); await Task.Yield(); }
            cancellation.ThrowIfCancellationRequested(); if (sound.Clip.loadState != AudioDataLoadState.Loaded) throw new InvalidOperationException("Unity audio data failed to prepare: " + sound.Id);
            return new NoResources();
        }
        private sealed class NoResources : IDisposable { public void Dispose() { } }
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
                host = new GameObject("audio_voice") { hideFlags = HideFlags.DontSave };
                host.transform.SetParent(_root, false);
                var source = host.AddComponent<AudioSource>(); source.playOnAwake = false;
                source.clip = sound.Clip; source.loop = sound.Loop; source.outputAudioMixerGroup = sound.Output;
                source.spatialBlend = sound.Spatial ? 1 : 0; source.minDistance = sound.MinimumDistance; source.maxDistance = sound.MaximumDistance;
                source.dopplerLevel = 0; source.volume = Mathf.Clamp01(gain * Mix(sound.Category));
                host.transform.position = request.Attachment ? request.Attachment.position : request.Position;
                var owned = new Voice(this, source, sound.Category, request.Attachment, gain);
                _voices.Add(owned); source.Play(); owned.Pause(paused); voice = owned;
                return new ForgeAudioResult(FORGE_AUDIO_STATUS.ACCEPTED);
            }
            catch (Exception error) { if (host) UnityEngine.Object.Destroy(host); return new ForgeAudioResult(FORGE_AUDIO_STATUS.NATIVE_FAILURE, error.Message); }
        }
        private float Mix(FORGE_AUDIO_CATEGORY category) => _volumes[0] * _volumes[(int)category];
        public ForgeAudioResult ReadVolume(FORGE_AUDIO_CATEGORY category, out float value)
        { value = _volumes[(int)category]; return new ForgeAudioResult(FORGE_AUDIO_STATUS.ACCEPTED); }
        public ForgeAudioResult SetVolume(FORGE_AUDIO_CATEGORY category, float value)
        { _volumes[(int)category] = value; foreach (var voice in _voices) voice.RefreshGain(); return new ForgeAudioResult(FORGE_AUDIO_STATUS.ACCEPTED); }
        public ForgeAudioResult ValidateSnapshot(AudioSoundDefinition sound) => new ForgeAudioResult(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, "Unity clips have no FMOD snapshot equivalent.");
        public ForgeAudioResult SetGlobalParameter(AudioParameterValue parameter) => new ForgeAudioResult(FORGE_AUDIO_STATUS.INVALID_PARAMETER, "Unity clips have no FMOD global parameters.");
        public string Describe() => "Unity AudioSource voices: " + _voices.Count + ". No native banks owned.";
        public void Dispose() { UnityEngine.SceneManagement.SceneManager.sceneLoaded -= SceneLoaded; UnityEngine.SceneManagement.SceneManager.sceneUnloaded -= SceneUnloaded; while (_voices.Count > 0) _voices[_voices.Count - 1].Dispose(); _root = null; _listener = null; _listeners = Array.Empty<AudioListener>(); }
        private sealed class Voice : IAudioVoice
        {
            private UnityAudioBackend _backend;
            private AudioSource _source;
            private readonly FORGE_AUDIO_CATEGORY _category;
            private readonly Transform _attachment;
            private float _gain;
            private bool _paused, _stopped;
            internal Voice(UnityAudioBackend backend, AudioSource source, FORGE_AUDIO_CATEGORY category, Transform attachment, float gain)
            { _backend = backend; _source = source; _category = category; _attachment = attachment; _gain = gain; }
            public ForgeAudioResult Poll(out bool completed)
            { if (_source && _attachment) _source.transform.position = _attachment.position; completed = _stopped || !_source || (!_paused && !_source.isPlaying && _source.clip.loadState == AudioDataLoadState.Loaded); return new ForgeAudioResult(FORGE_AUDIO_STATUS.ACCEPTED); }
            public ForgeAudioResult Stop(bool immediate) { _stopped = true; if (_source) _source.Stop(); return new ForgeAudioResult(FORGE_AUDIO_STATUS.ACCEPTED); }
            public ForgeAudioResult Pause(bool paused) { if (_source && paused != _paused) { if (paused) _source.Pause(); else _source.UnPause(); } _paused = paused; return new ForgeAudioResult(FORGE_AUDIO_STATUS.ACCEPTED); }
            internal void RefreshGain() { if (_source && _backend != null) _source.volume = Mathf.Clamp01(_gain * _backend.Mix(_category)); }
            public ForgeAudioResult SetGain(float gain) { _gain = gain; RefreshGain(); return new ForgeAudioResult(FORGE_AUDIO_STATUS.ACCEPTED); }
            public ForgeAudioResult SetParameter(AudioParameterValue parameter) => new ForgeAudioResult(FORGE_AUDIO_STATUS.INVALID_PARAMETER, "Unity clips do not expose FMOD parameters.");
            public void Dispose() { if (_source) { _source.Stop(); UnityEngine.Object.Destroy(_source.gameObject); } _source = null; _backend?._voices.Remove(this); _backend = null; }
        }
    }
}
