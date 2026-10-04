// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using Newtonsoft.Json.Linq;

namespace Geurts.GameForge.Audio.Editor
{
    /// <summary>New Unity outputs use bounded typed names. Authored paths and existing generated identities are retained.</summary>
    internal static class AudioOutputPaths
    {
        public static string SoundName(string id)
        {
            string words = string.Concat((id ?? "").Split('_').Where(word => word.Length > 0).Select(word => char.ToUpperInvariant(word[0]) + word.Substring(1)));
            string name = "DATA_Audio_FmodSound_" + words;
            if (name.Length <= 64) return name;
            using (var hash = SHA256.Create()) return name.Substring(0, 51) + "_" + BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(id ?? ""))).Replace("-", "").Substring(0, 12);
        }
        public static string Generated(JObject ownership, string legacy, string typed) => ownership[legacy] != null || !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(legacy)) || File.Exists(AudioContentImport.Resolve(legacy, "Assets/_Project/Data/Audio")) ? legacy : typed;
        public static string RequireUnityOutput(string path)
        {
            string full = AudioContentImport.Resolve(path, "Assets/_Project/Data/Audio");
            if (!path.EndsWith(".asset", StringComparison.Ordinal)) throw new InvalidDataException("Select .asset destinations.");
            if ((full + ".meta").Length >= 260) throw new InvalidDataException("Choose a shorter Unity asset destination; its asset and metadata paths must remain below 260 characters.");
            return full;
        }
    }
}
