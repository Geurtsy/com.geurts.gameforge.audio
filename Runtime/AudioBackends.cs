// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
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
        Component ResolveListener(Component preferred, Component[] additional);
        /// <summary>Checks selected backend assignments without starting playback or mutating assets.</summary>
        string Validate(AudioProjectConfiguration configuration, Component listener);
        /// <summary>Acquires only backend-owned resources, under the explicit bootstrap runtime root.</summary>
        Task Initialize(AudioProjectConfiguration configuration, Component listener, Transform root, CancellationToken cancellation);
        /// <summary>Acquires a scoped preparation interest without starting a sound.</summary>
        Task<IDisposable> PrepareSound(AudioSoundDefinition sound, CancellationToken cancellation);
        /// <summary>Creates one owned voice; partial failures must release their resources.</summary>
        ForgeAudioResult Play(AudioSoundDefinition sound, AudioPlayRequest request, float gain, bool paused, out IAudioVoice voice);
        /// <summary>Reads the actual owned category control, excluding per-voice envelopes.</summary>
        ForgeAudioResult ReadVolume(FORGE_AUDIO_CATEGORY category, out float value);
        /// <summary>Writes only an explicitly owned category control.</summary>
        ForgeAudioResult SetVolume(FORGE_AUDIO_CATEGORY category, float value);
        /// <summary>Checks native snapshot capability without translating it to clip playback.</summary>
        ForgeAudioResult ValidateSnapshot(AudioSoundDefinition sound);
        /// <summary>Sets an authored backend global parameter, or explicitly reports unsupported functionality.</summary>
        ForgeAudioResult SetGlobalParameter(AudioParameterValue parameter);
        /// <summary>Describes owned backend resources for diagnostics.</summary>
        string Describe();
    }

    /// <summary>A voice has one backend and one service owner. Disposing it never stops unrelated playback.</summary>
    public interface IAudioVoice : IDisposable
    {
        /// <summary>Polls completion separately from pause intent.</summary>
        ForgeAudioResult Poll(out bool completed);
        /// <summary>Stops this voice, respecting an authored fade only where supported.</summary>
        ForgeAudioResult Stop(bool immediate);
        /// <summary>Changes this voice's combined pause intent.</summary>
        ForgeAudioResult Pause(bool paused);
        /// <summary>Changes local gain independently of category controls.</summary>
        ForgeAudioResult SetGain(float gain);
        /// <summary>Changes a backend-specific authored parameter, or returns an actionable rejection.</summary>
        ForgeAudioResult SetParameter(AudioParameterValue parameter);
    }

    /// <summary>Optional factories must have a public parameterless constructor and no constructor side effects.</summary>
    public interface IAudioBackendFactory
    {
        string Id { get; }
        /// <summary>Creates an uninitialized backend; activation is explicit.</summary>
        IAudioBackend Create();
    }

    /// <summary>Discovers Audio backend factories once per binding. Discovery performs no native audio work.</summary>
    public static class AudioBackends
    {
        public const string UnityId = "unity_audio", FmodId = "fmod";
        /// <summary>Creates exactly one requested backend. Absence never silently changes the user's selection.</summary>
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
