// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Geurts.GameForge.Audio
{
    /// <summary>Explicit preparation boundary. Names are RuntimeManager bank names, never arbitrary paths.</summary>
    [CreateAssetMenu(menuName = "Geurts Game Forge/Audio/Bank Group")]
    public sealed class AudioBankGroup : ScriptableObject
    {
        [Required] public string Id;
        public string[] Banks = Array.Empty<string>();
        public bool PreloadSamples = true;
        /// <summary>Returns a source configuration error, or null when valid, without starting native audio.</summary>
        public string Validate()
        {
            if (string.IsNullOrWhiteSpace(Id) || Banks == null || Banks.Length == 0) return "A group ID and at least one bank are required.";
            for (int i = 0; i < Banks.Length; i++)
            {
                string bank = Banks[i];
                if (string.IsNullOrWhiteSpace(bank) || bank != bank.Trim() || bank.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0 || bank.Contains("/") || bank.Contains("\\") || bank.Contains(":") || bank.Contains("..")) return "Banks must be simple bank names.";
                if (bank.EndsWith(".bank", StringComparison.OrdinalIgnoreCase)) return "Use bank names without the .bank extension.";
                for (int j = 0; j < i; j++) if (Banks[j] == bank) return "Duplicate bank: " + bank;
            }
            return null;
        }
    }
}
