// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Geurts.GameForge.God;
using UnityEngine;
namespace Geurts.GameForge.Audio
{
    /// <summary>Immutable shared source finding; it never loads audio, repairs data or logs.</summary>
    public sealed class AudioSourceIssue
    {
        public string Section { get; }
        public string Field { get; }
        public string Message { get; }
        /// <summary>Creates a read-only finding for a specific Audio authoring field.</summary>
        /// <param name="section">The affected authoring section.</param>
        /// <param name="field">The affected field.</param>
        /// <param name="message">The reason and correction guidance for the finding.</param>
        public AudioSourceIssue(string section, string field, string message) { Section = section; Field = field; Message = message; }
    }
    /// <summary>Collected read-only source rules shared by authoring and existing fail-first runtime APIs.</summary>
    public static class AudioSourceRules
    {
        /// <summary>Existing interface-cue admission, shared without executing a cue.</summary>
        /// <param name="sound">Caller-supplied AudioSoundDefinition input selecting the sound for this operation.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public static bool InterfaceCue(AudioSoundDefinition sound) => sound && sound.Category == FORGE_AUDIO_CATEGORY.INTERFACE && !sound.Loop && !sound.Spatial;
        /// <summary>Existing zone identity admission; ordinal uniqueness depends on the loaded owner context.</summary>
        /// <param name="id">Stable identity selecting the requested owner, definition or authored route; existing saved identities are retained.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public static bool ZoneIdentity(string id) => !string.IsNullOrWhiteSpace(id);
        /// <summary>Checks the authored loaded binding owner before any shared service resource is acquired.</summary>
        /// <param name="owner">Caller-supplied GameObject input selecting the owner for this operation.</param>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static string BindingOwnership(GameObject owner)
        {
            if (!owner || !owner.scene.IsValid() || !owner.scene.isLoaded) return "Select an Audio binding owner in the loaded ordinary bootstrap scene.";
            try { return owner.scene == ForgeBootstrap.RequireOwnershipScene() ? null : "Audio binding must belong to the retained ordinary bootstrap scene. Existing content was retained; move the intended binding explicitly with Undo before starting Audio."; }
            catch (InvalidOperationException error) { return error.Message; }
        }
        /// <summary>Exposes collected findings through a read-only collection.</summary>
        /// <param name="issues">The complete list of source validation findings.</param>
        /// <returns>A read-only view of the findings.</returns>
        private static ReadOnlyCollection<AudioSourceIssue> Freeze(List<AudioSourceIssue> issues) => issues.AsReadOnly();
        /// <summary>Returns the first authored dialogue line matching the selected lookup identity.</summary>
        /// <param name="issues">Caller-supplied IEnumerable&lt;AudioSourceIssue&gt; input selecting the issues for this operation.</param>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static string First(IEnumerable<AudioSourceIssue> issues) => issues.FirstOrDefault()?.Message;
        /// <summary>Checks common sound identity and limits independently of selected native backend.</summary>
        /// <param name="sound">Caller-supplied AudioSoundDefinition input selecting the sound for this operation.</param>
        /// <returns>The IReadOnlyList&lt;AudioSourceIssue&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static IReadOnlyList<AudioSourceIssue> Sound(AudioSoundDefinition sound)
        {
            List<AudioSourceIssue> issues = null;
            if (!sound)
            {
                AddSoundIssue(ref issues, "Sound", "Sound", "Select a sound definition.");
                return Freeze(issues);
            }

            if (string.IsNullOrWhiteSpace(sound.Id) || sound.Id != sound.Id.Trim())
                AddSoundIssue(ref issues, "Identity", "Id", "Assign a stable sound ID without surrounding spaces.");
            if (sound.Mode is not (AUDIO_PLAYBACK_MODE.ONE_SHOT_2D or AUDIO_PLAYBACK_MODE.ONE_SHOT_3D
                    or AUDIO_PLAYBACK_MODE.LOOP_2D or AUDIO_PLAYBACK_MODE.LOOP_3D)
                || !AudioValidation.Category(sound.Category) || sound.Category == FORGE_AUDIO_CATEGORY.MASTER)
                AddSoundIssue(ref issues, "Playback", "Mode / Category", "Choose a valid playback mode and content category.");
            if (!AudioValidation.Gain(sound.Gain) || sound.ConcurrentLimit < 1 || sound.ConcurrentLimit > 256)
                AddSoundIssue(ref issues, "Playback", "Gain / ConcurrentLimit", "Gain or voice limit is invalid.");

            // Keep finding order the same for fail-first runtime checks and full authoring reports.
            var parameters = sound.Parameters;
            if (parameters == null || sound.BackendAssignments == null)
                AddSoundIssue(ref issues, "Backend assignments", "Parameters / BackendAssignments", "Assignment and parameter lists cannot be null.");

            int parameterCount = parameters?.Length ?? 0;
            for (int i = 0; i < parameterCount; i++)
            {
                var parameter = parameters[i];
                if (string.IsNullOrWhiteSpace(parameter.Name) || !AudioValidation.Finite(parameter.Value)
                    || parameter.Kind is not (AUDIO_PARAMETER_VALUE_KIND.NUMBER or AUDIO_PARAMETER_VALUE_KIND.LABEL)
                    || (parameter.Kind == AUDIO_PARAMETER_VALUE_KIND.LABEL && string.IsNullOrEmpty(parameter.Label)))
                    AddSoundIssue(ref issues, "Backend assignments", "Parameters[" + i + "]", "Use finite parameter values or exact labels with valid names.");

                for (int j = 0; j < i; j++)
                {
                    if (parameters[j].Name != parameter.Name) continue;
                    AddSoundIssue(ref issues, "Backend assignments", "Parameters[" + i + "]", "Duplicate parameter: " + parameter.Name);
                    break;
                }
            }
            return issues == null ? Array.Empty<AudioSourceIssue>() : Freeze(issues);
        }

