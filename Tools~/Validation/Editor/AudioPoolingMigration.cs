// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;
using UnityEngine.SceneManagement;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

/// <summary>Explicit one-use atomic migration through UPM. Copy into the intended project's Editor tools only for a user-authorized migration, then remove it.</summary>
[InitializeOnLoad]
public static class AudioPoolingMigration
{
    private const string Key = "Geurts.AudioPoolingMigration.";
    private const string Legacy = "com.geurts.gameforge.objectpooling.fmod";
    private static readonly string Root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    private static readonly string Queue = Path.Combine(Root, "Library/GeurtsAudioPoolingMigration");
    private static AddAndRemoveRequest _request;
    private static double _next;
    [Serializable] public sealed class Target { public string id, version, commit; }
    [Serializable] public sealed class Plan { public string projectRoot; public Target[] targets; }
    [Serializable] private sealed class Evidence { public bool passed, scenesPreserved, settingsPreserved; public string message; public Target[] resolved; }
    static AudioPoolingMigration() { EditorApplication.update += Poll; }
    private static string Scenes() => string.Join("\n", Enumerable.Range(0, SceneManager.sceneCount).Select(i => { var scene = SceneManager.GetSceneAt(i); return scene.handle + "|" + scene.path + "|" + scene.isDirty + "|" + scene.isLoaded + "|" + (scene == SceneManager.GetActiveScene()); }));
    private static string Settings()
    {
        using (var hash = SHA256.Create())
            return string.Join("\n", new[] { "com.geurts.gameforge.audio", "com.geurts.gameforge.god", "com.geurts.gameforge.objectpooling" }.Select(id => {
                string path = Path.Combine(Root, "ProjectSettings/GeurtsGameForge", id + ".json");
                return id + ":" + (File.Exists(path) ? Convert.ToBase64String(hash.ComputeHash(File.ReadAllBytes(path))) : "absent");
            }));
    }
    private static void Poll()
    {
        if (EditorApplication.timeSinceStartup < _next) return;
        _next = EditorApplication.timeSinceStartup + 1;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        string requestPath = Path.Combine(Queue, "request.json");
        if (!SessionState.GetBool(Key + "Active", false))
        {
            if (!File.Exists(requestPath)) return;
            try
            {
                string json = File.ReadAllText(requestPath); var plan = JsonUtility.FromJson<Plan>(json);
                if (!string.Equals(plan.projectRoot, Root, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Request identifies a different project.");
                string[] ids = { "com.geurts.gameforge.god", "com.geurts.gameforge.objectpooling", "com.geurts.gameforge.audio" };
                if (plan.targets == null || plan.targets.Length != 3 || !ids.OrderBy(x => x).SequenceEqual(plan.targets.Select(t => t.id).OrderBy(x => x))) throw new InvalidOperationException("Exactly God, Object Pooling and Audio must be specified.");
                foreach (var target in plan.targets)
                    if (target.commit == null || target.commit.Length != 40 || !target.commit.All(Uri.IsHexDigit) || !Version.TryParse(target.version, out _)) throw new InvalidOperationException("Each target requires an immutable Git commit and version.");
                // Record intent before dispatch. A domain reload verifies reality and never repeats a mutation.
                File.Move(requestPath, Path.Combine(Queue, "dispatched.json"));
                SessionState.SetString(Key + "Plan", json); SessionState.SetString(Key + "Scenes", Scenes()); SessionState.SetString(Key + "Settings", Settings());
                SessionState.SetString(Key + "Started", DateTime.UtcNow.ToString("O")); SessionState.SetBool(Key + "Active", true);
                var installed = PackageInfo.GetAllRegisteredPackages();
                _request = Client.AddAndRemove(plan.targets.Select(t => "https://github.com/Geurtsy/" + t.id + ".git#" + t.commit).ToArray(), installed.Any(p => p.name == Legacy) ? new[] { Legacy } : Array.Empty<string>());
            }
            catch (Exception error) { Finish(false, error.ToString(), null); }
            return;
        }
        try
        {
            var plan = JsonUtility.FromJson<Plan>(SessionState.GetString(Key + "Plan", ""));
            if (DateTime.UtcNow - DateTime.Parse(SessionState.GetString(Key + "Started", "")) > TimeSpan.FromMinutes(15)) throw new TimeoutException("Migration did not resolve the exact requested releases. Inspect UPM and the retained request; it was not repeated.");
            if (_request != null && !_request.IsCompleted) return;
            if (_request != null && _request.Status == StatusCode.Failure) throw new InvalidOperationException(_request.Error.message);
            var installed = PackageInfo.GetAllRegisteredPackages();
            bool exact = !installed.Any(p => p.name == Legacy) && plan.targets.All(t => installed.Any(p => p.name == t.id && p.version == t.version && p.source == PackageSource.Git && p.git?.hash == t.commit));
            if (exact) { Finish(true, "UPM resolved all three exact Git releases and removed the separate FMOD package.", plan.targets); return; }
        }
        catch (Exception error) { Finish(false, error.ToString(), null); }
    }
    private static void Finish(bool passed, string message, Target[] resolved)
    {
        Directory.CreateDirectory(Queue);
        bool scenes = SessionState.GetString(Key + "Scenes", "") == Scenes(), settings = SessionState.GetString(Key + "Settings", "") == Settings();
        File.WriteAllText(Path.Combine(Queue, "result.json"), JsonUtility.ToJson(new Evidence { passed = passed && scenes && settings, message = message, scenesPreserved = scenes, settingsPreserved = settings, resolved = resolved }, true));
        SessionState.SetBool(Key + "Active", false); EditorApplication.update -= Poll; _request = null;
    }
}
