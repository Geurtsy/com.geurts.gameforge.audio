// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Diagnostics;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEditor.PackageManager;
using UnityEngine;

namespace Geurts.GameForge.Audio.Editor
{
    internal sealed class AudioAuthoringJob : IDisposable
    {
        private Process _process;
        private string _report;
        private string _cancellation;
        internal bool Reported;
        internal bool Finished => _process == null || _process.HasExited;
        internal static string PackageRoot => PackageInfo.FindForAssembly(typeof(AudioAuthoringJob).Assembly).resolvedPath;
        internal static AudioAuthoringJob Start(string operation, string recipe, string studio, string shell)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string package = PackageRoot;
            var job = new AudioAuthoringJob { _report = Path.Combine(root, "Library/GeurtsAudioAuthoring/Reports/" + Guid.NewGuid().ToString("N") + ".json") };
            job._cancellation = job._report + ".cancel";
            var start = new ProcessStartInfo(shell) { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden };
            foreach (string argument in new[] { "-NoProfile", "-NonInteractive", "-File", Path.Combine(package, "Tools~/AudioAuthoring/InvokeAudioAuthoring.ps1"), "-Operation", operation, "-ProjectRoot", root, "-RecipePath", recipe, "-ReportPath", job._report, "-StudioExecutable", studio, "-CancellationPath", job._cancellation }) start.ArgumentList.Add(argument);
            job._process = Process.Start(start);
            return job;
        }
        internal string ReadResult()
        {
            if (!File.Exists(_report)) return "Failed · Authoring ended without a result report. Check the Studio executable and PowerShell execution policy.";
            var result = JObject.Parse(File.ReadAllText(_report));
            return result.Value<string>("outcome") + " / " + string.Join(", ", result["phases"] ?? new JArray()) + "\n" + string.Join("\n", result["errors"] ?? new JArray()) + "\nReport: " + _report;
        }
        internal void Cancel() { if (Finished) return; Directory.CreateDirectory(Path.GetDirectoryName(_cancellation)); File.WriteAllText(_cancellation, "Cancel this authoring job"); }
        /// <summary>Releases the process-monitor handle; an already started authoring job retains its report and is not force-terminated.</summary>
        public void Dispose() { _process?.Dispose(); _process = null; }
    }
}
