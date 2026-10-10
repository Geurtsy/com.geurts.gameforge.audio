// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using FMOD;
using FMOD.Studio;
using FMODUnity;
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;
using Geurts.GameForge.Audio;

namespace Geurts.GameForge.ObjectPooling.FMOD
{
    /// <summary>Owns one FMOD event instance for one pool lease. Core pooling contains no FMOD dependency.</summary>
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "Geurts.GameForge.ObjectPooling.FMOD", sourceAssembly: "Geurts.GameForge.Audio", sourceClassName: "ObjectPoolFmodCompletion")]
    public sealed class ObjectPoolFmodCompletion : MonoBehaviour, IForgePoolLifecycle, IForgePoolCompletionSource
    {
        [SerializeField, ForgeSection("Owned Playback"), BoxGroup("Owned Playback/Values", false), Tooltip("FMOD event with banks explicitly loaded by the game's existing audio setup.")]
        private EventReference _event;
        [SerializeField, ForgeSection("Owned Playback"), BoxGroup("Owned Playback/Values", false), Tooltip("Start this owned event after successful pool activation.")]
        private bool _playOnSpawn = true;
        /// <summary>Reports authored event identity without native playback or bank acquisition.</summary>
        public bool HasAuthoredEvent => !_event.IsNull;
        private EventInstance _instance;
        private FORGE_POOL_COMPLETION_STATE _state;
        private bool _owned;
        private int _startedFrame;
        private bool _prepared;
        private ForgePoolLease _lease;
        private Geurts.GameForge.Audio.AudioService _audioOwner;
        private IForgeObjectPooling _poolProvider;
        /// <summary>Initialises without native playback or automatic configuration.</summary>
        public void PoolInitialize() { }

        /// <summary>Releases prior owned playback and starts generation tracking while inactive.</summary>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        public void PoolPrepare(ForgePoolLease lease) { ReleaseOwned(); _lease = lease; _prepared = lease.Epoch != Guid.Empty; _state = FORGE_POOL_COMPLETION_STATE.WAITING_TO_START; }
        /// <summary>Starts the authored event when enabled, without loading banks or controlling unrelated audio.</summary>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        public void PoolSpawned(ForgePoolLease lease) { if (_playOnSpawn) Play(lease); }
        /// <summary>Starts one event for the exact current generation and reports API failures distinctly.</summary>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public bool Play(ForgePoolLease lease)
        {
            if (!_prepared || !lease.Equals(_lease) || _owned) return false;
            try
            {
                if (!Application.isPlaying) throw new InvalidOperationException("Pooled FMOD playback requires Play Mode.");
                var audio = Geurts.GameForge.Audio.AudioService.Current;
                if (audio == null || (!audio.FmodObjectPoolingEnabled || audio.BackendId != AudioBackends.FmodId) || BrickHost.Current == null || !BrickHost.Current.TryGet<IForgeObjectPooling>(out var pooling))
                    throw new InvalidOperationException("Enable FMOD Object Pooling in Audio setup and start the optional Object Pooling brick.");
                if (!pooling.TryGetInstance(lease, out var instance).Success || !instance || !transform.IsChildOf(instance.transform))
                    throw new InvalidOperationException("Playback requires this object's active pooling generation.");
                _audioOwner = audio; _poolProvider = pooling; audio.RegisterExternalPlayback(this, AudioStopped);
                if (_event.IsNull) throw new InvalidOperationException("Assign an FMOD event and load its banks before spawning.");
                _instance = RuntimeManager.CreateInstance(_event); _owned = _instance.isValid();
                if (!_owned) throw new InvalidOperationException("FMOD returned an invalid event instance.");
                Check(_instance.set3DAttributes(RuntimeUtils.To3DAttributes(gameObject)));
                Check(_instance.start()); _startedFrame = Time.frameCount; _state = FORGE_POOL_COMPLETION_STATE.RUNNING; return true;
            }
            catch (Exception error) { _state = FORGE_POOL_COMPLETION_STATE.FAILED; ForgeLog.Exception(error, this, "Audio.FMODPooling"); ReleaseOwned(); return false; }
        }
        /// <summary>Changes pause only for this adapter's exact current lease.</summary>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        /// <param name="paused">Caller-supplied bool input selecting the paused for this operation.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public bool SetPaused(ForgePoolLease lease, bool paused)
        {
            if (!_prepared || !lease.Equals(_lease) || !_owned || !_instance.isValid() || !OwnersAvailable()) return false;
            var result = _instance.setPaused(paused); if (result != RESULT.OK) { _state = FORGE_POOL_COMPLETION_STATE.FAILED; return false; } return true;
        }
        /// <summary>Polls validity, pause and playback separately; starting/stopping are not completed.</summary>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        /// <returns>The FORGE_POOL_COMPLETION_STATE result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public FORGE_POOL_COMPLETION_STATE GetCompletion(ForgePoolLease lease)
        {
            if (!_prepared || !lease.Equals(_lease)) return FORGE_POOL_COMPLETION_STATE.FAILED;
            if (_state == FORGE_POOL_COMPLETION_STATE.FAILED || _state == FORGE_POOL_COMPLETION_STATE.WAITING_TO_START) return _state;
            if (!OwnersAvailable()) { AudioStopped(); return FORGE_POOL_COMPLETION_STATE.FAILED; }
            if (!_owned || !_instance.isValid()) return FORGE_POOL_COMPLETION_STATE.FAILED;
            if (_instance.getPaused(out bool paused) != RESULT.OK || _instance.getPlaybackState(out PLAYBACK_STATE playback) != RESULT.OK) return FORGE_POOL_COMPLETION_STATE.FAILED;
            if (paused) return FORGE_POOL_COMPLETION_STATE.PAUSED;
            if (Time.frameCount <= _startedFrame) return FORGE_POOL_COMPLETION_STATE.RUNNING;
            return playback == PLAYBACK_STATE.STOPPED ? FORGE_POOL_COMPLETION_STATE.COMPLETED : FORGE_POOL_COMPLETION_STATE.RUNNING;
        }
        /// <summary>Forced return stops only this lease's owned event before reuse.</summary>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        /// <param name="reason">Actionable explanation returned to the caller when the requested capability cannot proceed.</param>
        public void PoolReturning(ForgePoolLease lease, FORGE_POOL_RETURN_REASON reason) { if (!lease.Equals(_lease)) return; _prepared = false; ReleaseOwned(); _state = FORGE_POOL_COMPLETION_STATE.WAITING_TO_START; }
        /// <summary>Releases outstanding owned event resources on final clone disposal.</summary>
        public void PoolDispose() { _prepared = false; ReleaseOwned(); }
        /// <summary>Releases playback when Audio stops, without returning or altering unrelated pooled objects.</summary>
        internal void AudioStopped() { _prepared = false; ReleaseOwned(); _state = FORGE_POOL_COMPLETION_STATE.FAILED; }
        private void OnDisable() { _prepared = false; ReleaseOwned(); }
        private void OnDestroy() { _prepared = false; ReleaseOwned(); }
        private void ReleaseOwned()
        {
            _audioOwner?.UnregisterExternalPlayback(this); _audioOwner = null; _poolProvider = null;
            if (!_owned) return; _owned = false;
            if (_instance.isValid())
            {
                RESULT stop = _instance.stop(global::FMOD.Studio.STOP_MODE.IMMEDIATE); RESULT release = _instance.release();
                if (stop != RESULT.OK || release != RESULT.OK) ForgeLog.Warning("FMOD pool cleanup failed: " + stop + "/" + release, FORGE_AUDIENCE.DEVELOPER, this, "Audio.FMODPooling");
            }
            _instance.clearHandle();
        }
        private bool OwnersAvailable() => _audioOwner != null && ReferenceEquals(_audioOwner, Geurts.GameForge.Audio.AudioService.Current)
            && BrickHost.Current != null && BrickHost.Current.TryGet<IForgeObjectPooling>(out var provider) && ReferenceEquals(_poolProvider, provider);
        private static void Check(RESULT result) { if (result != RESULT.OK) throw new InvalidOperationException("FMOD pool playback failed: " + result); }
    }
}
