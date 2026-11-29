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
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        public void PoolPrepare(ForgePoolLease lease) { Release(); _lease = lease; _prepared = lease.Epoch != Guid.Empty; _state = FORGE_POOL_COMPLETION_STATE.WAITING_TO_START; }
        /// <summary>Starts only after successful pool activation.</summary>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        public void PoolSpawned(ForgePoolLease lease) { if (PlayOnSpawn) Play(lease); }
        /// <summary>Starts a single owned voice for the active pool generation; banks must already be prepared.</summary>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public bool Play(ForgePoolLease lease)
        {
            if (!_prepared || !lease.Equals(_lease) || (_service != null && _service.IsActive(_handle))) return false;
            _service = AudioService.Current;
            if (_service == null || BrickHost.Current == null || !BrickHost.Current.TryGet<IForgeObjectPooling>(out var pool) || !pool.TryGetInstance(lease, out var instance).Success || !instance || !transform.IsChildOf(instance.transform)) { _state = FORGE_POOL_COMPLETION_STATE.FAILED; return false; }
            var result = _service.TryPlay(Sound, new AudioPlayRequest { Owner = this, Attachment = transform, HasPosition = true, Position = transform.position, Completed = (_, reason) => { if (_prepared && lease.Equals(_lease)) _state = reason == AUDIO_COMPLETION_REASON.NATURAL ? FORGE_POOL_COMPLETION_STATE.COMPLETED : FORGE_POOL_COMPLETION_STATE.FAILED; } }, out _handle);
            _state = result.Accepted ? FORGE_POOL_COMPLETION_STATE.RUNNING : FORGE_POOL_COMPLETION_STATE.FAILED; _paused = false; return result.Accepted;
        }
        /// <summary>Changes only this current generation's pause intent.</summary>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        /// <param name="paused">Caller-supplied bool input selecting the paused for this operation.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public bool SetPaused(ForgePoolLease lease, bool paused)
        { if (!_prepared || !lease.Equals(_lease) || _service == null || !_service.TryPause(_handle, paused).Accepted) return false; _paused = paused; return true; }
        /// <summary>Natural completion, pause, failure and waiting remain distinct.</summary>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        /// <returns>The FORGE_POOL_COMPLETION_STATE result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public FORGE_POOL_COMPLETION_STATE GetCompletion(ForgePoolLease lease)
        { if (!_prepared || !lease.Equals(_lease)) return FORGE_POOL_COMPLETION_STATE.FAILED; return _state == FORGE_POOL_COMPLETION_STATE.RUNNING && _paused ? FORGE_POOL_COMPLETION_STATE.PAUSED : _state; }
        /// <summary>Stops only this lease before returning the clone.</summary>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        /// <param name="reason">Actionable explanation returned to the caller when the requested capability cannot proceed.</param>
        public void PoolReturning(ForgePoolLease lease, FORGE_POOL_RETURN_REASON reason) { if (lease.Equals(_lease)) { _prepared = false; Release(); } }
        /// <summary>Releases the final owned voice.</summary>
        public void PoolDispose() { _prepared = false; Release(); }
        /// <summary>Invalidates the pool completion lease and releases owned playback when disabled.</summary>
        private void OnDisable() { _prepared = false; Release(); }
        /// <summary>Invalidates the pool completion lease and releases owned playback when destroyed.</summary>
        private void OnDestroy() { _prepared = false; Release(); }
        /// <summary>Immediately stops the current owned voice and clears playback and pause state.</summary>
        private void Release() { _service?.TryStop(_handle, true); _service = null; _handle = default; _paused = false; }
    }
}
