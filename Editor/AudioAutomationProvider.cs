// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using Geurts.GameForge.God;
using Geurts.GameForge.God.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
namespace Geurts.GameForge.Audio.Editor
{
    /// <summary>Installed owner automation over existing source rules and explicit authoring services.</summary>
    public sealed class AudioAutomationProvider : ForgeAutomationProvider
    {
        public override string OwnerPackageId => AudioBrick.PackageId;
        /// <summary>Collects actual Audio source evidence without preparing a native backend or playing sounds.</summary>
        /// <param name="targets">Caller-supplied IEnumerable&lt;Object&gt; input selecting the targets for this operation.</param>
        /// <returns>The IEnumerable&lt;ForgeAuthoringObjectResult&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public override IEnumerable<ForgeAuthoringObjectResult> Inspect(IEnumerable<Object> targets)
        {
            var values = ForgeAutomationUtility.Targets<AudioSoundDefinition>(targets).Cast<Object>()
                .Concat(ForgeAutomationUtility.Targets<SoundLibrary>(targets)).Concat(ForgeAutomationUtility.Targets<AudioProjectConfiguration>(targets))
                .Concat(ForgeAutomationUtility.Targets<AudioBootstrapBinding>(targets)).Concat(ForgeAutomationUtility.Targets<AudioEmitter>(targets))
                .Concat(ForgeAutomationUtility.Targets<AudioPoolCompletion>(targets)).Concat(ForgeAutomationUtility.Targets<AudioAmbienceZone>(targets))
                .Concat(ForgeAutomationUtility.Targets<AudioInterfaceBinding>(targets));
            foreach (var value in values.Distinct()) foreach (var result in AudioAuthoringRules.Evaluate(value)) yield return Owned(result);
        }
        /// <summary>Exposes the supported explicit Editor operations through the shared Audio setup paths.</summary>
        /// <returns>The owner operations with their previews and explicit authoring callbacks.</returns>
        protected override IEnumerable<ForgeOperation> Actions()
        {
            yield return new ForgeOperation("create_configuration", "Create a Unity Audio configuration at an explicit unused asset path.",
                r => ForgeAutomationUtility.Available(r, "Path: " + r.Argument("path") + ". Execution revalidates the owner and destination."),
                r => ForgeAutomationUtility.Author(r, () => new Object[] { AudioSetup.CreateConfiguration(r.Argument("path")) }));
            yield return new ForgeOperation("create_sound", "Create an Audio sound from exactly one selected clip at an explicit asset path.",
                r => { r.RequireTarget<AudioClip>(); return ForgeAutomationUtility.Available(r, "Path: " + r.Argument("path")); },
                r => ForgeAutomationUtility.Author(r, () => new Object[] { AudioSetup.CreateSound(r.RequireTarget<AudioClip>(), r.Argument("path")) }));
            yield return new ForgeOperation("bind_audio", "Update one explicit retained bootstrap Audio binding with Undo; scene saving remains explicit.",
                r => { var input = r.RequirePayload<AudioAutomationBinding>(); return ForgeAutomationUtility.Available(r, AudioSourceRules.BindingOwnership(input.Owner) ?? "Owner scene accepted. Backend/listener admission runs through AudioSetup."); },
                r => { var input = r.RequirePayload<AudioAutomationBinding>(); return ForgeAutomationUtility.Author(r, () => { AudioSetup.BindSelected(input.Owner, input.Configuration, input.Listener); return new Object[] { input.Owner }; }); });
        }
    }
    /// <summary>Explicit selected binding input; the existing Audio service validates all three references again.</summary>
    public sealed class AudioAutomationBinding { public GameObject Owner; public AudioProjectConfiguration Configuration; public Component Listener; }
}
