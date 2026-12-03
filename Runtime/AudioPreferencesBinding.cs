// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Events;

namespace Geurts.GameForge.Audio
{
    /// <summary>Connect typed slider/toggle events without depending on a specific UI or settings brick.</summary>
    [AddComponentMenu("Geurts Game Forge/Audio/Preferences Binding")]
    public sealed class AudioPreferencesBinding : MonoBehaviour
    {
        [ForgeSection("Preference connection"), BoxGroup("Preference connection/Values")]
        public FORGE_AUDIO_CATEGORY Category = FORGE_AUDIO_CATEGORY.MASTER;
        [ForgeSection("Events"), BoxGroup("Events/Values")]
        public UnityEvent<float> CurrentVolume = new UnityEvent<float>();
        [ForgeSection("Events"), BoxGroup("Events/Values")]
        public UnityEvent<bool> CurrentMuted = new UnityEvent<bool>();
        [ForgeSection("Events"), BoxGroup("Events/Values")]
        public UnityEvent<bool> AvailabilityChanged = new UnityEvent<bool>();
        [ForgeSection("Runtime"), BoxGroup("Runtime/Values")]
        [ShowInInspector, ReadOnly] public bool Available => _provider != null;
        [ForgeSection("Runtime"), BoxGroup("Runtime/Values")]
        [ShowInInspector, ReadOnly] public string LastResult { get; private set; } = "Unavailable";
        private IForgeAudioPreferences _provider;
        private BrickRegistry _registry;
        private bool _hydrating;
        /// <summary>Observes God startup and shutdown and binds an already-running Audio provider.</summary>
        private void OnEnable()
        {
            BrickHost.CurrentChanged += Rebind;
            Rebind();
        }

        /// <summary>Releases stale registry subscriptions and resolves preferences from the current registry.</summary>
        private void Rebind()
        {
            var current = BrickHost.Current;
            if (_registry == current) return;

            Disconnect();
            _registry = current;
            if (_registry != null) _registry.Changed += Resolve;
            Resolve();
        }
        /// <summary>Resolves the current preference provider and refreshes availability and displayed values.</summary>
        private void Resolve()
        {
            if (_provider != null) _provider.Changed -= OnChanged;
            _provider = null;
            _registry?.TryGet(out _provider);
            if (_provider != null) _provider.Changed += OnChanged;
            AvailabilityChanged.Invoke(Available); Hydrate();
        }
        /// <summary>Refreshes the bound controls when their selected category changes.</summary>
        /// <param name="category">The updated Audio category.</param>
        private void OnChanged(FORGE_AUDIO_CATEGORY category) { if (category == Category) Hydrate(); }
        /// <summary>Publishes the current volume and mute state while blocking synchronous setter feedback.</summary>
        private void Hydrate()
        {
            if (_provider == null || !AudioValidation.Category(Category) || _hydrating) return;
            _hydrating = true;
            try { CurrentVolume.Invoke(_provider.GetVolume(Category)); CurrentMuted.Invoke(_provider.GetMuted(Category)); }
            finally { _hydrating = false; }
        }
        /// <summary>Validates and applies an ordinary player volume preference; persistence status remains separately observable.</summary>
        /// <param name="value">The float value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        public void SetVolume(float value) { if (!_hydrating) LastResult = _provider?.SetVolume(Category, value).Status.ToString() ?? "AUDIO_UNAVAILABLE"; }
        /// <summary>Applies a separate player mute flag while retaining the chosen volume.</summary>
        /// <param name="value">The bool value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        public void SetMuted(bool value) { if (!_hydrating) LastResult = _provider?.SetMuted(Category, value).Status.ToString() ?? "AUDIO_UNAVAILABLE"; }
        /// <summary>Removes Audio player overrides so current project defaults apply; source assets remain unchanged.</summary>
        public void ResetPreferences() { LastResult = _provider?.ResetPreferences().Status.ToString() ?? "AUDIO_UNAVAILABLE"; }
        /// <summary>Explicitly flushes this player's accepted Audio preferences and reports the result.</summary>
        public void Save() { LastResult = _provider?.Flush().Status.ToString() ?? "AUDIO_UNAVAILABLE"; }
        /// <summary>Detaches this Audio preferences binding when the component is disabled.</summary>
        private void OnDisable()
        {
            BrickHost.CurrentChanged -= Rebind;
            Disconnect();
        }

        /// <summary>Releases current registry and preference subscriptions and clears the provider.</summary>
        private void Disconnect()
        {
            if (_registry != null) _registry.Changed -= Resolve;
            if (_provider != null) _provider.Changed -= OnChanged;
            _provider = null;
            _registry = null;
        }
    }
}
