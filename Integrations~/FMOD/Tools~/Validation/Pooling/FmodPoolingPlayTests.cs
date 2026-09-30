// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Runs real bank-backed pooling playback without desktop interaction in the explicitly marked fixture.</summary>
public sealed class FmodPoolingPlayTests
{
    /// <summary>Starts the prepared probe scene and requires its complete event ownership report.</summary>
    [UnityTest] public IEnumerator RealFmodPoolingOwnership()
    {
        Assert.That(System.IO.File.Exists(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath), "OBJECT_POOLING_VALIDATION_ONLY.txt")), Is.True);
        EditorSettings.enterPlayModeOptionsEnabled = false;
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/Boot/SCN_BigBang.unity");
        yield return new EnterPlayMode();
        float deadline = Time.realtimeSinceStartup + 90;
        while (!FmodPoolingProbe.Complete && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(FmodPoolingProbe.Complete, Is.True, "FMOD probe timed out.");
        Assert.That(FmodPoolingProbe.Failure, Is.Null);
        yield return new ExitPlayMode();
    }
    /// <summary>Releases the isolated test's Play session even on failure.</summary>
    [UnityTearDown] public IEnumerator Cleanup() { if (EditorApplication.isPlaying) yield return new ExitPlayMode(); }
}
