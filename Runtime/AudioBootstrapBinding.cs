// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections.Generic;
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Geurts.GameForge.Audio
{
    /// <summary>Authored bootstrap binding selecting the Audio project and backend listener used by the God-owned runtime service.</summary>
    [DisallowMultipleComponent, AddComponentMenu("Geurts Game Forge/Audio/Bootstrap Binding")]
    public sealed class AudioBootstrapBinding : MonoBehaviour
    {
        private static readonly List<AudioBootstrapBinding> _bindings = new List<AudioBootstrapBinding>();
        [ForgeSection("Binding"), BoxGroup("Binding/Values")]
        [Required] public AudioProjectConfiguration Project;
        [ForgeSection("Binding"), BoxGroup("Binding/Values")]
        [Required, InfoBox("Select the single local listener for the selected backend. Two-dimensional sounds remain usable without one.")] public Component Listener;
        [ForgeSection("Binding"), BoxGroup("Binding/Values")]
        [Tooltip("Explicit alternative backend listeners retained when switching. Audio never creates or deletes listeners.")] public Component[] BackendListeners = System.Array.Empty<Component>();
        /// <summary>Registers the binding and attempts to attach it to the current Audio service.</summary>
        private void OnEnable()
        {
            if (!_bindings.Contains(this)) _bindings.Add(this);
            if (Application.isPlaying && AudioService.Current != null) Report(AudioService.Current.Bind(this));
        }
        /// <summary>Unregisters the binding and releases any Audio resources it owns.</summary>
        private void OnDisable() { _bindings.Remove(this); AudioService.Current?.Unbind(this); }
        // One startup discovery covers disabled domain/scene reload; normal changes use the explicit registry.
        /// <summary>Rebuilds the enabled binding registry before Audio starts a new play session.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RestoreRegistry()
        {
            foreach (var binding in UnityEngine.Object.FindObjectsByType<AudioBootstrapBinding>(FindObjectsInactive.Exclude))
                if (binding.isActiveAndEnabled && !_bindings.Contains(binding)) _bindings.Add(binding);
            var service = AudioService.Current;
            if (service != null) BindRegistered(service);
            AudioEmitter.RestoreRegistry(service);
            AudioAmbienceZone.RestoreRegistry();
        }
        /// <summary>Offers the loaded registered bindings to the newly started Audio service in order.</summary>
        /// <param name="service">The service accepting an ordinary bootstrap binding.</param>
        internal static void BindRegistered(AudioService service)
        {
            _bindings.RemoveAll(item => !item);
            foreach (var binding in _bindings) if (binding.isActiveAndEnabled) binding.Report(service.Bind(binding));
        }
        /// <summary>Reports a binding failure through shared Audio logging.</summary>
        /// <param name="result">The binding result returned by the service.</param>
        private void Report(ForgeAudioResult result)
        { if (!result.Accepted) ForgeLog.Warning(result.Status + ": " + result.Explanation, FORGE_AUDIENCE.DEVELOPER, this, "Audio"); }
    }
}
