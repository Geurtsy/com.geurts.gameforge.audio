// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Geurts.GameForge.Audio
{
    /// <summary>Authors sound playback and local overrides for one scene owner, releasing its instances when disabled.</summary>
    [DisallowMultipleComponent, AddComponentMenu("Geurts Game Forge/Audio/Emitter")]
    public sealed class AudioEmitter : MonoBehaviour
    {
        private static readonly System.Collections.Generic.List<AudioEmitter> _registered = new System.Collections.Generic.List<AudioEmitter>();
        [ForgeSection("Sound"), BoxGroup("Sound/Values"), Required] public AudioSoundDefinition Sound;
        [ForgeSection("When"), BoxGroup("When/Values")] public bool PlayOnEnable;
        [ForgeSection("Where"), BoxGroup("Where/Values")] public bool AttachToOwner = true;
        [ForgeSection("Overrides"), BoxGroup("Overrides/Values")] public bool OverrideGain;
        [ForgeSection("Overrides"), BoxGroup("Overrides/Values"), ShowIf(nameof(OverrideGain)), Range(0, 2)] public float GainMultiplier = 1;
        [ForgeSection("Overrides"), BoxGroup("Overrides/Values")] public bool OverrideParameters;
        [ForgeSection("Overrides"), BoxGroup("Overrides/Values"), ShowIf(nameof(OverrideParameters))] public AudioParameterValue[] Parameters = System.Array.Empty<AudioParameterValue>();
        [ShowInInspector, ReadOnly, ForgeSection("Runtime"), BoxGroup("Runtime/Values")] public string LastResult { get; private set; } = "Not requested";
        [ShowInInspector, ReadOnly, ForgeSection("Runtime"), BoxGroup("Runtime/Values")] public int ActiveInstances => AudioService.Current?.CountOwner(this) ?? 0;
        [ShowInInspector, ReadOnly, ForgeSection("Runtime"), BoxGroup("Runtime/Values")] public float EffectiveLocalGain => Sound ? Sound.Gain * (OverrideGain ? GainMultiplier : 1) : 0;
        private AudioHandle _last;
        private AudioService _autoService;
        private long _autoRevision;
        /// <summary>Registers this emitter and checks whether its configured automatic playback can start.</summary>
        private void OnEnable() { _autoService = null; if (!_registered.Contains(this)) _registered.Add(this); TryAuto(AudioService.Current); }
        /// <summary>Unregisters this emitter and releases only the voices it owns.</summary>
        private void OnDisable() { _autoService = null; _registered.Remove(this); AudioService.Current?.ReleaseOwner(this); }
        /// <summary>Attempts automatic playback once for an eligible enabled emitter per ready service.</summary>
        /// <param name="service">The service to use for automatic playback.</param>
        private void TryAuto(AudioService service)
        {
            if (!Application.isPlaying || !PlayOnEnable || service?.State != FORGE_AUDIO_STATE.READY || (_autoService == service && _autoRevision == service.BindingRevision)) return;
            _autoService = service; _autoRevision = service.BindingRevision; Play();
        }
        /// <summary>Prunes destroyed emitters and offers automatic playback to the remaining enabled owners.</summary>
        /// <param name="service">The Audio service reporting readiness.</param>
        internal static void ServiceReady(AudioService service)
        { _registered.RemoveAll(item => !item); foreach (var emitter in _registered.ToArray()) if (emitter && emitter.isActiveAndEnabled) emitter.TryAuto(service); }
        /// <summary>Restores enabled emitter registrations from loaded scenes and checks automatic playback.</summary>
        /// <param name="service">The service for the restored registry.</param>
        internal static void RestoreRegistry(AudioService service)
        {
            foreach (var emitter in UnityEngine.Object.FindObjectsByType<AudioEmitter>(FindObjectsInactive.Exclude))
                if (emitter.isActiveAndEnabled && !_registered.Contains(emitter)) _registered.Add(emitter);
            ServiceReady(service);
        }
        /// <summary>Requests the configured sound with explicit local overrides and owner lifetime.</summary>
        [Button, EnableIf("@UnityEngine.Application.isPlaying")]
        public void Play()
        {
            var service = AudioService.Current;
            if (service == null) { LastResult = FORGE_AUDIO_STATUS.AUDIO_UNAVAILABLE.ToString(); return; }
            var result = service.TryPlay(Sound, new AudioPlayRequest { Owner = this, OwnerLimit = Sound && Sound.Loop ? 1 : 4, Attachment = AttachToOwner ? transform : null, HasPosition = true, Position = transform.position, EmitterGain = OverrideGain ? GainMultiplier : 1, Parameters = OverrideParameters ? Parameters : System.Array.Empty<AudioParameterValue>() }, out _last);
            LastResult = result.Status + (string.IsNullOrEmpty(result.Explanation) ? "" : ": " + result.Explanation);
        }
        /// <summary>Requests this owner's sounds to stop, retaining authored fades where supported.</summary>
        [Button, EnableIf("@UnityEngine.Application.isPlaying")]
        public void Stop() { var service = AudioService.Current; service?.StopOwner(this); LastResult = service == null ? "AUDIO_UNAVAILABLE" : "Stop requested for owned instances"; }
        /// <summary>Updates pause intent for this emitter's instances without altering scoped category pause leases.</summary>
        /// <param name="paused">Whether playback owned by this emitter should pause; other owners keep their pause intent.</param>
        public void Pause(bool paused) { var service = AudioService.Current; service?.PauseOwner(this, paused); LastResult = service == null ? "AUDIO_UNAVAILABLE" : paused ? "Owner pause requested" : "Owner resume requested"; }
    }
}
