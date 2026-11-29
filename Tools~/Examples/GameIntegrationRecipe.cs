// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.Audio;
using UnityEngine;
namespace Geurts.GameForge.Examples
{
    /// <summary>Owns one prepared voice without owning or replacing the bootstrap Audio service.</summary>
    public sealed class GameSoundVoice : IDisposable
    {
        private AudioService _service;
        /// <summary>The immutable voice identity; do not substitute a newer voice's handle during cleanup.</summary>
        public AudioHandle Handle { get; }
        /// <summary>Retains the service and the exact voice handle released on disposal.</summary>
        /// <param name="service">The owning Audio service.</param>
        /// <param name="handle">The active voice admitted by that service.</param>
        private GameSoundVoice(AudioService service, AudioHandle handle) { this._service = service; Handle = handle; }
        /// <summary>Prepares on the Unity thread, plays once and releases temporary preparation ownership.</summary>
        /// <param name="service">Ready AudioService.Current, bound to the authored bootstrap.</param>
        /// <param name="sound">Validated sound from that service's library.</param>
        /// <param name="owner">Game object or component responsible for this voice.</param>
        /// <param name="cancellation">Cancels preparation before voice ownership is handed to the caller.</param>
        /// <returns>A voice to retain and dispose at the caller's lifecycle boundary.</returns>
        public static async Task<GameSoundVoice> PlayAsync(AudioService service, AudioSoundDefinition sound,
            UnityEngine.Object owner, CancellationToken cancellation = default)
        {
            if (service == null) throw new InvalidOperationException("Enable and bind Audio before playback.");
            if (!sound || !owner) throw new ArgumentException("Assign an authored sound and a live owner.");
            cancellation.ThrowIfCancellationRequested();
            using (await service.PrepareSoundAsync(sound, cancellation))
            {
                cancellation.ThrowIfCancellationRequested();
                var result = service.TryPlay(sound, new AudioPlayRequest { Owner = owner }, out var handle);
                if (!result.Accepted) throw new InvalidOperationException(result.Explanation);
                return new GameSoundVoice(service, handle);
            }
        }
        /// <summary>Stops exactly this voice once; completion or service shutdown makes the stale stop harmless.</summary>
        public void Dispose() { var owned = _service; _service = null; owned?.TryStop(Handle, true); }
    }
}
