// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using Geurts.GameForge.God;
using UnityEngine;

namespace Geurts.GameForge.Audio
{
    /// <summary>Groups authored sound definitions for a validated, ordinal sound-ID lookup when Audio binds its configuration.</summary>
    [CreateAssetMenu(menuName = "Geurts Game Forge/Audio/Sound Library", fileName = "DATA_Audio_SoundLibrary")]
    public sealed class SoundLibrary : ScriptableObject
    {
        [ForgeSection("Library"), BoxGroup("Library/Values")]
        [Searchable, ListDrawerSettings(ShowIndexLabels = false)] public AudioSoundDefinition[] Sounds = Array.Empty<AudioSoundDefinition>();
        /// <summary>Builds one ordinal lookup per binding. Invalid content never silently wins.</summary>
        /// <param name="lookup">The ordinal ID lookup built from valid sound definitions.</param>
        /// <param name="error">The actionable validation failure, or null when the library is valid.</param>
        /// <returns>True only when every sound has a valid unique ID; otherwise false with an actionable error.</returns>
        public bool TryBuild(out Dictionary<string, AudioSoundDefinition> lookup, out string error)
        {
            lookup = new Dictionary<string, AudioSoundDefinition>(StringComparer.Ordinal);
            error = null;
            if (Sounds == null) { error = "Sound list is null."; return false; }
            foreach (var sound in Sounds)
            {
                error = sound ? sound.ValidateShared() : "Library contains a missing sound.";
                if (error != null) return false;
                if (!lookup.TryAdd(sound.Id, sound)) { error = "Duplicate sound ID: " + sound.Id; return false; }
            }
            return true;
        }
    }
}
