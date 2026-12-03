// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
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
        private static string SettingsDirectory => Path.GetFullPath(Path.Combine(Application.dataPath, "../ProjectSettings/GeurtsGameForge"));

        /// <summary>Resolves the shared Audio envelope used for passive change detection and explicit settings operations.</summary>
        internal static string SettingsPath => Path.Combine(SettingsDirectory, AudioBrick.PackageId + ".json");

        private static BrickSettingsStore Store
        {
            get
            {
                var store = new BrickSettingsStore(SettingsDirectory);
                store.RegisterValidation(AudioBrick.PackageId, AudioPreferences.ValidateSavedPayload);
                return store;
            }
        }
        /// <summary>Parses the Audio settings envelope and rejects duplicate properties.</summary>
        /// <returns>The validated Audio settings JSON object.</returns>
        private static JObject Payload() => JObject.Parse(Store.Read(AudioBrick.PackageId).json, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
        /// <summary>Reads a snapshot of shared defaults without writing files; absent values inherit ordinary package defaults.</summary>
        /// <returns>The JObject result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static JObject Read()
        {
            var value = Payload()["audioDefaults"];
            if (value != null && !(value is JObject)) throw new InvalidDataException("Shared audioDefaults must be an object.");
            return (JObject)(value?.DeepClone() ?? new JObject());
        }
        /// <summary>Existing Save admission inspected without writing, replacing snapshots or repairing data.</summary>
        /// <param name="expected">Caller-supplied JObject input selecting the expected for this operation.</param>
        /// <param name="volumes">Caller-supplied float[] input selecting the volumes for this operation.</param>
        /// <param name="muted">Caller-supplied bool[] input selecting the muted for this operation.</param>
        /// <returns>An actionable invalid-input reason, or an empty string/null for supported values as defined by this owner.</returns>
        public static string ValidateSave(JObject expected, float[] volumes, bool[] muted)
        {
            if (expected == null || volumes == null || muted == null || volumes.Length != 6 || muted.Length != 6) return "Six explicit category defaults are required.";
            if (!ValidVolumes(volumes)) return "Default volumes must be finite values from zero to one.";
            var current = Read();
            if (!JToken.DeepEquals(current, expected)) return "Shared defaults changed since opening. Reload defaults explicitly before applying your edits.";
            for (int i = 0; i < 6; i++) if (current[((FORGE_AUDIO_CATEGORY)i).ToString()] != null && !(current[((FORGE_AUDIO_CATEGORY)i).ToString()] is JObject)) return "Malformed category defaults were retained.";
            return null;
        }
        /// <summary>Checks that every requested category volume is finite and within the normalized range.</summary>
        /// <param name="volumes">The normalized category volume values to check.</param>
        /// <returns>True if each supplied volume is finite and within zero to one.</returns>
        private static bool ValidVolumes(float[] volumes) { foreach (float value in volumes) if (!AudioValidation.Finite(value) || value < 0 || value > 1) return false; return true; }
        /// <summary>Reads the explicit optional pooling setup without writing or initialising FMOD.</summary>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public static bool ReadFmodPoolingEnabled()
        {
            var value = Payload()["fmodObjectPoolingEnabled"];
            if (value != null && value.Type != JTokenType.Boolean) throw new InvalidDataException("FMOD Object Pooling setup must be a boolean.");
            return value != null && (bool)value;
        }
        /// <summary>Changes only the owned setup flag for the next Audio start, preserving other defaults and the current enabled state.</summary>
        /// <param name="enabled">Requested enabled preference; provider startup and cleanup retain the owning lifecycle checks.</param>
        public static void SetFmodPoolingEnabled(bool enabled)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Pooling setup is edited only in Edit Mode.");
            if (enabled && !AudioSetup.PoolingAvailable(out string reason)) throw new InvalidOperationException(reason);
            var payload = Payload();
            var current = payload["fmodObjectPoolingEnabled"];
            if (current != null && current.Type != JTokenType.Boolean) throw new InvalidDataException("Malformed pooling setup was retained.");
            payload["fmodObjectPoolingEnabled"] = enabled;
            Store.SaveJson<AudioPreferences.PayloadShape>(AudioBrick.PackageId, payload.ToString(Formatting.None));
        }
        /// <summary>Replaces only six owned default volume/mute fields if their snapshot is still current, preserving foreign data.</summary>
        /// <param name="expected">Caller-supplied JObject input selecting the expected for this operation.</param>
        /// <param name="volumes">Caller-supplied float[] input selecting the volumes for this operation.</param>
        /// <param name="muted">Caller-supplied bool[] input selecting the muted for this operation.</param>
        public static void Save(JObject expected, float[] volumes, bool[] muted)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Shared defaults are edited only in Edit Mode.");
            if (expected == null || volumes == null || muted == null || volumes.Length != 6 || muted.Length != 6) throw new ArgumentException("Six explicit category defaults are required.");
            if (!ValidVolumes(volumes)) throw new ArgumentException("Default volumes must be finite values from zero to one.");
            var payload = Payload(); var current = payload["audioDefaults"] as JObject ?? new JObject();
            if (payload["audioDefaults"] != null && !(payload["audioDefaults"] is JObject)) throw new InvalidDataException("Malformed shared defaults were retained.");
            if (!JToken.DeepEquals(current, expected)) throw new InvalidOperationException("Shared defaults changed since opening. Reopen the Audio window before applying your edits.");
            for (int i = 0; i < 6; i++)
            {
                string key = ((FORGE_AUDIO_CATEGORY)i).ToString();
                if (current[key] != null && !(current[key] is JObject)) throw new InvalidDataException("Malformed category defaults were retained.");
                var category = current[key] as JObject ?? new JObject(); category["volume"] = volumes[i]; category["muted"] = muted[i]; current[key] = category;
            }
            payload["audioDefaults"] = current; Store.SaveJson<AudioPreferences.PayloadShape>(AudioBrick.PackageId, payload.ToString(Formatting.None));
        }
    }
}
