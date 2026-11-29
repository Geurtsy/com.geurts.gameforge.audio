// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Geurts.GameForge.Audio
{
    /// <summary>Explicit menu events, no EventSystem or input bindings. Accepted one-shots survive view closure.</summary>
    [AddComponentMenu("Geurts Game Forge/Audio/Interface Binding")]
    public sealed class AudioInterfaceBinding : MonoBehaviour
    {
        [ForgeSection("Interface cues"), BoxGroup("Interface cues/Values")]
        public AudioSoundDefinition ClickSound, ConfirmSound, BackSound;
        [ForgeSection("Interface cues"), BoxGroup("Interface cues/Values")]
        public bool HoverEnabled;
        [ForgeSection("Interface cues"), BoxGroup("Interface cues/Values")]
        [ShowIf(nameof(HoverEnabled))] public AudioSoundDefinition HoverSound;
        private readonly double[] _last = { double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity };
        [ForgeSection("Runtime"), BoxGroup("Runtime/Values")]
        [ShowInInspector, ReadOnly] public string LastResult { get; private set; } = "Not requested";
        /// <summary>Submits the configured click cue with per-view repeat throttling.</summary>
        public void Click() => Play(ClickSound, 0);
        /// <summary>Submits the configured confirmation cue with per-view repeat throttling.</summary>
        public void Confirm() => Play(ConfirmSound, 1);
        /// <summary>Submits the configured back cue with per-view repeat throttling.</summary>
        public void Back() => Play(BackSound, 2);
        /// <summary>Submits the hover cue only when explicitly enabled; default hover behavior is silent.</summary>
        public void Hover() { if (HoverEnabled) Play(HoverSound, 3); }
        /// <summary>Validates and throttles a configured interface cue before requesting a service-owned one-shot.</summary>
        /// <param name="sound">The authored cue for this control action.</param>
        /// <param name="cue">The per-action throttle index.</param>
        private void Play(AudioSoundDefinition sound, int cue)
        {
            if (!AudioSourceRules.InterfaceCue(sound)) { LastResult = "INVALID_CONFIGURATION"; return; }
            double now = Time.realtimeSinceStartupAsDouble;
            if (now - _last[cue] < .05) { LastResult = "Repeat throttled"; return; }
            var result = AudioService.Current?.PlayOneShot(new ForgeAudioRequest(sound.Id)) ?? new ForgeAudioResult(FORGE_AUDIO_STATUS.AUDIO_UNAVAILABLE);
            if (result.Accepted) _last[cue] = now;
            LastResult = result.Status.ToString();
        }
    }
}
