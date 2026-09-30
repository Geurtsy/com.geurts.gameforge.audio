// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Geurts.GameForge.Audio
{
    [DisallowMultipleComponent, AddComponentMenu("Geurts Game Forge/Audio/Emitter")]
    public sealed class AudioEmitter : MonoBehaviour
    {
        private static readonly System.Collections.Generic.List<AudioEmitter> _registered = new System.Collections.Generic.List<AudioEmitter>();
        [BoxGroup("Sound"), Required] public SoundDefinition Sound;
        [BoxGroup("When")] public bool PlayOnEnable;
        [BoxGroup("Where")] public bool AttachToOwner = true;
        [FoldoutGroup("Overrides")] public bool OverrideGain;
        [FoldoutGroup("Overrides"), ShowIf(nameof(OverrideGain)), Range(0, 2)] public float GainMultiplier = 1;
        [FoldoutGroup("Overrides")] public bool OverrideParameters;
        [FoldoutGroup("Overrides"), ShowIf(nameof(OverrideParameters))] public AudioParameterValue[] Parameters = System.Array.Empty<AudioParameterValue>();
        [ShowInInspector, ReadOnly, BoxGroup("Runtime")] public string LastResult { get; private set; } = "Not requested";
        [ShowInInspector, ReadOnly, BoxGroup("Runtime")] public int ActiveInstances => AudioService.Current?.CountOwner(this) ?? 0;
        [ShowInInspector, ReadOnly, BoxGroup("Runtime")] public float EffectiveLocalGain => Sound ? Sound.Gain * (OverrideGain ? GainMultiplier : 1) : 0;
        private AudioHandle _last;
        private AudioService _autoService;
        private long _autoRevision;
        private void OnEnable() { _autoService = null; if (!_registered.Contains(this)) _registered.Add(this); TryAuto(AudioService.Current); }
        private void OnDisable() { _autoService = null; _registered.Remove(this); AudioService.Current?.ReleaseOwner(this); }
        private void TryAuto(AudioService service)
        {
            if (!Application.isPlaying || !PlayOnEnable || service?.State != FORGE_AUDIO_STATE.READY || (_autoService == service && _autoRevision == service.BindingRevision)) return;
            _autoService = service; _autoRevision = service.BindingRevision; Play();
        }
        internal static void ServiceReady(AudioService service)
        { _registered.RemoveAll(item => !item); foreach (var emitter in _registered.ToArray()) if (emitter && emitter.isActiveAndEnabled) emitter.TryAuto(service); }
        internal static void RestoreRegistry(AudioService service)
        {
            foreach (var emitter in UnityEngine.Object.FindObjectsByType<AudioEmitter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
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
        public void Pause(bool paused) { var service = AudioService.Current; service?.PauseOwner(this, paused); LastResult = service == null ? "AUDIO_UNAVAILABLE" : paused ? "Owner pause requested" : "Owner resume requested"; }
    }
}
