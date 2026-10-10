// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
/// <summary>Background Editor operation checks; no desktop input, visual acceptance or listening claim.</summary>
public sealed class AudioBackendPlayTests
{
#if GEURTS_AUDIO_FMOD_VALIDATION
    /// <summary>Restores only the marked fixture's enabled services after a preceding shutdown/restart acceptance probe.</summary>
    [SetUp] public void PrepareEnabledNativeFixture()
    {
        string root = System.IO.Path.GetDirectoryName(Application.dataPath);
        if (!System.IO.File.Exists(System.IO.Path.Combine(root, "AUDIO_BACKEND_VALIDATION_ONLY.txt"))) throw new System.InvalidOperationException("Explicit isolated fixture marker required.");
        var store = new Geurts.GameForge.God.BrickSettingsStore(System.IO.Path.Combine(root, "ProjectSettings/GeurtsGameForge"));
        store.SetEnabled("com.geurts.gameforge.audio", true); store.SetEnabled("com.geurts.gameforge.objectpooling", true);
    }
#endif
    /// <summary>Requires every production-service ownership observation to complete successfully.</summary>
    /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
    [UnityTest]
    public IEnumerator SelectedBackendsOwnAndCleanTheirPlayback()
    {
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/Test/SCN_Audio_Validation.unity"); yield return new EnterPlayMode();
        float deadline = Time.realtimeSinceStartup + 65; while (!AudioBackendProbe.Complete && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(AudioBackendProbe.Complete, Is.True, "Backend probe timed out."); Assert.That(AudioBackendProbe.Failure, Is.Null); yield return new ExitPlayMode();
    }
#if GEURTS_AUDIO_FMOD_VALIDATION
    /// <summary>Runs native parameters, controllers, snapshot ducking and 1000-cycle ownership against real fixture banks.</summary>
    [UnityTest]
    public IEnumerator NativeControllersAndParametersRetainOwnership()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var bootstrapOwner = new GameObject("CTRL_Audio_FmodValidationBootstrap"); bootstrapOwner.SetActive(false);
        var bootstrap = bootstrapOwner.AddComponent<Geurts.GameForge.God.ForgeBootstrap>();
        using (var source = new UnityEditor.SerializedObject(bootstrap)) { source.FindProperty("_loadOnStart").boolValue = false; source.ApplyModifiedPropertiesWithoutUndo(); }
        bootstrapOwner.SetActive(true);
        new GameObject("native_audio_acceptance", typeof(AudioPlayerProbe));
        yield return new EnterPlayMode();
        float deadline = Time.realtimeSinceStartup + 65;
        while (!AudioPlayerProbe.Complete && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(AudioPlayerProbe.Complete, Is.True, "Native controller probe timed out.");
        Assert.That(AudioPlayerProbe.Failure, Is.Null); yield return new ExitPlayMode();
    }
#endif
    /// <summary>Always releases the isolated Play session.</summary>
    /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
    [UnityTearDown] public IEnumerator Cleanup() { if (UnityEditor.EditorApplication.isPlaying) yield return new ExitPlayMode(); }
}
