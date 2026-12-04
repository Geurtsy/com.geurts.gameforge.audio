// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Geurts.GameForge.Audio
{
    /// <summary>Listener-only zone selection with counted colliders and deterministic ordinal ties.</summary>
    [DisallowMultipleComponent, AddComponentMenu("Geurts Game Forge/Audio/Ambience Zone")]
    public sealed class AudioAmbienceZone : MonoBehaviour
    {
        private static readonly List<AudioAmbienceZone> _zones = new List<AudioAmbienceZone>();
        private static AudioService _lastService;
        private static AudioSoundDefinition _desired;
        private readonly HashSet<Collider> _colliders = new HashSet<Collider>();
        [ForgeSection("Zone"), BoxGroup("Zone/Values")]
        [Required] public string ZoneId;
        [ForgeSection("Zone"), BoxGroup("Zone/Values")]
        public int Priority;
        [ForgeSection("Sound"), BoxGroup("Sound/Values")]
        [Required] public AudioSoundDefinition Ambience;
        [ForgeSection("Runtime"), BoxGroup("Runtime/Values")]
        [ShowInInspector, ReadOnly] public int ListenerColliderCount { get; private set; }
        /// <summary>Registers a uniquely identified ambience zone and refreshes the listener's selection.</summary>
        private void OnEnable()
        {
            _zones.RemoveAll(zone => !zone);
            if (!AudioSourceRules.ZoneIdentity(ZoneId) || _zones.Exists(zone => zone != this && zone.ZoneId == ZoneId))
            { ForgeLog.Warning("Audio ambience zone needs a unique, nonblank ordinal ID.", FORGE_AUDIENCE.DEVELOPER, this, "Audio"); return; }
            if (!_zones.Contains(this)) _zones.Add(this);
            RefreshDesired();
        }
        /// <summary>Removes the zone, clears its collider occupancy and updates the selected ambience.</summary>
        private void OnDisable() { _zones.Remove(this); _colliders.Clear(); ListenerColliderCount = 0; RefreshDesired(); }
        /// <summary>Tracks an entering collider and reevaluates the listener's zone selection.</summary>
        /// <param name="other">The collider entering this zone.</param>
        private void OnTriggerEnter(Collider other) { _colliders.Add(other); RefreshDesired(); }
        /// <summary>Removes an exiting collider and reevaluates the listener's zone selection.</summary>
        /// <param name="other">The collider leaving this zone.</param>
        private void OnTriggerExit(Collider other) { _colliders.Remove(other); RefreshDesired(); }
        /// <summary>Restores enabled scene zones after a play session starts without a domain reload.</summary>
        internal static void RestoreRegistry()
        {
            _zones.RemoveAll(zone => !zone || !zone.isActiveAndEnabled);
            foreach (var zone in UnityEngine.Object.FindObjectsByType<AudioAmbienceZone>(FindObjectsInactive.Exclude))
                if (zone.isActiveAndEnabled && !_zones.Contains(zone)) zone.OnEnable();
            _lastService = null; _desired = null; RefreshDesired();
        }
        /// <summary>Selects the valid listener zone by priority and ID, falling back to the bound project's default ambience.</summary>
        internal static void RefreshDesired()
        {
            var service = AudioService.Current;
            if (service == null || service.State != FORGE_AUDIO_STATE.READY || service.Ambience == null) { _lastService = null; _desired = null; return; }
            AudioAmbienceZone selected = null;
            foreach (var zone in _zones)
            {
                if (!zone) continue;
                // Zones with no contacts can skip the engine enablement check when their count is already settled.
                if (zone.ListenerColliderCount == 0 && zone._colliders.Count == 0) continue;
                if (!zone.isActiveAndEnabled) continue;
                zone.ListenerColliderCount = 0;
                foreach (var collider in zone._colliders) if (collider && collider.enabled && collider.gameObject.activeInHierarchy && service.MatchesListener(collider.transform)) zone.ListenerColliderCount++;
                if (zone.ListenerColliderCount == 0 || !zone.Ambience) continue;
                if (selected == null || zone.Priority > selected.Priority || (zone.Priority == selected.Priority && StringComparer.Ordinal.Compare(zone.ZoneId, selected.ZoneId) < 0)) selected = zone;
            }
            var next = selected ? selected.Ambience : service.Project.DefaultAmbience;
            if (service == _lastService && next == _desired) return;
            _lastService = service; _desired = next;
            if (next) Observe(service, next); else service.Ambience.Stop();
        }
        /// <summary>Observes the requested ambience transition and reports non-cancellation failures.</summary>
        /// <param name="service">The service that owns the ambience controller.</param>
        /// <param name="sound">The selected ambience cue.</param>
        private static async void Observe(AudioService service, AudioSoundDefinition sound)
        {
            var result = await service.Ambience.Play(sound);
            if (!result.Accepted && result.Status != FORGE_AUDIO_STATUS.CANCELLED) ForgeLog.Warning("Ambience: " + result.Status + ". " + result.Explanation, FORGE_AUDIENCE.DEVELOPER, sound, "Audio");
        }
        /// <summary>Clears the last ambience selection when its owning service stops.</summary>
        /// <param name="service">The stopped service.</param>
        internal static void ServiceStopped(AudioService service) { if (_lastService == service) { _lastService = null; _desired = null; } }
    }
}
