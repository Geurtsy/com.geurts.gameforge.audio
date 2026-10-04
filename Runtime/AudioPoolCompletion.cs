// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;
namespace Geurts.GameForge.Audio
{
    /// <summary>Optional generation-bound Object Pooling cooperation using the selected Audio backend.</summary>
    public sealed class AudioPoolCompletion : MonoBehaviour, IForgePoolLifecycle, IForgePoolCompletionSource
    {
        [ForgeSection("Sound"), BoxGroup("Sound/Values")]
        [Required, Tooltip("Shared sound definition with an assignment for the selected backend.")] public AudioSoundDefinition Sound;
        [ForgeSection("Playback"), BoxGroup("Playback/Values")]
        [Tooltip("Start the selected backend only after the pool activates this lease.")] public bool PlayOnSpawn = true;
        private ForgePoolLease _lease;
        private AudioService _service;
        private AudioHandle _handle;
        private FORGE_POOL_COMPLETION_STATE _state;
        private bool _prepared, _paused;
        /// <summary>Initialization has no audio side effects.</summary>
        public void PoolInitialize() { }
        /// <summary>Releases old playback before adopting the exact new generation.</summary>
        public void PoolPrepare(ForgePoolLease lease) { Release(); _lease = lease; _prepared = lease.Epoch != Guid.Empty; _state = FORGE_POOL_COMPLETION_STATE.WAITING_TO_START; }
        /// <summary>Starts only after successful pool activation.</summary>
        public void PoolSpawned(ForgePoolLease lease) { if (PlayOnSpawn) Play(lease); }
        /// <summary>Starts a single owned voice for the active pool generation; banks must already be prepared.</summary>
        public bool Play(ForgePoolLease lease)
        {
            if (!_prepared || !lease.Equals(_lease) || (_service != null && _service.IsActive(_handle))) return false;
            _service = AudioService.Current;
            if (_service == null || BrickHost.Current == null || !BrickHost.Current.TryGet<IForgeObjectPooling>(out var pool) || !pool.TryGetInstance(lease, out var instance).Success || !instance || !transform.IsChildOf(instance.transform)) { _state = FORGE_POOL_COMPLETION_STATE.FAILED; return false; }
            var result = _service.TryPlay(Sound, new AudioPlayRequest { Owner = this, Attachment = transform, HasPosition = true, Position = transform.position, Completed = (_, reason) => { if (_prepared && lease.Equals(_lease)) _state = reason == AUDIO_COMPLETION_REASON.NATURAL ? FORGE_POOL_COMPLETION_STATE.COMPLETED : FORGE_POOL_COMPLETION_STATE.FAILED; } }, out _handle);
            _state = result.Accepted ? FORGE_POOL_COMPLETION_STATE.RUNNING : FORGE_POOL_COMPLETION_STATE.FAILED; _paused = false; return result.Accepted;
        }
        /// <summary>Changes only this current generation's pause intent.</summary>
        public bool SetPaused(ForgePoolLease lease, bool paused)
        { if (!_prepared || !lease.Equals(_lease) || _service == null || !_service.TryPause(_handle, paused).Accepted) return false; _paused = paused; return true; }
        /// <summary>Natural completion, pause, failure and waiting remain distinct.</summary>
        public FORGE_POOL_COMPLETION_STATE GetCompletion(ForgePoolLease lease)
        { if (!_prepared || !lease.Equals(_lease)) return FORGE_POOL_COMPLETION_STATE.FAILED; return _state == FORGE_POOL_COMPLETION_STATE.RUNNING && _paused ? FORGE_POOL_COMPLETION_STATE.PAUSED : _state; }
        /// <summary>Stops only this lease before returning the clone.</summary>
        public void PoolReturning(ForgePoolLease lease, FORGE_POOL_RETURN_REASON reason) { if (lease.Equals(_lease)) { _prepared = false; Release(); } }
        /// <summary>Releases the final owned voice.</summary>
        public void PoolDispose() { _prepared = false; Release(); }
        private void OnDisable() { _prepared = false; Release(); }
        private void OnDestroy() { _prepared = false; Release(); }
        private void Release() { _service?.TryStop(_handle, true); _service = null; _handle = default; _paused = false; }
    }
}
