// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using FMOD.Studio;
using Geurts.GameForge.God;
using UnityEditor;

namespace Geurts.GameForge.Audio.Editor
{
    /// <summary>One lazy, isolated Editor audition system. Never accesses FMODUnity.RuntimeManager.</summary>
    [InitializeOnLoad]
    public static class AudioPreview
    {
        private static FMOD.Studio.System _system;
        private static EventInstance _instance;
        private static double _deadline;
        private static object _owner;
        public static bool Playing => _instance.isValid();
        public static string LastResult { get; private set; } = "Preview is stopped.";
        static AudioPreview()
        {
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
            EditorApplication.quitting += Stop;
            EditorApplication.projectChanged += Stop;
            EditorApplication.playModeStateChanged += _ => Stop();
        }
        /// <summary>Auditions verified built banks at 25% gain, stopping automatically after 30 seconds.</summary>
        /// <param name="sound">Caller-supplied SoundDefinition input selecting the sound for this operation.</param>
        /// <param name="bankDirectory">Caller-supplied string input selecting the bank directory for this operation.</param>
        /// <param name="owner">Caller-supplied object input selecting the owner for this operation.</param>
        /// <param name="gain">Caller-supplied float input selecting the gain for this operation.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public static bool Play(SoundDefinition sound, string bankDirectory, object owner = null, float gain = .25f)
        {
            Stop();
            if (EditorApplication.isPlayingOrWillChangePlaymode || !sound || sound.Validate() != null || float.IsNaN(gain) || float.IsInfinity(gain) || gain < 0 || gain > 1) { LastResult = "Select valid content and audition gain from zero to one in Edit Mode."; return false; }
            try
            {
                AudioContentImport.VerifyBundle(bankDirectory);
                Check(FMOD.Studio.System.create(out _system));
                Check(_system.initialize(64, INITFLAGS.NORMAL, FMOD.INITFLAGS.NORMAL, IntPtr.Zero));
                foreach (string file in Directory.GetFiles(bankDirectory, "*.bank")) Check(_system.loadBankFile(file, LOAD_BANK_FLAGS.NORMAL, out _));
                Check(_system.getEventByID(sound.Event.Guid, out var description));
                Check(description.is3D(out bool spatial)); Check(description.isOneshot(out bool oneShot));
                if (spatial != sound.Spatial || oneShot == sound.Loop) throw new InvalidOperationException("The event metadata does not match its definition.");
                var attributes = new FMOD.ATTRIBUTES_3D { forward = new FMOD.VECTOR { z = 1 }, up = new FMOD.VECTOR { y = 1 } };
                Check(_system.setListenerAttributes(0, attributes));
                Check(description.createInstance(out _instance));
                if (spatial) { attributes.position.z = 2; Check(_instance.set3DAttributes(attributes)); }
                foreach (var parameter in sound.Parameters) Check(parameter.Kind == AUDIO_PARAMETER_VALUE_KIND.LABEL ? _instance.setParameterByNameWithLabel(parameter.Name, parameter.Label) : _instance.setParameterByName(parameter.Name, parameter.Value));
                Check(_instance.setVolume(gain * sound.Gain)); Check(_instance.start());
                _owner = owner;
                _deadline = EditorApplication.timeSinceStartup + 30;
                EditorApplication.update += Tick;
                LastResult = "Auditioning at " + (gain * 100).ToString("0") + "% gain; maximum 30 seconds.";
                return true;
            }
            catch (Exception error) { Stop(); LastResult = error.Message; FmodAudioPanel.ReportOperationFailure(error, sound); return false; }
        }
        private static void Check(FMOD.RESULT result) { if (result != FMOD.RESULT.OK) throw new InvalidOperationException("FMOD preview: " + result); }
        private static void Tick()
        {
            if (!_system.isValid()) { Stop(); return; }
            if (_system.update() != FMOD.RESULT.OK || _instance.getPlaybackState(out var state) != FMOD.RESULT.OK || state == PLAYBACK_STATE.STOPPED || EditorApplication.timeSinceStartup >= _deadline) Stop();
            else LastResult = state + " · " + (30 - (_deadline - EditorApplication.timeSinceStartup)).ToString("0.0") + " / 30 seconds";
        }
        /// <summary>Releases audition on its owning inspector/window closure without interrupting another surface's audition.</summary>
        /// <param name="owner">Caller-supplied object input selecting the owner for this operation.</param>
        public static void StopOwned(object owner) { if (ReferenceEquals(owner, _owner)) Stop(); }
        /// <summary>Immediately releases the single owned Editor audition and its separate native system.</summary>
        public static void Stop()
        {
            EditorApplication.update -= Tick;
            _owner = null;
            if (_instance.isValid()) { _instance.stop(STOP_MODE.IMMEDIATE); _instance.release(); _instance.clearHandle(); }
            if (_system.isValid()) { _system.release(); _system.clearHandle(); }
            LastResult = "Preview is stopped.";
        }
    }

    internal sealed class AudioPreviewImportGuard : AssetPostprocessor
    {
        private void OnPreprocessAsset() { if (AudioPreview.Playing) AudioPreview.Stop(); }
    }
}
