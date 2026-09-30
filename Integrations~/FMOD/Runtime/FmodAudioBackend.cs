// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FMOD.Studio;
using FMODUnity;
using Geurts.GameForge.God;
using UnityEngine;
using UnityEngine.Scripting;
using STOP_MODE = FMOD.Studio.STOP_MODE;

namespace Geurts.GameForge.Audio
{
    /// <summary>Explicit optional Audio factory. Discovery never initializes the vendor system.</summary>
    [Preserve]
    public sealed class FmodAudioBackendFactory : IAudioBackendFactory
    {
        public string Id => AudioBackends.FmodId;
        /// <summary>Creates an inert FMOD backend; only the selected service initializes it.</summary>
        public IAudioBackend Create() => new FmodAudioBackend();
    }
    internal static class FmodNative
    {
        internal static void Check(FMOD.RESULT result) { if (result != FMOD.RESULT.OK) throw new InvalidOperationException("FMOD: " + result); }
        internal static ForgeAudioResult Result(FMOD.RESULT result) => new ForgeAudioResult(result == FMOD.RESULT.OK ? FORGE_AUDIO_STATUS.ACCEPTED : FORGE_AUDIO_STATUS.NATIVE_FAILURE, result.ToString());
    }
    /// <summary>Owns bank interests, category VCA controls and voices, never the vendor's shared system.</summary>
    [Preserve]
    public sealed class FmodAudioBackend : IAudioBackend
    {
        private AudioProjectDefinition _project;
        private StudioListener _listener;
        private AudioBanks _banks;
        private readonly List<AudioBankLease> _startup = new List<AudioBankLease>();
        private readonly Dictionary<FMOD.GUID, AudioEventMetadata> _metadata = new Dictionary<FMOD.GUID, AudioEventMetadata>();
        private readonly VCA[] _mixers = new VCA[6];
        private readonly float[] _originalMix = new float[6];
        private int _acquiredMixers;
        public string Id => AudioBackends.FmodId;
        public int BankCount => _banks?.Count ?? 0;
        public bool ListenerReady => _listener && _listener.isActiveAndEnabled && StudioListener.ListenerCount == 1;
        public Component ResolveListener(Component preferred, Component[] additional) => preferred as StudioListener ?? additional?.OfType<StudioListener>().FirstOrDefault();
        public string Limitations => "FMOD requires licensed Unity integration 2.03.14 and authored Studio banks/events/VCAs. AudioClips are separate assignments. The vendor RuntimeManager uses DontDestroyOnLoad internally; Audio does not create, patch or dispose that shared vendor lifetime. Snapshot readback excludes downstream snapshot modulation.";
        internal static AudioProjectDefinition Configuration(AudioProjectConfiguration configuration) => configuration as AudioProjectDefinition ?? configuration.BackendConfigurations.OfType<AudioProjectDefinition>().FirstOrDefault();
        internal static SoundDefinition Assignment(AudioSoundDefinition sound) => sound as SoundDefinition ?? sound.BackendAssignments.OfType<SoundDefinition>().FirstOrDefault();
        public string Validate(AudioProjectConfiguration configuration, Component listener)
        {
            if (FMOD.VERSION.number != 0x00020314) return "This Audio FMOD release is validated with FMOD for Unity 2.03.14. Preserve your vendor/content and select a matching integration release before opting in.";
            string error = configuration.ValidateShared(); if (error != null) return error;
            var project = Configuration(configuration);
            if (!project) return "Assign an FMOD Project Definition in Backend Configurations. Clip configuration cannot supply FMOD banks or VCAs.";
            error = project.ValidateFmod(); if (error != null) return error;
            foreach (var sound in configuration.Library.Sounds)
            {
                var assignment = Assignment(sound);
                if (!assignment) return "Assign a separate FMOD Sound Definition to '" + sound.Id + "'. Its Unity clip was retained.";
                error = assignment.ValidateFmod(); if (error != null) return sound.Id + ": " + error;
                if (assignment.Mode != sound.Mode || assignment.Category != sound.Category) return "FMOD assignment category/mode must match the shared definition '" + sound.Id + "'.";
                if (sound.Spatial && !(listener is StudioListener)) return "Assign the FMOD StudioListener to the bootstrap binding for spatial FMOD events.";
            }
            return null;
        }
        public async Task Initialize(AudioProjectConfiguration configuration, Component listener, Transform root, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            FmodNative.Check(RuntimeManager.CoreSystem.getVersion(out uint nativeVersion));
            if (nativeVersion != FMOD.VERSION.number) throw new InvalidOperationException("FMOD managed/native versions differ. Repair the explicitly installed licensed vendor integration before playback.");
            _project = Configuration(configuration); _listener = listener as StudioListener;
            _banks = new AudioBanks { ContentChanged = _metadata.Clear };
            foreach (var group in _project.StartupGroups)
            {
                var lease = await _banks.Acquire(group, configuration.PreparationTimeout, cancellation);
                if (cancellation.IsCancellationRequested) { lease.Dispose(); cancellation.ThrowIfCancellationRequested(); }
                _startup.Add(lease);
            }
            foreach (var mapping in _project.Categories)
            {
                int index = (int)mapping.Category;
                FmodNative.Check(RuntimeManager.StudioSystem.getVCA(mapping.VcaPath, out _mixers[index]));
                FmodNative.Check(_mixers[index].getVolume(out _originalMix[index]));
                _acquiredMixers |= 1 << index;
            }
        }
        public async Task<IDisposable> PrepareSound(AudioSoundDefinition sound, CancellationToken cancellation)
        { var assignment = Assignment(sound); if (!assignment) throw new InvalidOperationException("Missing separate FMOD assignment."); return await AcquireBankGroupAsync(assignment.BankGroup, cancellation); }
        /// <summary>Acquires an explicit FMOD preparation lease; dispose it after the owning work finishes.</summary>
        public Task<AudioBankLease> AcquireBankGroupAsync(AudioBankGroup group, CancellationToken cancellation = default)
        { if (_banks == null) throw new InvalidOperationException("FMOD is not initialized."); return _banks.Acquire(group, _project.PreparationTimeout, cancellation); }
        public ForgeAudioResult Play(AudioSoundDefinition sound, AudioPlayRequest request, float gain, bool paused, out IAudioVoice voice)
        {
            voice = null; var assignment = Assignment(sound);
            if (!assignment || assignment.ValidateFmod() != null) return new ForgeAudioResult(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, "Assign a valid FMOD sound definition.");
            if (!_banks.Ready(assignment.BankGroup)) return new ForgeAudioResult(FORGE_AUDIO_STATUS.BANK_NOT_READY, "Prepare this FMOD bank group before playback.");
            EventInstance instance = default; AudioBankLease lease = null;
            try
            {
                if (!_metadata.TryGetValue(assignment.Event.Guid, out var metadata)) { metadata = new AudioEventMetadata(RuntimeManager.GetEventDescription(assignment.Event)); _metadata.Add(assignment.Event.Guid, metadata); }
                if (metadata.Spatial != sound.Spatial || metadata.OneShot == sound.Loop) return new ForgeAudioResult(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, "Shared playback mode does not match built FMOD event metadata.");
                var result = metadata.Validate(assignment.Parameters); if (!result.Accepted) return result;
                if (!ReferenceEquals(sound, assignment)) { result = metadata.Validate(sound.Parameters); if (!result.Accepted) return result; }
                result = metadata.Validate(request.Parameters); if (!result.Accepted) return result;
                lease = _banks.Retain(assignment.BankGroup); FmodNative.Check(metadata.Description.createInstance(out instance));
                FmodNative.Check(instance.setVolume(gain)); SetParameters(instance, assignment.Parameters);
                if (!ReferenceEquals(sound, assignment)) SetParameters(instance, sound.Parameters);
                SetParameters(instance, request.Parameters);
                if (sound.Spatial) { FmodNative.Check(instance.set3DAttributes(RuntimeUtils.To3DAttributes(request.Attachment ? request.Attachment.position : request.Position))); if (request.Attachment) RuntimeManager.AttachInstanceToGameObject(instance, request.Attachment.gameObject); }
                FmodNative.Check(instance.setPaused(paused)); FmodNative.Check(instance.start());
                voice = new Voice(instance, lease, metadata); return new ForgeAudioResult(FORGE_AUDIO_STATUS.ACCEPTED);
            }
            catch (EventNotFoundException) { Cleanup(instance, lease); return new ForgeAudioResult(FORGE_AUDIO_STATUS.EVENT_NOT_FOUND); }
            catch (Exception error) { Cleanup(instance, lease); return new ForgeAudioResult(FORGE_AUDIO_STATUS.NATIVE_FAILURE, error.Message); }
        }
        private static void SetParameters(EventInstance instance, AudioParameterValue[] values)
        { foreach (var value in values) FmodNative.Check(value.Kind == AUDIO_PARAMETER_VALUE_KIND.LABEL ? instance.setParameterByNameWithLabel(value.Name, value.Label) : instance.setParameterByName(value.Name, value.Value)); }
        private static void Cleanup(EventInstance instance, AudioBankLease lease)
        {
            try { if (instance.isValid()) { RuntimeManager.DetachInstanceFromGameObject(instance); var stop = instance.stop(STOP_MODE.IMMEDIATE); var release = instance.release(); if (stop != FMOD.RESULT.OK || release != FMOD.RESULT.OK) throw new InvalidOperationException("FMOD voice cleanup: " + stop + "/" + release); } }
            finally { lease?.Dispose(); }
        }
        public ForgeAudioResult ReadVolume(FORGE_AUDIO_CATEGORY category, out float value) => FmodNative.Result(_mixers[(int)category].getVolume(out value));
        public ForgeAudioResult SetVolume(FORGE_AUDIO_CATEGORY category, float value) => FmodNative.Result(_mixers[(int)category].setVolume(value));
        public ForgeAudioResult ValidateSnapshot(AudioSoundDefinition sound)
        {
            var assignment = Assignment(sound); if (!assignment || !sound.Loop || sound.Spatial) return new ForgeAudioResult(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, "Select an authored 2D FMOD snapshot.");
            if (!_banks.Ready(assignment.BankGroup)) return new ForgeAudioResult(FORGE_AUDIO_STATUS.BANK_NOT_READY);
            var result = RuntimeManager.GetEventDescription(assignment.Event).isSnapshot(out bool snapshot);
            return result != FMOD.RESULT.OK ? FmodNative.Result(result) : new ForgeAudioResult(snapshot ? FORGE_AUDIO_STATUS.ACCEPTED : FORGE_AUDIO_STATUS.INVALID_CONFIGURATION, snapshot ? null : "This FMOD event is not a snapshot.");
        }
        public ForgeAudioResult SetGlobalParameter(AudioParameterValue value)
        {
            var system = RuntimeManager.StudioSystem;
            if (string.IsNullOrEmpty(value.Name) || system.getParameterDescriptionByName(value.Name, out var parameter) != FMOD.RESULT.OK || (parameter.flags & PARAMETER_FLAGS.GLOBAL) == 0 || (parameter.flags & (PARAMETER_FLAGS.READONLY | PARAMETER_FLAGS.AUTOMATIC)) != 0) return new ForgeAudioResult(FORGE_AUDIO_STATUS.INVALID_PARAMETER);
            if (value.Kind == AUDIO_PARAMETER_VALUE_KIND.LABEL)
            {
                if ((parameter.flags & PARAMETER_FLAGS.LABELED) == 0) return new ForgeAudioResult(FORGE_AUDIO_STATUS.INVALID_PARAMETER);
                for (int i = 0; i <= parameter.maximum - parameter.minimum; i++) if (system.getParameterLabelByName(value.Name, i, out string candidate) == FMOD.RESULT.OK && candidate == value.Label) return FmodNative.Result(system.setParameterByNameWithLabel(value.Name, value.Label));
                return new ForgeAudioResult(FORGE_AUDIO_STATUS.INVALID_PARAMETER, "Unknown authored FMOD global label.");
            }
            if (!AudioValidation.Finite(value.Value) || (parameter.flags & PARAMETER_FLAGS.LABELED) != 0 || value.Value < parameter.minimum || value.Value > parameter.maximum || ((parameter.flags & PARAMETER_FLAGS.DISCRETE) != 0 && value.Value != Mathf.Round(value.Value))) return new ForgeAudioResult(FORGE_AUDIO_STATUS.INVALID_PARAMETER);
            return FmodNative.Result(system.setParameterByName(value.Name, value.Value));
        }
        public string Describe() => "Owned FMOD banks: " + BankCount + ". Startup groups: " + (_project ? string.Join(", ", _project.StartupGroups.Select(group => group.Id)) : "unconfigured");
        /// <summary>Describes the selected group's current owned interests without acquiring resources.</summary>
        public string DescribeBankGroup(AudioBankGroup group) => _banks?.Describe(group) ?? "FMOD is unconfigured.";
        public void Dispose()
        {
            bool ownedNativeContent = _banks != null;
            for (int i = 0; i < 6; i++) if ((_acquiredMixers & (1 << i)) != 0) _mixers[i].setVolume(_originalMix[i]); _acquiredMixers = 0;
            foreach (var lease in _startup) lease.Dispose(); _startup.Clear(); _banks?.Dispose(); _banks = null; _metadata.Clear(); _listener = null; _project = null;
            // Explicit replacement/shutdown boundary: finish queued owned stops before another backend can start.
            if (ownedNativeContent && RuntimeManager.IsInitialized) FmodNative.Check(RuntimeManager.StudioSystem.flushCommands());
        }
        private sealed class Voice : IAudioVoice
        {
            private EventInstance _instance; private AudioBankLease _lease; private readonly AudioEventMetadata _metadata;
            internal Voice(EventInstance instance, AudioBankLease lease, AudioEventMetadata metadata) { _instance = instance; _lease = lease; _metadata = metadata; }
            public ForgeAudioResult Poll(out bool completed) { var result = _instance.getPlaybackState(out var state); completed = state == PLAYBACK_STATE.STOPPED; return FmodNative.Result(result); }
            public ForgeAudioResult Stop(bool immediate) => FmodNative.Result(_instance.stop(immediate ? STOP_MODE.IMMEDIATE : STOP_MODE.ALLOWFADEOUT));
            public ForgeAudioResult Pause(bool paused) => FmodNative.Result(_instance.setPaused(paused));
            public ForgeAudioResult SetGain(float gain) => FmodNative.Result(_instance.setVolume(gain));
            public ForgeAudioResult SetParameter(AudioParameterValue parameter)
            { var result = _metadata.Validate(new[] { parameter }); return !result.Accepted ? result : FmodNative.Result(parameter.Kind == AUDIO_PARAMETER_VALUE_KIND.LABEL ? _instance.setParameterByNameWithLabel(parameter.Name, parameter.Label) : _instance.setParameterByName(parameter.Name, parameter.Value)); }
            public void Dispose() { var instance = _instance; var lease = _lease; _instance = default; _lease = null; Cleanup(instance, lease); }
        }
    }
    /// <summary>Source compatibility for FMOD-specific APIs; these exist only with the optional integration.</summary>
    public static class FmodAudioExtensions
    {
        /// <summary>Acquires an explicit native bank lease from the selected FMOD backend.</summary>
        public static Task<AudioBankLease> AcquireBankGroupAsync(this AudioService service, AudioBankGroup group, CancellationToken cancellation = default)
        { service.CheckThread(); if (!(service.Backend is FmodAudioBackend backend)) throw new InvalidOperationException("Select and prepare FMOD before acquiring native banks."); return backend.AcquireBankGroupAsync(group, cancellation); }
        /// <summary>Describes native bank interests without changing playback.</summary>
        public static string DescribeBankGroup(this AudioService service, AudioBankGroup group) => service.Backend is FmodAudioBackend backend ? backend.DescribeBankGroup(group) : "FMOD is not selected.";
    }
}