        /// <summary>Allocates the finding collection only after discovering an invalid sound field.</summary>
        /// <param name="issues">The optional collection of findings accumulated so far.</param>
        /// <param name="section">The affected authoring section.</param>
        /// <param name="field">The affected authoring field.</param>
        /// <param name="message">The explanation reported to the caller.</param>
        private static void AddSoundIssue(ref List<AudioSourceIssue> issues, string section, string field, string message)
        {
            issues ??= new List<AudioSourceIssue>();
            issues.Add(new AudioSourceIssue(section, field, message));
        }
        /// <summary>Checks every library entry without constructing, caching or changing its authored lookup.</summary>
        /// <param name="library">Caller-supplied SoundLibrary input selecting the library for this operation.</param>
        /// <returns>The IReadOnlyList&lt;AudioSourceIssue&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static IReadOnlyList<AudioSourceIssue> Library(SoundLibrary library)
        {
            var issues = new List<AudioSourceIssue>();
            if (!library) { issues.Add(new AudioSourceIssue("Library", "Library", "Assign a sound library.")); return Freeze(issues); }
            if (library.Sounds == null) { issues.Add(new AudioSourceIssue("Library", "Sounds", "Sound list is null.")); return Freeze(issues); }
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < library.Sounds.Length; i++)
            {
                var sound = library.Sounds[i];
                if (!sound) { issues.Add(new AudioSourceIssue("Library", "Sounds[" + i + "]", "Library contains a missing sound.")); continue; }
                var source = Sound(sound);
                foreach (var issue in source) issues.Add(new AudioSourceIssue("Library", "Sounds[" + i + "] / " + issue.Field, issue.Message));
                // Existing TryBuild admits identities only after their common sound checks pass.
                if (source.Count == 0 && !ids.Add(sound.Id)) issues.Add(new AudioSourceIssue("Library", "Sounds[" + i + "]", "Duplicate sound ID: " + sound.Id));
            }
            return Freeze(issues);
        }
        /// <summary>Checks project fields and every referenced common library entry without backend initialization.</summary>
        /// <param name="configuration">Caller-supplied AudioProjectConfiguration input selecting the configuration for this operation.</param>
        /// <returns>The IReadOnlyList&lt;AudioSourceIssue&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static IReadOnlyList<AudioSourceIssue> Project(AudioProjectConfiguration configuration)
        {
            var issues = new List<AudioSourceIssue>();
            if (!configuration) { issues.Add(new AudioSourceIssue("Configuration", "Project", "Select an Audio configuration.")); return Freeze(issues); }
            issues.AddRange(Library(configuration.Library));
            if (configuration.ManagedCapacity < 1 || configuration.ManagedCapacity > 256 || !AudioValidation.Finite(configuration.PreparationTimeout) || configuration.PreparationTimeout <= 0) issues.Add(new AudioSourceIssue("Runtime policy", "ManagedCapacity / PreparationTimeout", "Capacity or preparation deadline is invalid."));
            if (configuration.BackendConfigurations == null) issues.Add(new AudioSourceIssue("Backend", "BackendConfigurations", "Backend configuration list cannot be null."));
            if (configuration.DefaultAmbience && (configuration.DefaultAmbience.Category != FORGE_AUDIO_CATEGORY.AMBIENCE || configuration.DefaultAmbience.Spatial || !configuration.DefaultAmbience.Loop)) issues.Add(new AudioSourceIssue("Ambience", "DefaultAmbience", "Default ambience needs a 2D ambience loop."));
            return Freeze(issues);
        }
        /// <summary>Checks Unity source capabilities and listener binding; no native voice or audio data is created.</summary>
        /// <param name="configuration">Caller-supplied AudioProjectConfiguration input selecting the configuration for this operation.</param>
        /// <param name="listener">Caller-supplied Component input selecting the listener for this operation.</param>
        /// <returns>The IReadOnlyList&lt;AudioSourceIssue&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static IReadOnlyList<AudioSourceIssue> Unity(AudioProjectConfiguration configuration, Component listener)
        {
            var issues = new List<AudioSourceIssue>(Project(configuration));
            if (!configuration) return Freeze(issues);
            if (!(listener is AudioListener unityListener) || !unityListener.isActiveAndEnabled) issues.Add(new AudioSourceIssue("Binding", "Listener", "Assign an enabled Unity AudioListener to this backend's bootstrap binding."));
            if (configuration.DialogueDuckSnapshot) issues.Add(new AudioSourceIssue("Ambience", "DialogueDuckSnapshot", "Unity has no FMOD snapshot equivalent. Retain the snapshot assignment and use FMOD, or explicitly clear this optional selection before choosing Unity."));
            if (configuration.Library && configuration.Library.Sounds != null) foreach (var sound in configuration.Library.Sounds)
            {
                if (!sound) continue;
                if (!sound.Clip) issues.Add(new AudioSourceIssue("Unity source", "Clip / " + sound.Id, "Assign a Unity AudioClip to '" + sound.Id + "'. Its FMOD assignment was retained and cannot be used as a clip."));
                if (!AudioValidation.Finite(sound.MinimumDistance) || !AudioValidation.Finite(sound.MaximumDistance) || sound.MinimumDistance < 0 || sound.MaximumDistance <= sound.MinimumDistance) issues.Add(new AudioSourceIssue("Unity source", "Distances / " + sound.Id, "Fix Unity spatial distances for '" + sound.Id + "'."));
                if (sound.Parameters != null && sound.Parameters.Length != 0) issues.Add(new AudioSourceIssue("Backend assignments", "Parameters / " + sound.Id, "'" + sound.Id + "' has FMOD parameter defaults. Unity cannot apply these; choose FMOD or move its defaults to the separate FMOD assignment."));
            }
            return Freeze(issues);
        }
        /// <summary>Existing dialogue admission, collected without queueing, rendering or playing a line.</summary>
        /// <param name="line">Caller-supplied DialogueLineDefinition input selecting the line for this operation.</param>
        /// <returns>The IReadOnlyList&lt;AudioSourceIssue&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static IReadOnlyList<AudioSourceIssue> Dialogue(DialogueLineDefinition line)
        {
            var issues = new List<AudioSourceIssue>();
            if (!line) { issues.Add(new AudioSourceIssue("Line", "Line", "Select a dialogue line.")); return Freeze(issues); }
            if (!line.Sound || line.Sound.Validate() != null || line.Sound.Loop || line.Sound.Category != FORGE_AUDIO_CATEGORY.DIALOGUE) issues.Add(new AudioSourceIssue("Line", "Sound", "Select a valid Dialogue one-shot."));
            if (string.IsNullOrWhiteSpace(line.Channel) || line.Channel.Length > 64 || !Enum.IsDefined(typeof(AUDIO_DIALOGUE_POLICY), line.Policy)) issues.Add(new AudioSourceIssue("Channel", "Channel / Policy", "Choose a channel of 1 to 64 characters and a valid admission policy."));
            return Freeze(issues);
        }
    }
}
