// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
/// <summary>Background Editor operation checks; no desktop input, visual acceptance or listening claim.</summary>
public sealed class AudioBackendPlayTests
{
    /// <summary>Requires every production-service ownership observation to complete successfully.</summary>
    [UnityTest]
    public IEnumerator SelectedBackendsOwnAndCleanTheirPlayback()
    {
        EditorSceneManager.OpenScene("Assets/_Project/Testing/Audio/Validation.unity"); yield return new EnterPlayMode();
        float deadline = Time.realtimeSinceStartup + 65; while (!AudioBackendProbe.Complete && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(AudioBackendProbe.Complete, Is.True, "Backend probe timed out."); Assert.That(AudioBackendProbe.Failure, Is.Null); yield return new ExitPlayMode();
    }
    /// <summary>Always releases the isolated Play session.</summary>
    [UnityTearDown] public IEnumerator Cleanup() { if (UnityEditor.EditorApplication.isPlaying) yield return new ExitPlayMode(); }
}
