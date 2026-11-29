// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.God;
using UnityEngine;

namespace Geurts.GameForge.Audio
{
    /// <summary>Bounded two-instance transition. Only the most recent unstarted replacement remains pending.</summary>
    public sealed class AudioLayerController
    {
        private readonly AudioService _service;
        private readonly UnityEngine.Object _owner;
        private readonly FORGE_AUDIO_CATEGORY _category;
        private readonly float _duration;
        private CancellationTokenSource _pending;
        private AudioHandle _current, _outgoing;
        private AudioSoundDefinition _cue;
        private float _progress = 1;
        private float _outgoingGain = 1;
        public AudioSoundDefinition CurrentCue => _cue;
        public bool Transitioning => _progress < 1;
        /// <summary>Initializes the bounded two-voice transition controller for one content category.</summary>
        /// <param name="service">The Audio service managing both handles.</param>
        /// <param name="owner">The lifetime owner of the layer voices.</param>
        /// <param name="category">The accepted content category.</param>
        /// <param name="duration">The gain transition duration in seconds.</param>
        internal AudioLayerController(AudioService service, UnityEngine.Object owner, FORGE_AUDIO_CATEGORY category, float duration)
        { this._service = service; this._owner = owner; this._category = category; this._duration = duration; }

        /// <summary>Prepares before replacement. Failure keeps the current valid cue; identical cues do not restart.</summary>
        /// <param name="sound">Caller-supplied AudioSoundDefinition input selecting the sound for this operation.</param>
        /// <param name="cancellation">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <param name="authoredTransition">Caller-supplied bool input selecting the authored transition for this operation.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public async Task<ForgeAudioResult> Play(AudioSoundDefinition sound, CancellationToken cancellation = default, bool authoredTransition = false)
        {
            _service.CheckThread();
            if (!sound || sound.Category != _category || sound.Spatial) return new ForgeAudioResult(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, "Choose a two-dimensional cue in this controller's category.");
            _pending?.Cancel();
            if (_cue == sound && _service.IsActive(_current)) return new ForgeAudioResult(FORGE_AUDIO_STATUS.ACCEPTED);
            var request = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            _pending = request;
            IDisposable preparation = null;
            try
            {
                while (Transitioning || _service.IsActive(_outgoing)) { request.Token.ThrowIfCancellationRequested(); await Task.Yield(); }
                preparation = await _service.PrepareSoundAsync(sound, request.Token);
                request.Token.ThrowIfCancellationRequested();
                var result = _service.TryPlay(sound, new AudioPlayRequest { Owner = _owner, OwnerLimit = 256, Persistent = true, Envelope = authoredTransition ? 1 : 0 }, out var next);
                if (!result.Accepted) return result;
                _outgoing = _current; _current = next; _cue = sound; _progress = 0; _outgoingGain = 1;
                if (authoredTransition) { _progress = 1; _service.TryStop(_outgoing); }
                return result;
            }
            catch (OperationCanceledException) { return new ForgeAudioResult(FORGE_AUDIO_STATUS.CANCELLED); }
            catch (Exception error) { return new ForgeAudioResult(FORGE_AUDIO_STATUS.BANK_LOAD_FAILED, error.Message); }
            finally { preparation?.Dispose(); if (_pending == request) _pending = null; request.Dispose(); }
        }
        /// <summary>Advances the equal-power gain transition and releases the outgoing voice at completion.</summary>
        /// <param name="deltaTime">Elapsed unscaled time in seconds.</param>
        internal void Tick(float deltaTime)
        {
            if (_progress >= 1) return;
            _progress = Mathf.Min(1, _progress + deltaTime / _duration);
            _service.SetEnvelope(_current, Mathf.Sin(_progress * Mathf.PI * .5f));
            _service.SetEnvelope(_outgoing, _outgoingGain * Mathf.Cos(_progress * Mathf.PI * .5f));
            if (_progress >= 1) { _service.TryStop(_outgoing, true); _outgoing = default; }
        }
        /// <summary>Requests this owner's sounds to stop, retaining authored fades where supported.</summary>
        public void Stop()
        {
            _service.CheckThread(); _pending?.Cancel(); _pending = null;
            if (!_service.IsActive(_current)) { _current = default; _cue = null; return; }
            _outgoingGain = _progress < 1 ? Mathf.Sin(_progress * Mathf.PI * .5f) : 1;
            _service.TryStop(_outgoing, true); _outgoing = _current; _current = default; _cue = null; _progress = 0;
        }
        /// <summary>Cancels pending preparation, stops owned voices and resets the layer to idle.</summary>
        internal void Reset()
        {
            _pending?.Cancel(); _pending = null;
            _service.TryStop(_current, true); _service.TryStop(_outgoing, true);
            _current = default; _outgoing = default; _cue = null; _progress = 1;
        }
        /// <summary>Updates a validated local parameter on the current cue and reports stale or invalid requests.</summary>
        /// <param name="name">Caller-supplied string input selecting the name for this operation.</param>
        /// <param name="value">The float value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public ForgeAudioResult SetParameter(string name, float value) => _service.TrySetParameter(_current, name, value);
    }

    /// <summary>Persistent music presentation owned by Audio, independent of gameplay scene lifetime.</summary>
    public sealed class MusicController
    {
        private readonly AudioLayerController _layers;
        public AudioSoundDefinition CurrentCue => _layers.CurrentCue;
        /// <summary>Creates the music layer using the service's owned playback and its default crossfade duration.</summary>
        /// <param name="service">The Audio service managing music handles.</param>
        /// <param name="owner">The lifetime owner of the music layer.</param>
        internal MusicController(AudioService service, UnityEngine.Object owner) { _layers = new AudioLayerController(service, owner, FORGE_AUDIO_CATEGORY.MUSIC, 1.5f); }
        /// <summary>Prepares a music cue before replacing the current cue; repeating the current cue does not restart it.</summary>
        /// <param name="cue">Caller-supplied AudioSoundDefinition input selecting the cue for this operation.</param>
        /// <param name="cancellation">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public Task<ForgeAudioResult> PlayCue(AudioSoundDefinition cue, CancellationToken cancellation = default) => _layers.Play(cue, cancellation);
        /// <summary>Opt out of wrapper fades when FMOD owns the event transition envelopes.</summary>
        /// <param name="cue">Caller-supplied AudioSoundDefinition input selecting the cue for this operation.</param>
        /// <param name="authoredTransition">Caller-supplied bool input selecting the authored transition for this operation.</param>
        /// <param name="cancellation">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public Task<ForgeAudioResult> PlayCue(AudioSoundDefinition cue, bool authoredTransition, CancellationToken cancellation = default) => _layers.Play(cue, cancellation, authoredTransition);
        /// <summary>Updates an explicitly named authored intensity parameter rather than inventing a parameter.</summary>
        /// <param name="parameter">Caller-supplied string input selecting the parameter for this operation.</param>
        /// <param name="value">The float value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public ForgeAudioResult SetIntensity(string parameter, float value) => _layers.SetParameter(parameter, value);
        /// <summary>Requests this owner's sounds to stop, retaining authored fades where supported.</summary>
        public void Stop() => _layers.Stop();
        /// <summary>Advances the backing music layer transition.</summary>
        /// <param name="deltaTime">Elapsed unscaled time in seconds.</param>
        internal void Tick(float deltaTime) => _layers.Tick(deltaTime);
        /// <summary>Cancels the pending music cue and releases both owned layer voices.</summary>
        internal void Reset() => _layers.Reset();
    }
}
