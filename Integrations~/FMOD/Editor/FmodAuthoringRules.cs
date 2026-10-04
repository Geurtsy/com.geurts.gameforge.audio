// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections.Generic;
using System.Linq;
using Geurts.GameForge.God.Editor;
using UnityEngine;

namespace Geurts.GameForge.Audio.Editor
{
    /// <summary>Pure adapters over actual FMOD source rules. Native readiness requires explicit operations.</summary>
    internal static class FmodAuthoringRules
    {
        public static IEnumerable<ForgeAuthoringObjectResult> Evaluate(Object owner)
        {
            IEnumerable<AudioSourceIssue> issues = null;
            if (owner is SoundDefinition sound) issues = sound.DescribeFmodConfiguration();
            else if (owner is AudioProjectDefinition project) issues = project.BackendId == AudioBackends.FmodId ? project.DescribeFmodConfiguration() : AudioSourceRules.Project(project);
            else if (owner is AudioBankGroup group) issues = group.DescribeConfiguration();
            else if (owner is Geurts.GameForge.ObjectPooling.FMOD.ObjectPoolFmodCompletion completion)
            {
                yield return ForgeAuthoringObjectResult.Checked(owner, !completion.HasAuthoredEvent ? new[] { new ForgeAuthoringFinding("Owned Playback", "Event", "Assign an FMOD event and load its banks before spawning.") } : System.Array.Empty<ForgeAuthoringFinding>());
            }
            else foreach (var result in AudioAuthoringRules.Evaluate(owner)) yield return result;
            if (issues != null) yield return ForgeAuthoringObjectResult.Checked(owner, issues.Select(issue => new ForgeAuthoringFinding(issue.Section, issue.Field, issue.Message)).ToArray());
            yield return new ForgeAuthoringObjectResult(owner ? owner.name : "Selection", FORGE_AUTHORING_STATE.NOT_CHECKED, detail: "Source fields checked where supported. Native metadata, bank preparation, sample readiness, pool generation, playback and listening require their explicit workflow; this inspector acquires no native resources.");
        }
    }
}
