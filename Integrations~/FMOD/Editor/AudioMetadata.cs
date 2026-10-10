// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Text;
using FMOD.Studio;
using UnityEditor;

namespace Geurts.GameForge.Audio.Editor
{
    /// <summary>Explicit, silent inspection of a verified bank bundle through a short-lived independent native system.</summary>
    public static class AudioMetadata
    {
        /// <summary>Supplies the isolated parameter validation workflow; it is not imported as ordinary package functionality.</summary>
        public sealed class Parameter
        {
            public string Name;
            public float Minimum, Maximum, Default;
            public PARAMETER_FLAGS Flags;
            public string[] Labels;
            public bool Writable => (Flags & (PARAMETER_FLAGS.GLOBAL | PARAMETER_FLAGS.AUTOMATIC | PARAMETER_FLAGS.READONLY)) == 0;
        }
        /// <summary>Reads exact numeric ranges and labels for inspector pickers without playing an event or changing source data.</summary>
        /// <param name="sound">Caller-supplied SoundDefinition input selecting the sound for this operation.</param>
        /// <param name="bankDirectory">Caller-supplied string input selecting the bank directory for this operation.</param>
        /// <returns>The Parameter[] result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static Parameter[] ReadParameters(SoundDefinition sound, string bankDirectory)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !sound) throw new InvalidOperationException("Select a sound in Edit Mode.");
            AudioContentImport.VerifyBundle(bankDirectory);
            FMOD.Studio.System system = default;
            try
            {
                Check(FMOD.Studio.System.create(out system)); Check(system.getCoreSystem(out var core)); Check(core.setOutput(FMOD.OUTPUTTYPE.NOSOUND_NRT));
                Check(system.initialize(32, INITFLAGS.SYNCHRONOUS_UPDATE, FMOD.INITFLAGS.NORMAL, IntPtr.Zero));
                foreach (string file in Directory.GetFiles(bankDirectory, "*.bank")) Check(system.loadBankFile(file, LOAD_BANK_FLAGS.NORMAL, out _));
                Check(system.getEventByID(sound.Event.Guid, out var description)); Check(description.getParameterDescriptionCount(out int count));
                var result = new Parameter[count];
                for (int i = 0; i < count; i++)
                {
                    Check(description.getParameterDescriptionByIndex(i, out var native));
                    var parameter = new Parameter { Name = native.name, Minimum = native.minimum, Maximum = native.maximum, Default = native.defaultvalue, Flags = native.flags };
                    if ((native.flags & PARAMETER_FLAGS.LABELED) != 0)
                    {
                        parameter.Labels = new string[(int)(native.maximum - native.minimum) + 1];
                        for (int label = 0; label < parameter.Labels.Length; label++) { Check(description.getParameterLabelByName(native.name, label, out string text)); parameter.Labels[label] = text; }
                    }
                    result[i] = parameter;
                }
                return result;
            }
            finally { if (system.isValid()) system.release(); }
        }
        /// <summary>Returns native event identity, distances and parameter ranges without creating playback or scene objects.</summary>
        /// <param name="sound">Caller-supplied SoundDefinition input selecting the sound for this operation.</param>
        /// <param name="bankDirectory">Caller-supplied string input selecting the bank directory for this operation.</param>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static string Inspect(SoundDefinition sound, string bankDirectory)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Inspect built metadata in Edit Mode.");
            if (!sound) throw new ArgumentNullException(nameof(sound));
            string error = sound.Validate(); if (error != null) throw new InvalidDataException(error);
            var manifest = AudioContentImport.VerifyBundle(bankDirectory);
            FMOD.Studio.System system = default;
            try
            {
                Check(FMOD.Studio.System.create(out system));
                Check(system.getCoreSystem(out var core)); Check(core.setOutput(FMOD.OUTPUTTYPE.NOSOUND_NRT));
                Check(system.initialize(32, INITFLAGS.SYNCHRONOUS_UPDATE, FMOD.INITFLAGS.NORMAL, IntPtr.Zero));
                foreach (string file in Directory.GetFiles(bankDirectory, "*.bank")) Check(system.loadBankFile(file, LOAD_BANK_FLAGS.NORMAL, out _));
                Check(system.getEventByID(sound.Event.Guid, out var description));
                Check(description.getPath(out string path)); Check(description.is3D(out bool spatial)); Check(description.isOneshot(out bool oneShot));
                if (spatial != sound.Spatial || oneShot == sound.Loop) throw new InvalidDataException("Declared mode differs from built FMOD content.");
                var text = new StringBuilder("Validated " + DateTime.UtcNow.ToString("u") + "\nBuild: " + manifest.Value<string>("buildId"));
                text.Append("\n").Append(path).Append("\nGUID: ").Append(sound.Event.Guid).Append("\n").Append(spatial ? "3D" : "2D").Append(oneShot ? " one-shot" : " controlled playback");
                if (spatial) { Check(description.getMinMaxDistance(out float min, out float max)); text.Append("\nDistance: ").Append(min).Append(" to ").Append(max).Append(" metres"); }
                Check(description.getParameterDescriptionCount(out int count));
                for (int i = 0; i < count; i++)
                {
                    Check(description.getParameterDescriptionByIndex(i, out var parameter));
                    text.Append("\n").Append(parameter.name).Append(": ").Append(parameter.minimum).Append("..").Append(parameter.maximum).Append("; default ").Append(parameter.defaultvalue).Append("; ").Append(parameter.flags);
                    if ((parameter.flags & PARAMETER_FLAGS.LABELED) != 0)
                        for (int label = 0; label <= parameter.maximum - parameter.minimum; label++) { Check(description.getParameterLabelByName(parameter.name, label, out string value)); text.Append("\n  ").Append(value); }
                }
                text.Append("\nScope: source fields, complete bank hashes and native metadata. Playback and listening are separate checks.");
                return text.ToString();
            }
            finally { if (system.isValid()) system.release(); }
        }
        private static void Check(FMOD.RESULT result) { if (result != FMOD.RESULT.OK) throw new InvalidOperationException("FMOD metadata: " + result); }
    }
}
