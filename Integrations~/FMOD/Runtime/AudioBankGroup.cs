// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Geurts.GameForge.Audio
{
    /// <summary>Explicit preparation boundary. Names are RuntimeManager bank names, never arbitrary paths.</summary>
    [CreateAssetMenu(menuName = "Geurts Game Forge/Audio/Bank Group", fileName = "DATA_Audio_FmodBankGroup")]
    public sealed class AudioBankGroup : ScriptableObject
    {
        [ForgeSection("Identity"), BoxGroup("Identity/Values", false), Required] public string Id;
        [ForgeSection("Banks"), BoxGroup("Banks/Values", false)] public string[] Banks = Array.Empty<string>();
        [ForgeSection("Preparation"), BoxGroup("Preparation/Values", false)] public bool PreloadSamples = true;
        /// <summary>Returns a source configuration error, or null when valid, without starting native audio.</summary>
        /// <returns>An actionable invalid-input reason, or an empty string/null for supported values as defined by this owner.</returns>
        public string Validate() => DescribeConfiguration().FirstOrDefault()?.Message;
        /// <summary>Collects the same source admission rules without bank or native acquisition.</summary>
        /// <returns>The IEnumerable&lt;AudioSourceIssue&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public IEnumerable<AudioSourceIssue> DescribeConfiguration()
        {
            if (string.IsNullOrWhiteSpace(Id) || Banks == null || Banks.Length == 0) yield return new AudioSourceIssue("Banks", "Id / Banks", "A group ID and at least one bank are required.");
            if (Banks == null) yield break;
            for (int i = 0; i < Banks.Length; i++)
            {
                string bank = Banks[i];
                if (string.IsNullOrWhiteSpace(bank) || bank != bank.Trim() || bank.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0 || bank.Contains("/") || bank.Contains("\\") || bank.Contains(":") || bank.Contains("..")) yield return new AudioSourceIssue("Banks", "Banks[" + i + "]", "Banks must be simple bank names.");
                if (bank != null && bank.EndsWith(".bank", StringComparison.OrdinalIgnoreCase)) yield return new AudioSourceIssue("Banks", "Banks[" + i + "]", "Use bank names without the .bank extension.");
                for (int j = 0; j < i; j++) if (Banks[j] == bank) yield return new AudioSourceIssue("Banks", "Banks[" + i + "]", "Duplicate bank: " + bank);
            }
        }
    }
}
