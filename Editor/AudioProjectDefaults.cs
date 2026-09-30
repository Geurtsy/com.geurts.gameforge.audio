// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using Geurts.GameForge.God;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Geurts.GameForge.Audio.Editor
{
    /// <summary>Explicit shared defaults in God's project envelope, separate from current player persistence.</summary>
    public static class AudioProjectDefaults
    {
        private static BrickSettingsStore Store => new BrickSettingsStore(Path.GetFullPath(Path.Combine(Application.dataPath, "../ProjectSettings/GeurtsGameForge")));
        private static JObject Payload() => JObject.Parse(Store.Read(AudioBrick.PackageId).json, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
        /// <summary>Reads a snapshot of shared defaults without writing files; absent values inherit ordinary package defaults.</summary>
        public static JObject Read()
        {
            var value = Payload()["audioDefaults"];
            if (value != null && !(value is JObject)) throw new InvalidDataException("Shared audioDefaults must be an object.");
            return (JObject)(value?.DeepClone() ?? new JObject());
        }
        /// <summary>Replaces only six owned default volume/mute fields if their snapshot is still current, preserving foreign data.</summary>
        public static void Save(JObject expected, float[] volumes, bool[] muted)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Shared defaults are edited only in Edit Mode.");
            if (expected == null || volumes == null || muted == null || volumes.Length != 6 || muted.Length != 6) throw new ArgumentException("Six explicit category defaults are required.");
            foreach (float value in volumes) if (!AudioValidation.Finite(value) || value < 0 || value > 1) throw new ArgumentException("Default volumes must be finite values from zero to one.");
            var payload = Payload(); var current = payload["audioDefaults"] as JObject ?? new JObject();
            if (payload["audioDefaults"] != null && !(payload["audioDefaults"] is JObject)) throw new InvalidDataException("Malformed shared defaults were retained.");
            if (!JToken.DeepEquals(current, expected)) throw new InvalidOperationException("Shared defaults changed since opening. Reopen the Audio window before applying your edits.");
            for (int i = 0; i < 6; i++)
            {
                string key = ((FORGE_AUDIO_CATEGORY)i).ToString();
                if (current[key] != null && !(current[key] is JObject)) throw new InvalidDataException("Malformed category defaults were retained.");
                var category = current[key] as JObject ?? new JObject(); category["volume"] = volumes[i]; category["muted"] = muted[i]; current[key] = category;
            }
            payload["audioDefaults"] = current; Store.SaveJson(AudioBrick.PackageId, payload.ToString(Formatting.None));
        }
    }
}
