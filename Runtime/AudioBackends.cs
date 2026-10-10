// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.God;
using UnityEngine;
using UnityEngine.Scripting;

namespace Geurts.GameForge.Audio
{
    /// <summary>Audio-owned optional backend boundary; God remains backend independent.</summary>
    public interface IAudioBackend : IDisposable
    {
        string Id { get; }
        string Limitations { get; }
        int BankCount { get; }
        bool ListenerReady { get; }
        /// <summary>Chooses an explicitly assigned listener of this backend's supported type without creating one.</summary>
        /// <param name="preferred">Caller-supplied Component input selecting the preferred for this operation.</param>
        /// <param name="additional">Caller-supplied Component[] input selecting the additional for this operation.</param>
        /// <returns>The Component result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        Component ResolveListener(Component preferred, Component[] additional);
        /// <summary>Checks selected backend assignments without starting playback or mutating assets.</summary>
        /// <param name="configuration">Caller-supplied AudioProjectConfiguration input selecting the configuration for this operation.</param>
        /// <param name="listener">Caller-supplied Component input selecting the listener for this operation.</param>
        /// <returns>An actionable invalid-input reason, or an empty string/null for supported values as defined by this owner.</returns>
        string Validate(AudioProjectConfiguration configuration, Component listener);
        /// <summary>Acquires only backend-owned resources, under the explicit bootstrap runtime root.</summary>
        /// <param name="configuration">Caller-supplied AudioProjectConfiguration input selecting the configuration for this operation.</param>
        /// <param name="listener">Caller-supplied Component input selecting the listener for this operation.</param>
        /// <param name="root">Explicit ownership root used to contain this operation&apos;s filesystem access.</param>
        /// <param name="cancellation">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        Task Initialize(AudioProjectConfiguration configuration, Component listener, Transform root, CancellationToken cancellation);
        /// <summary>Acquires a scoped preparation interest without starting a sound.</summary>
        /// <param name="sound">Caller-supplied AudioSoundDefinition input selecting the sound for this operation.</param>
        /// <param name="cancellation">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        Task<IDisposable> PrepareSound(AudioSoundDefinition sound, CancellationToken cancellation);
        /// <summary>Creates one owned voice; partial failures must release their resources.</summary>
        /// <param name="sound">Caller-supplied AudioSoundDefinition input selecting the sound for this operation.</param>
        /// <param name="request">Explicit selected inputs and arguments for this operation; no implicit project-wide scope is added.</param>
        /// <param name="gain">Caller-supplied float input selecting the gain for this operation.</param>
        /// <param name="paused">Caller-supplied bool input selecting the paused for this operation.</param>
        /// <param name="voice">Caller-supplied IAudioVoice input selecting the voice for this operation.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ForgeAudioResult Play(AudioSoundDefinition sound, AudioPlayRequest request, float gain, bool paused, out IAudioVoice voice);
        /// <summary>Reads the actual owned category control, excluding per-voice envelopes.</summary>
        /// <param name="category">Caller-supplied FORGE_AUDIO_CATEGORY input selecting the category for this operation.</param>
        /// <param name="value">The float value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ForgeAudioResult ReadVolume(FORGE_AUDIO_CATEGORY category, out float value);
        /// <summary>Writes only an explicitly owned category control.</summary>
        /// <param name="category">Caller-supplied FORGE_AUDIO_CATEGORY input selecting the category for this operation.</param>
        /// <param name="value">The float value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ForgeAudioResult SetVolume(FORGE_AUDIO_CATEGORY category, float value);
        /// <summary>Checks native snapshot capability without translating it to clip playback.</summary>
        /// <param name="sound">Caller-supplied AudioSoundDefinition input selecting the sound for this operation.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ForgeAudioResult ValidateSnapshot(AudioSoundDefinition sound);
        /// <summary>Sets an authored backend global parameter, or explicitly reports unsupported functionality.</summary>
        /// <param name="parameter">Caller-supplied AudioParameterValue input selecting the parameter for this operation.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ForgeAudioResult SetGlobalParameter(AudioParameterValue parameter);
        /// <summary>Describes owned backend resources for diagnostics.</summary>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        string Describe();
    }

    /// <summary>A voice has one backend and one service owner. Disposing it never stops unrelated playback.</summary>
    public interface IAudioVoice : IDisposable
    {
        /// <summary>Polls completion separately from pause intent.</summary>
        /// <param name="completed">Caller-supplied bool input selecting the completed for this operation.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ForgeAudioResult Poll(out bool completed);
        /// <summary>Stops this voice, respecting an authored fade only where supported.</summary>
        /// <param name="immediate">Caller-supplied bool input selecting the immediate for this operation.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ForgeAudioResult Stop(bool immediate);
        /// <summary>Changes this voice's combined pause intent.</summary>
        /// <param name="paused">Caller-supplied bool input selecting the paused for this operation.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ForgeAudioResult Pause(bool paused);
        /// <summary>Changes local gain independently of category controls.</summary>
        /// <param name="gain">Caller-supplied float input selecting the gain for this operation.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ForgeAudioResult SetGain(float gain);
        /// <summary>Changes a backend-specific authored parameter, or returns an actionable rejection.</summary>
        /// <param name="parameter">Caller-supplied AudioParameterValue input selecting the parameter for this operation.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ForgeAudioResult SetParameter(AudioParameterValue parameter);
    }

    /// <summary>Optional factories must have a public parameterless constructor and no constructor side effects.</summary>
    public interface IAudioBackendFactory
    {
        string Id { get; }
        /// <summary>Creates an uninitialized backend; activation is explicit.</summary>
        /// <returns>The IAudioBackend result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        IAudioBackend Create();
    }

    /// <summary>Discovers Audio backend factories once per binding. Discovery performs no native audio work.</summary>
    public static class AudioBackends
    {
        public const string UnityId = "unity_audio", FmodId = "fmod";
        /// <summary>Creates exactly one requested backend. Absence never silently changes the user's selection.</summary>
        /// <param name="id">Stable identity selecting the requested owner, definition or authored route; existing saved identities are retained.</param>
        /// <returns>The IAudioBackend result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static IAudioBackend Create(string id)
        {
            if (id == UnityId) return new UnityAudioBackend();
            foreach (var assembly in UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies().Where(item => item.GetName().Name.StartsWith("Geurts.GameForge.Audio.", StringComparison.Ordinal)))
            {
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException error) { types = error.Types.Where(type => type != null).ToArray(); }
                foreach (var type in types.Where(type => !type.IsAbstract && typeof(IAudioBackendFactory).IsAssignableFrom(type)))
                {
                    var factory = (IAudioBackendFactory)Activator.CreateInstance(type);
                    if (factory.Id == id) return factory.Create();
                }
            }
            throw new InvalidOperationException("Selected backend '" + id + "' is unavailable. Open Audio setup and explicitly install its integration, or choose Unity and assign clips. Existing assignments were retained.");
        }
    }
}
