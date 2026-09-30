// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.God;
using UnityEngine;

namespace Geurts.GameForge.Audio.Tests
{
    /// <summary>Compile-checked API examples; compilation does not claim their runtime behavior was exercised.</summary>
    internal static class AudioAPIExamples
    {
        /// <summary>Uses the neutral optional facade without guessing an FMOD event or requiring a peer brick.</summary>
        public static ForgeAudioResult OptionalOneShot(string id)
        { return BrickHost.Current != null && BrickHost.Current.TryGet<IForgeAudioPlayback>(out var audio) ? audio.PlayOneShot(new ForgeAudioRequest(id, "example")) : new ForgeAudioResult(FORGE_AUDIO_STATUS.AUDIO_UNAVAILABLE); }
        /// <summary>Prepares explicitly, then allows the admitted instance to retain its own bank interest.</summary>
        public static async Task<ForgeAudioResult> Play(SoundDefinition sound, GameObject owner, CancellationToken cancellation)
        {
            AudioService audio = AudioService.Current;
            if (audio == null) return new ForgeAudioResult(FORGE_AUDIO_STATUS.AUDIO_UNAVAILABLE);
            using (AudioBankLease prepared = await audio.AcquireBankGroupAsync(sound.BankGroup, cancellation))
                return audio.TryPlay(sound, new AudioPlayRequest { Owner = owner, Attachment = owner.transform, HasPosition = true, Position = owner.transform.position, Gain = 1, OwnerLimit = sound.Loop ? 1 : 4 }, out AudioHandle handle);
        }
        /// <summary>Submits a line definition through the bounded dialogue controller.</summary>
        public static Task<ForgeAudioResult> Dialogue(AudioService audio, DialogueLineDefinition line, GameObject owner, CancellationToken cancellation)
        { return audio.Dialogue.Enqueue(line.CreateRequest(owner, owner.transform), cancellation); }
        /// <summary>Retains an independent pause interest until the caller disposes the returned lease.</summary>
        public static IDisposable Pause(AudioService audio) => audio.AcquirePause(FORGE_AUDIO_CATEGORY.SOUND_EFFECTS, FORGE_AUDIO_CATEGORY.AMBIENCE, FORGE_AUDIO_CATEGORY.DIALOGUE);
    }
}
