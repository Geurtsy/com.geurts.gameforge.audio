// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.Audio.Tests
{
    /// <summary>Opt-in test-only request consumed once after compilation. Never sends desktop input or enters Play Mode.</summary>
    [InitializeOnLoad]
    internal static class AudioHeadlessTestRequest
    {
        private static readonly string _root = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/GeurtsAudioValidation"));
        static AudioHeadlessTestRequest() { EditorApplication.delayCall += Consume; }
        private static void Consume()
        {
            string request = Path.Combine(_root, "request.txt");
            if (!File.Exists(request) || File.ReadAllText(request).Trim() != "AudioHeadless" || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { EditorApplication.delayCall += Consume; return; }
            File.Move(request, Path.Combine(_root, "request-running-" + System.Guid.NewGuid().ToString("N") + ".txt"));
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            api.RegisterCallbacks(new Results(api));
            api.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode, assemblyNames = new[] { "Geurts.GameForge.Audio.Editor.Tests" }, categoryNames = new[] { "AudioHeadless" } }));
        }
        private static string Scenes() => string.Join("\n", Enumerable.Range(0, SceneManager.sceneCount).Select(i => { var scene = SceneManager.GetSceneAt(i); return scene.handle + "|" + scene.path + "|" + scene.isLoaded + "|" + scene.isDirty + "|" + (scene == SceneManager.GetActiveScene()); }));
        private sealed class Results : ICallbacks
        {
            private readonly TestRunnerApi _api;
            private readonly string _before = Scenes();
            internal Results(TestRunnerApi api) { this._api = api; }
            /// <summary>Receives test-run startup without changing the current Unity scene arrangement.</summary>
            public void RunStarted(ITestAdaptor testsToRun) { }
            /// <summary>Receives per-test startup without desktop input or scene changes.</summary>
            public void TestStarted(ITestAdaptor test) { }
            /// <summary>Receives per-test completion; the final callback writes the consolidated evidence.</summary>
            public void TestFinished(ITestResultAdaptor result) { }
            /// <summary>Writes actual test results and verifies preservation of open scene state, then releases the test API.</summary>
            public void RunFinished(ITestResultAdaptor result)
            {
                TestRunnerApi.SaveResultToFile(result, Path.Combine(_root, "results.xml"));
                File.WriteAllText(Path.Combine(_root, "summary.txt"), "Passed=" + result.PassCount + "; Failed=" + result.FailCount + "; Skipped=" + result.SkipCount + "; SceneStatePreserved=" + (_before == Scenes()));
                _api.UnregisterCallbacks(this);
                Object.DestroyImmediate(_api);
            }
        }
    }
}
