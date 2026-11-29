// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Geurts.GameForge.God;
using Geurts.GameForge.God.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
namespace Geurts.GameForge.Audio.Editor
{
    /// <summary>Read-only adapters over actual Audio source/admission rules; native readiness remains separate.</summary>
    public static class AudioAuthoringRules
    {
        /// <summary>Assigns a source issue to its owning rule and the selected Editor section.</summary>
        /// <param name="issue">The shared Audio source issue.</param>
        /// <param name="section">Optional replacement for the issue section.</param>
        /// <returns>The Editor finding with rule and owner context.</returns>
        private static ForgeAuthoringFinding Finding(AudioSourceIssue issue, string section = null) => ForgeAuthoringFinding.Detailed(section ?? issue.Section, issue.Field, issue.Message, ruleId: "source_configuration", ownerPackageId: "com.geurts.gameforge.audio", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing.");
        /// <summary>Returns validation findings attributed to their selected Unity object.</summary>
        /// <param name="owner">The Unity object under review.</param>
        /// <param name="findings">The source findings to associate with the object.</param>
        /// <returns>The checked object and its scoped findings.</returns>
        private static ForgeAuthoringObjectResult Checked(Object owner, IEnumerable<ForgeAuthoringFinding> findings) => ForgeAuthoringObjectResult.Checked(owner, findings.Select(finding => finding.ForObject(owner, finding.Field)).ToArray());
        /// <summary>Reports why a selection falls outside this Editor check.</summary>
        /// <param name="owner">The selected Unity object, when available.</param>
        /// <param name="detail">The reason the selection was outside the check.</param>
        /// <returns>The selection result with its unchecked reason.</returns>
        private static ForgeAuthoringObjectResult Scope(Object owner, string detail) => new ForgeAuthoringObjectResult(owner ? owner.name : "Selection", FORGE_AUTHORING_STATE.NOT_CHECKED, detail: detail);
        /// <summary>Appends shared sound findings under the field that references the sound.</summary>
        /// <param name="findings">The destination for the collected findings.</param>
        /// <param name="sound">The referenced sound definition.</param>
        /// <param name="section">The containing Editor section.</param>
        /// <param name="field">The field that references the sound.</param>
        private static void Sound(List<ForgeAuthoringFinding> findings, AudioSoundDefinition sound, string section, string field)
        {
            foreach (var issue in AudioSourceRules.Sound(sound)) findings.Add(ForgeAuthoringFinding.Detailed(section, field + " / " + issue.Field, issue.Message, ruleId: "sound_reference_configuration", ownerPackageId: "com.geurts.gameforge.audio", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing."));
        }
        /// <summary>Evaluates every selected owner independently, without native initialization or asset mutation.</summary>
        /// <param name="owner">Caller-supplied Object input selecting the owner for this operation.</param>
        /// <returns>The IEnumerable&lt;ForgeAuthoringObjectResult&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static IEnumerable<ForgeAuthoringObjectResult> Evaluate(Object owner)
        {
            if (!owner) { yield return new ForgeAuthoringObjectResult("Missing object", FORGE_AUTHORING_STATE.UNAVAILABLE, detail: "The selected owner no longer exists."); yield break; }
            var findings = new List<ForgeAuthoringFinding>();
            if (owner is AudioSoundDefinition sound)
            {
                findings.AddRange(AudioSourceRules.Sound(sound).Select(issue => Finding(issue)));
                if (!string.IsNullOrWhiteSpace(sound.Id) && !Regex.IsMatch(sound.Id, "^[a-z0-9]+(?:_[a-z0-9]+)*$")) findings.Add(ForgeAuthoringFinding.Detailed("Identity", "Id", "Use lower underscore words for new sound IDs. Existing serialized identities are retained; renaming needs a deliberate compatibility review.", FORGE_AUTHORING_SEVERITY.WARNING, ruleId: "sound_identity", ownerPackageId: "com.geurts.gameforge.audio", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing."));
                yield return Checked(owner, findings);
                yield return Scope(owner, "Common sound fields checked. Clip/FMOD assignments, native preparation, parameters and listening depend on the actual selected project/backend; they are not certified by this standalone sound inspector.");
                yield break;
            }
            if (owner is SoundLibrary library) findings.AddRange(AudioSourceRules.Library(library).Select(issue => Finding(issue)));
            else if (owner is AudioProjectConfiguration project)
            {
                findings.AddRange(AudioSourceRules.Project(project).Select(issue => Finding(issue)));
                yield return Checked(owner, findings);
                yield return Scope(owner, "Shared project fields checked. Select this project and its actual listener in Audio setup for backend binding rules. Native readiness and listening remain separate."); yield break;
            }
            else if (owner is AudioBootstrapBinding binding)
            {
                yield return Binding(binding.Project, binding.Listener, binding.BackendListeners, owner); yield break;
            }
            else if (owner is AudioEmitter emitter)
            {
                Sound(findings, emitter.Sound, "Sound", "Sound");
                if (emitter.OverrideGain && !AudioValidation.Gain(emitter.GainMultiplier)) findings.Add(ForgeAuthoringFinding.Detailed("Overrides", "GainMultiplier", "Use a finite gain factor from zero to two.", ruleId: "gain_multiplier", ownerPackageId: "com.geurts.gameforge.audio", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing."));
                if (emitter.OverrideParameters && emitter.Parameters == null) findings.Add(ForgeAuthoringFinding.Detailed("Overrides", "Parameters", "An enabled parameter override cannot be null.", ruleId: "parameter_override", ownerPackageId: "com.geurts.gameforge.audio", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing."));
                yield return Checked(owner, findings); yield return Scope(owner, "Common source and gain admission checked. Enabled parameter names/labels, readiness, effective playback and completion require the actual selected backend; this inspector does not execute or certify them."); yield break;
            }
            else if (owner is AudioPoolCompletion completion)
            {
                Sound(findings, completion.Sound, "Sound", "Sound");
                if (completion.Sound && completion.Sound.Loop) findings.Add(ForgeAuthoringFinding.Detailed("Playback", "Sound", "Loops do not naturally complete. Use explicit return or lifetime; pause, stop and failure do not count as natural completion.", FORGE_AUTHORING_SEVERITY.WARNING, ruleId: "completion_loop", ownerPackageId: "com.geurts.gameforge.audio", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing."));
                yield return Checked(owner, findings); yield return Scope(owner, "Sound source checked. Pool lease generation, configured Completion Sources and native completion require the actual pool/backend workflow."); yield break;
            }
            else if (owner is AudioAmbienceZone zone)
            {
                if (!AudioSourceRules.ZoneIdentity(zone.ZoneId)) findings.Add(ForgeAuthoringFinding.Detailed("Zone", "ZoneId", "Audio ambience zone needs a unique, nonblank ordinal ID.", ruleId: "zone_identity", ownerPackageId: "com.geurts.gameforge.audio", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing."));
                if (zone.isActiveAndEnabled && !EditorUtility.IsPersistent(zone) && Object.FindObjectsByType<AudioAmbienceZone>(FindObjectsInactive.Exclude).Any(other => other != zone && other.isActiveAndEnabled && other.ZoneId == zone.ZoneId)) findings.Add(ForgeAuthoringFinding.Detailed("Zone", "ZoneId", "Another enabled loaded zone uses this ordinal ID. Choose a unique identity before enabling playback.", ruleId: "zone_duplicate_identity", ownerPackageId: "com.geurts.gameforge.audio", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing."));
                Sound(findings, zone.Ambience, "Sound", "Ambience");
                if (zone.Ambience && (zone.Ambience.Category != FORGE_AUDIO_CATEGORY.AMBIENCE || zone.Ambience.Spatial)) findings.Add(ForgeAuthoringFinding.Detailed("Sound", "Ambience", "Choose a two-dimensional cue in the Ambience controller's category.", ruleId: "ambience_admission", ownerPackageId: "com.geurts.gameforge.audio", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing."));
                yield return Checked(owner, findings); yield return Scope(owner, "Loaded owner identity and common cue rules checked. Listener collider admission, selected-zone priority and actual backend playback require their runtime context."); yield break;
            }
            else if (owner is AudioInterfaceBinding view)
            {
                var cues = new[] { view.ClickSound, view.ConfirmSound, view.BackSound, view.HoverEnabled ? view.HoverSound : null };
                var fields = new[] { "ClickSound", "ConfirmSound", "BackSound", "HoverSound" };
                for (int i = 0; i < cues.Length; i++)
                {
                    if (!cues[i]) { if (i == 3 && view.HoverEnabled) findings.Add(ForgeAuthoringFinding.Detailed("Interface cues", fields[i], "Assign a hover cue before enabling hover.", ruleId: "hover_reference", ownerPackageId: "com.geurts.gameforge.audio", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing.")); continue; }
                    if (!AudioSourceRules.InterfaceCue(cues[i])) findings.Add(ForgeAuthoringFinding.Detailed("Interface cues", fields[i], "Interface cue admission requires a two-dimensional Interface one-shot.", ruleId: "interface_cue_admission", ownerPackageId: "com.geurts.gameforge.audio", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing."));
                    Sound(findings, cues[i], "Interface cues", fields[i]);
                }
                yield return Checked(owner, findings); yield return Scope(owner, "Assigned cue admission checked. Unassigned optional cues remain silent/invalid when requested; authored event wiring, throttling and native playback are not executed by the inspector."); yield break;
            }
            else if (owner is AudioPreferencesBinding preference)
            {
                if (!AudioValidation.Category(preference.Category)) findings.Add(ForgeAuthoringFinding.Detailed("Preference connection", "Category", "Select one of the six supported sound categories.", ruleId: "preference_category", ownerPackageId: "com.geurts.gameforge.audio", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing."));
                yield return Checked(owner, findings); yield return Scope(owner, "Category admission checked. User-authored UnityEvent connections and actual provider availability need their runtime workflow."); yield break;
            }
            else if (owner is DialogueLineDefinition line) findings.AddRange(AudioSourceRules.Dialogue(line).Select(issue => Finding(issue)));
            else { yield return Scope(owner, "This custom owner has no registered Audio source rules."); yield break; }
            yield return Checked(owner, findings);
        }
        /// <summary>Uses the selected backend's supported source validator without initializing or preparing audio.</summary>
        /// <param name="project">Caller-supplied AudioProjectConfiguration input selecting the project for this operation.</param>
        /// <param name="listener">Caller-supplied Component input selecting the listener for this operation.</param>
        /// <param name="alternatives">Caller-supplied Component[] input selecting the alternatives for this operation.</param>
        /// <param name="owner">Caller-supplied Object input selecting the owner for this operation.</param>
        /// <param name="section">Caller-supplied string input selecting the section for this operation.</param>
        /// <returns>The ForgeAuthoringObjectResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static ForgeAuthoringObjectResult Binding(AudioProjectConfiguration project, Component listener, Component[] alternatives = null, Object owner = null, string section = null)
        {
            var findings = new List<ForgeAuthoringFinding>();
            if (!project) return new ForgeAuthoringObjectResult(owner ? owner.name : "Audio binding", FORGE_AUTHORING_STATE.UNAVAILABLE, detail: "Select an Audio configuration; backend and listener rules have not run.");
            if (owner is AudioBootstrapBinding authored && !EditorUtility.IsPersistent(authored))
            {
                string ownership = AudioSourceRules.BindingOwnership(authored.gameObject);
                if (ownership != null) findings.Add(ForgeAuthoringFinding.Detailed(section ?? "Binding", "Owner scene", ownership, ruleId: "binding_scene", ownerPackageId: "com.geurts.gameforge.audio", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing."));
            }
            if (project.BackendId == AudioBackends.UnityId)
            {
                var selected = listener as AudioListener ?? alternatives?.OfType<AudioListener>().FirstOrDefault();
                findings.AddRange(AudioSourceRules.Unity(project, selected).Select(issue => Finding(issue, section)));
            }
            else
            {
                findings.AddRange(AudioSourceRules.Project(project).Select(issue => Finding(issue, section)));
                IAudioBackend backend;
                try { backend = AudioBackends.Create(project.BackendId); }
                catch (InvalidOperationException error) when (error.Message.StartsWith("Selected backend '", StringComparison.Ordinal)) { return new ForgeAuthoringObjectResult(owner ? owner.name : project.name, FORGE_AUTHORING_STATE.UNAVAILABLE, findings, error.Message + " Shared source findings are retained; selected-backend rules did not run."); }
                using (backend)
                {
                    if (findings.Count == 0)
                    {
                        string error = backend.Validate(project, backend.ResolveListener(listener, alternatives));
                        if (error != null) findings.Add(ForgeAuthoringFinding.Detailed(section ?? "Binding", "Selected backend", error, ruleId: "backend_binding", ownerPackageId: "com.geurts.gameforge.audio", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing."));
                    }
                }
            }
            return new ForgeAuthoringObjectResult(owner ? owner.name : project.name, FORGE_AUTHORING_STATE.CHECKED, findings, "Source binding rules checked; native initialization, prepared content and listening were not run.");
        }
    }
}
