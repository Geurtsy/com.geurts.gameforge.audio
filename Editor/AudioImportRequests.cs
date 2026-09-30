// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Geurts.GameForge.Audio.Editor
{
    /// <summary>Processes explicit local Import jobs. Enabled only by the authoring runner's project-local marker.</summary>
    [InitializeOnLoad]
    internal static class AudioImportRequests
    {
        private static readonly string _root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        private static readonly string _queue = Path.Combine(_root, "Library/GeurtsAudioAuthoring/ImportQueue");
        private static double _nextPoll;
        static AudioImportRequests() { EditorApplication.update += Poll; }
        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < _nextPoll) return;
            _nextPoll = EditorApplication.timeSinceStartup + 1;
            if (!Directory.Exists(_queue) || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            foreach (string path in Directory.GetFiles(_queue, "*.request.json"))
            {
                var result = new JObject { ["schemaVersion"] = 1, ["outcome"] = "Failed", ["phases"] = new JArray(), ["errors"] = new JArray() };
                string working = path.Replace(".request.json", ".running.json");
                try
                {
                    File.Move(path, working);
                    var request = JObject.Parse(File.ReadAllText(working));
                    if (request.Value<int>("schemaVersion") != 1 || !string.Equals(request.Value<string>("projectRoot"), _root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Import request does not identify this project.");
                    result["jobId"] = request.Value<string>("jobId");
                    using (var draft = AudioContentImport.Prepare(request.Value<string>("recipePath")))
                    {
                        var asset = AudioContentImport.Apply(draft);
                        result["outcome"] = draft.Outcome; result["phases"] = new JArray("UnityImported");
                        result["assetGuid"] = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(asset));
                    }
                }
                catch (Exception error) { ((JArray)result["errors"]).Add("UNITY_IMPORT_FAILED: " + error.Message); }
                File.WriteAllText(path.Replace(".request.json", ".result.json"), result.ToString(Formatting.Indented));
            }
        }
    }
}
