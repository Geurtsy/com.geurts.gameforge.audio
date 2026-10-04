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
        private static ForgeAuthoringFinding Finding(AudioSourceIssue issue, string section = null) => new ForgeAuthoringFinding(section ?? issue.Section, issue.Field, issue.Message);
        private static ForgeAuthoringObjectResult Checked(Object owner, IEnumerable<ForgeAuthoringFinding> findings) => ForgeAuthoringObjectResult.Checked(owner, findings.ToArray());
        private static ForgeAuthoringObjectResult Scope(Object owner, string detail) => new ForgeAuthoringObjectResult(owner ? owner.name : "Selection", FORGE_AUTHORING_STATE.NOT_CHECKED, detail: detail);
        private static void Sound(List<ForgeAuthoringFinding> findings, AudioSoundDefinition sound, string section, string field)
        {
            foreach (var issue in AudioSourceRules.Sound(sound)) findings.Add(new ForgeAuthoringFinding(section, field + " / " + issue.Field, issue.Message));
        }
        /// <summary>Evaluates every selected owner independently, without native initialization or asset mutation.</summary>
        public static IEnumerable<ForgeAuthoringObjectResult> Evaluate(Object owner)
        {
            if (!owner) { yield return new ForgeAuthoringObjectResult("Missing object", FORGE_AUTHORING_STATE.UNAVAILABLE, detail: "The selected owner no longer exists."); yield break; }
            var findings = new List<ForgeAuthoringFinding>();
            if (owner is AudioSoundDefinition sound)
            {
                findings.AddRange(AudioSourceRules.Sound(sound).Select(issue => Finding(issue)));
                if (!string.IsNullOrWhiteSpace(sound.Id) && !Regex.IsMatch(sound.Id, "^[a-z0-9]+(?:_[a-z0-9]+)*$")) findings.Add(new ForgeAuthoringFinding("Identity", "Id", "Use lower underscore words for new sound IDs. Existing serialized identities are retained; renaming needs a deliberate compatibility review.", FORGE_AUTHORING_SEVERITY.WARNING));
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
                if (emitter.OverrideGain && !AudioValidation.Gain(emitter.GainMultiplier)) findings.Add(new ForgeAuthoringFinding("Overrides", "GainMultiplier", "Use a finite gain factor from zero to two."));
                if (emitter.OverrideParameters && emitter.Parameters == null) findings.Add(new ForgeAuthoringFinding("Overrides", "Parameters", "An enabled parameter override cannot be null."));
                yield return Checked(owner, findings); yield return Scope(owner, "Common source and gain admission checked. Enabled parameter names/labels, readiness, effective playback and completion require the actual selected backend; this inspector does not execute or certify them."); yield break;
            }
            else if (owner is AudioPoolCompletion completion)
            {
                Sound(findings, completion.Sound, "Sound", "Sound");
                if (completion.Sound && completion.Sound.Loop) findings.Add(new ForgeAuthoringFinding("Playback", "Sound", "Loops do not naturally complete. Use explicit return or lifetime; pause, stop and failure do not count as natural completion.", FORGE_AUTHORING_SEVERITY.WARNING));
                yield return Checked(owner, findings); yield return Scope(owner, "Sound source checked. Pool lease generation, configured Completion Sources and native completion require the actual pool/backend workflow."); yield break;
            }
            else if (owner is AudioAmbienceZone zone)
            {
                if (!AudioSourceRules.ZoneIdentity(zone.ZoneId)) findings.Add(new ForgeAuthoringFinding("Zone", "ZoneId", "Audio ambience zone needs a unique, nonblank ordinal ID."));
                if (zone.isActiveAndEnabled && !EditorUtility.IsPersistent(zone) && Object.FindObjectsByType<AudioAmbienceZone>(FindObjectsInactive.Exclude).Any(other => other != zone && other.isActiveAndEnabled && other.ZoneId == zone.ZoneId)) findings.Add(new ForgeAuthoringFinding("Zone", "ZoneId", "Another enabled loaded zone uses this ordinal ID. Choose a unique identity before enabling playback."));
                Sound(findings, zone.Ambience, "Sound", "Ambience");
                if (zone.Ambience && (zone.Ambience.Category != FORGE_AUDIO_CATEGORY.AMBIENCE || zone.Ambience.Spatial)) findings.Add(new ForgeAuthoringFinding("Sound", "Ambience", "Choose a two-dimensional cue in the Ambience controller's category."));
                yield return Checked(owner, findings); yield return Scope(owner, "Loaded owner identity and common cue rules checked. Listener collider admission, selected-zone priority and actual backend playback require their runtime context."); yield break;
            }
            else if (owner is AudioInterfaceBinding view)
            {
                var cues = new[] { view.ClickSound, view.ConfirmSound, view.BackSound, view.HoverEnabled ? view.HoverSound : null };
                var fields = new[] { "ClickSound", "ConfirmSound", "BackSound", "HoverSound" };
                for (int i = 0; i < cues.Length; i++)
                {
                    if (!cues[i]) { if (i == 3 && view.HoverEnabled) findings.Add(new ForgeAuthoringFinding("Interface cues", fields[i], "Assign a hover cue before enabling hover.")); continue; }
                    if (!AudioSourceRules.InterfaceCue(cues[i])) findings.Add(new ForgeAuthoringFinding("Interface cues", fields[i], "Interface cue admission requires a two-dimensional Interface one-shot."));
                    Sound(findings, cues[i], "Interface cues", fields[i]);
                }
                yield return Checked(owner, findings); yield return Scope(owner, "Assigned cue admission checked. Unassigned optional cues remain silent/invalid when requested; authored event wiring, throttling and native playback are not executed by the inspector."); yield break;
            }
            else if (owner is AudioPreferencesBinding preference)
            {
                if (!AudioValidation.Category(preference.Category)) findings.Add(new ForgeAuthoringFinding("Preference connection", "Category", "Select one of the six supported sound categories."));
                yield return Checked(owner, findings); yield return Scope(owner, "Category admission checked. User-authored UnityEvent connections and actual provider availability need their runtime workflow."); yield break;
            }
            else if (owner is DialogueLineDefinition line) findings.AddRange(AudioSourceRules.Dialogue(line).Select(issue => Finding(issue)));
            else { yield return Scope(owner, "This custom owner has no registered Audio source rules."); yield break; }
            yield return Checked(owner, findings);
        }
        /// <summary>Uses the selected backend's supported source validator without initializing or preparing audio.</summary>
        public static ForgeAuthoringObjectResult Binding(AudioProjectConfiguration project, Component listener, Component[] alternatives = null, Object owner = null, string section = null)
        {
            var findings = new List<ForgeAuthoringFinding>();
            if (!project) return new ForgeAuthoringObjectResult(owner ? owner.name : "Audio binding", FORGE_AUTHORING_STATE.UNAVAILABLE, detail: "Select an Audio configuration; backend and listener rules have not run.");
            if (owner is AudioBootstrapBinding authored && !EditorUtility.IsPersistent(authored))
            {
                string ownership = AudioSourceRules.BindingOwnership(authored.gameObject);
                if (ownership != null) findings.Add(new ForgeAuthoringFinding(section ?? "Binding", "Owner scene", ownership));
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
                        if (error != null) findings.Add(new ForgeAuthoringFinding(section ?? "Binding", "Selected backend", error));
                    }
                }
            }
            return new ForgeAuthoringObjectResult(owner ? owner.name : project.name, FORGE_AUTHORING_STATE.CHECKED, findings, "Source binding rules checked; native initialization, prepared content and listening were not run.");
        }
    }
}
