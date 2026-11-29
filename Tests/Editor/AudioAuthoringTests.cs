// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Geurts.GameForge.Audio.Editor;
using Geurts.GameForge.God;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
namespace Geurts.GameForge.Audio.Tests
{
    /// <summary>Actual shared-rule, native authoring, correction/Undo and resource-lifetime regressions.</summary>
    public sealed class AudioAuthoringTests
    {
        /// <summary>Checks real Toolkit layout in an offscreen target without opening or focusing any native Editor window.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest]
        public IEnumerator OffscreenPanelKeepsHeaderCalloutsTabsAndActionsSeparate()
        {
            var window = ScriptableObject.CreateInstance<AudioWindow>();
            var host = new GameObject("audio_layout_fixture");
            var settings = ScriptableObject.CreateInstance<PanelSettings>();
            var target = new RenderTexture(1000, 760, 0); target.Create();
            settings.targetTexture = target;
            settings.scaleMode = PanelScaleMode.ConstantPixelSize;
            var document = host.AddComponent<UIDocument>(); document.panelSettings = settings;
            var service = AudioService.Current; int? active = service?.ActiveCount;
            var scene = SceneManager.GetActiveScene(); bool dirty = scene.isDirty;
            try
            {
                window.CreateGUI();
                document.rootVisualElement.Add(window.rootVisualElement);
                var root = window.rootVisualElement;
                root.style.flexGrow = 0;
                // Editor's System Normal font has no runtime face. Use Unity's embedded face for this offscreen fixture.
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                root.style.unityFontDefinition = FontDefinition.FromFont(font);
                foreach (var size in new[] { new Vector2(719, 412), new Vector2(440, 440), new Vector2(1000, 760), new Vector2(320, 360) })
                {
                    root.style.width = size.x; root.style.height = size.y;
                    for (int frame = 0; frame < 8; frame++) { EditorApplication.QueuePlayerLoopUpdate(); yield return null; }
                    Assert.That(root.panel, Is.Not.Null, "Requires an attached offscreen Toolkit panel, not an unshown tree.");
                    var header = root.Q("audio_header"); var tabs = root.Q("audio_tabs");
                    var form = root.Q<ScrollView>("audio_content"); var actions = root.Q<ScrollView>("audio_actions");
                    Assert.That(header.worldBound.height, Is.GreaterThan(60), size.ToString());
                    Assert.That(header.worldBound.yMax, Is.LessThanOrEqualTo(tabs.worldBound.yMin + .5f), size.ToString());
                    Assert.That(tabs.worldBound.yMax, Is.LessThanOrEqualTo(form.worldBound.yMin + .5f), size.ToString());
                    Assert.That(form.worldBound.height, Is.GreaterThan(40), size.ToString());
                    Assert.That(form.worldBound.yMax, Is.LessThanOrEqualTo(actions.worldBound.yMin + .5f), size.ToString());
                    Assert.That(actions.worldBound.yMax, Is.LessThanOrEqualTo(root.worldBound.yMax + .5f), size.ToString());
                    var headerLabels = header.Query<Label>().ToList();
                    for (int i = 1; i < headerLabels.Count; i++)
                        Assert.That(headerLabels[i - 1].worldBound.yMax, Is.LessThanOrEqualTo(headerLabels[i].worldBound.yMin + .5f), "Header text overlaps at " + size);
                    var result = root.Q<Label>("audio_result"); var box = result.GetFirstAncestorOfType<HelpBox>();
                    Assert.That(box, Is.Not.Null);
                    Assert.That(box.Query<Label>().ToList().Count, Is.EqualTo(1), "One native wrapping column owns all callout text.");
                    var icon = box.Q(className: "unity-help-box__icon");
                    Assert.That(icon.worldBound.xMax, Is.LessThanOrEqualTo(result.worldBound.xMin + .5f), "Severity icon overlaps callout text.");
                    string evidence = Environment.GetEnvironmentVariable("GEURTS_AUDIO_LAYOUT_EVIDENCE");
                    if (!string.IsNullOrEmpty(evidence))
                    {
                        Directory.CreateDirectory(evidence);
                        var capture = new Texture2D((int)size.x, (int)size.y, TextureFormat.RGBA32, false);
                        var previous = RenderTexture.active;
                        try
                        {
                            RenderTexture.active = target;
                            capture.ReadPixels(new Rect(0, target.height - size.y, size.x, size.y), 0, 0); capture.Apply();
                            Assert.That(capture.GetPixels32().Count(pixel => pixel.r > 150 && pixel.g > 150 && pixel.b > 150), Is.GreaterThan(100), "The capture must contain rendered text/icons, not an empty surface.");
                            File.WriteAllBytes(Path.Combine(evidence, "panel_" + (int)size.x + "x" + (int)size.y + ".png"), capture.EncodeToPNG());
                        }
                        finally { RenderTexture.active = previous; Object.DestroyImmediate(capture); }
                    }
                }
                Assert.That(AudioService.Current, Is.SameAs(service)); Assert.That(service?.ActiveCount, Is.EqualTo(active));
                Assert.That(scene.isDirty, Is.EqualTo(dirty));
            }
            finally
            {
                Object.DestroyImmediate(window); Object.DestroyImmediate(host); Object.DestroyImmediate(settings);
                target.Release(); Object.DestroyImmediate(target);
            }
        }
        /// <summary>Reads a private Audio window field for an isolated authoring assertion.</summary>
        /// <param name="window">The disposable Audio window.</param>
        /// <param name="name">The fixture field to read.</param>
        /// <returns>The current value in that window.</returns>
        private static object Field(AudioWindow window, string name) => typeof(AudioWindow).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(window);
        /// <summary>Assigns an isolated draft value to a private Audio window field.</summary>
        /// <param name="window">The disposable Audio window.</param>
        /// <param name="name">The fixture field to set.</param>
        /// <param name="value">The draft value supplied by the test.</param>
        private static void Set(AudioWindow window, string name, object value) => typeof(AudioWindow).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(window, value);
        /// <summary>Calls a private Audio window lifecycle method in the test fixture.</summary>
        /// <param name="window">The disposable Audio window.</param>
        /// <param name="name">The lifecycle method to invoke.</param>
        private static void Call(AudioWindow window, string name) => typeof(AudioWindow).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(window, null);
        /// <summary>Asserts collected Source Rules Retain Fail First Contracts Without Repair Or Playback using isolated fixture state.</summary>
        [Test] public void CollectedSourceRulesRetainFailFirstContractsWithoutRepairOrPlayback()
        {
            var sound = ScriptableObject.CreateInstance<AudioSoundDefinition>(); var project = ScriptableObject.CreateInstance<AudioProjectConfiguration>(); var library = ScriptableObject.CreateInstance<SoundLibrary>();
            try
            {
                sound.Id = " invalid "; sound.Mode = (AUDIO_PLAYBACK_MODE)999; sound.Gain = float.NaN; sound.Parameters = null; sound.BackendAssignments = null;
                project.Library = library; library.Sounds = new[] { sound, null }; project.ManagedCapacity = 0; project.PreparationTimeout = float.NaN; project.BackendConfigurations = null;
                string original = EditorJsonUtility.ToJson(sound); var service = AudioService.Current; int? count = service?.ActiveCount;
                Assert.That(AudioSourceRules.Sound(sound).Count, Is.EqualTo(4)); Assert.That(AudioSourceRules.Project(project).Count, Is.GreaterThanOrEqualTo(7));
                Assert.That(sound.ValidateShared(), Is.EqualTo("Assign a stable sound ID without surrounding spaces."));
                Assert.That(project.ValidateShared(), Is.EqualTo(sound.ValidateShared())); Assert.That(library.TryBuild(out _, out string error), Is.False); Assert.That(error, Is.EqualTo(sound.ValidateShared()));
                Assert.That(AudioAuthoringRules.Evaluate(sound).First().Findings.Select(item => item.Section), Does.Contain("Backend assignments"));
                Assert.That(EditorJsonUtility.ToJson(sound), Is.EqualTo(original)); Assert.That(AudioService.Current, Is.SameAs(service)); Assert.That(service?.ActiveCount, Is.EqualTo(count));
            }
            finally { Object.DestroyImmediate(project); Object.DestroyImmediate(library); Object.DestroyImmediate(sound); }
        }
        /// <summary>Asserts dialogue And Interface Admission Share Runtime Rules And Retain Ignored Scope using isolated fixture state.</summary>
        [Test] public void DialogueAndInterfaceAdmissionShareRuntimeRulesAndRetainIgnoredScope()
        {
            var sound = ScriptableObject.CreateInstance<AudioSoundDefinition>(); var line = ScriptableObject.CreateInstance<DialogueLineDefinition>(); var owner = new GameObject("UI_Audio_AuthoringTest");
            try
            {
                sound.Id = "cue"; sound.Category = FORGE_AUDIO_CATEGORY.MUSIC; sound.Mode = AUDIO_PLAYBACK_MODE.LOOP_3D;
                line.Sound = sound; line.Channel = ""; line.Policy = (AUDIO_DIALOGUE_POLICY)999;
                Assert.That(AudioSourceRules.Dialogue(line).Count, Is.EqualTo(2)); Assert.That(line.Validate(), Is.EqualTo(AudioSourceRules.Dialogue(line)[0].Message)); Assert.That(AudioSourceRules.InterfaceCue(sound), Is.False);
                var view = owner.AddComponent<AudioInterfaceBinding>(); view.ClickSound = sound; view.HoverEnabled = false;
                var findings = AudioAuthoringRules.Evaluate(view).First().Findings;
                Assert.That(findings.Any(item => item.Field == "ClickSound"), Is.True); Assert.That(findings.Any(item => item.Field == "HoverSound"), Is.False);
                view.HoverEnabled = true; Assert.That(AudioAuthoringRules.Evaluate(view).First().Findings.Any(item => item.Field == "HoverSound"), Is.True);
                Assert.That(AudioAuthoringRules.Evaluate(view).Last().State, Is.EqualTo(FORGE_AUTHORING_STATE.NOT_CHECKED));
            }
            finally { Object.DestroyImmediate(owner); Object.DestroyImmediate(line); Object.DestroyImmediate(sound); }
        }
        /// <summary>Asserts closed Sections Expose Shared Errors And Rebuild Retains Defaults Draft using isolated fixture state.</summary>
        [Test] public void ClosedSectionsExposeSharedErrorsAndRebuildRetainsDefaultsDraft()
        {
            var project = ScriptableObject.CreateInstance<AudioProjectConfiguration>(); var library = ScriptableObject.CreateInstance<SoundLibrary>(); var sound = ScriptableObject.CreateInstance<AudioSoundDefinition>();
            var listenerOwner = new GameObject("AUD_Audio_AuthoringListener"); var window = ScriptableObject.CreateInstance<AudioWindow>();
            var service = AudioService.Current; int? voices = service?.ActiveCount;
            try
            {
                sound.Id = "valid_id"; library.Sounds = new[] { sound }; project.Library = library;
                Set(window, "_configuration", project); Set(window, "_listener", listenerOwner.AddComponent<AudioListener>()); window.CreateGUI();
                var root = window.rootVisualElement; var binding = root.Q<Foldout>("audio_binding"); binding.value = false;
                Assert.That(binding.text, Does.Contain("Error")); Assert.That(binding.Q<Toggle>().Q<Image>().image, Is.Not.Null); Assert.That(root.Q<Label>("audio_result").text, Does.Contain("explicit action"));
                Set(window, "_activeTab", 2); Call(window, "RefreshTabs");
                Assert.That(root.Q<Button>("audio_tab_0").text, Does.Contain("Error")); Assert.That(root.Q<Button>("audio_tab_0").Q<Image>().image, Is.Not.Null);
                var saveDefaults = root.Query<Button>().ToList().Single(button => button.text == "Save shared defaults for next start");
                Assert.That(saveDefaults.GetFirstAncestorOfType<Foldout>(), Is.Null); Assert.That(root.Q<Label>("audio_result").GetFirstAncestorOfType<ScrollView>().name, Is.EqualTo("audio_actions"));
                var oldCaches = ((IEnumerable)Field(window, "_validation")).Cast<ForgeAuthoringValidation>().ToArray();
                var volumes = (float[])Field(window, "_defaultVolumes"); volumes[2] = .37f; window.CreateGUI();
                Assert.That(((float[])Field(window, "_defaultVolumes"))[2], Is.EqualTo(.37f)); Assert.Throws<ObjectDisposedException>(() => oldCaches[0].Refresh());
                ((float[])Field(window, "_defaultVolumes"))[3] = float.NaN; Call(window, "Invalidate"); Call(window, "RefreshTabs");
                Assert.That(root.Q<Button>("audio_tab_1").text, Does.Contain("Error"), "An invalid hidden defaults draft remains discoverable while Runtime is selected.");
                Assert.That(AudioService.Current, Is.SameAs(service)); Assert.That(service?.ActiveCount, Is.EqualTo(voices));
            }
            finally { Object.DestroyImmediate(window); Object.DestroyImmediate(listenerOwner); Object.DestroyImmediate(project); Object.DestroyImmediate(library); Object.DestroyImmediate(sound); }
        }
        /// <summary>Asserts embedded Owner Rebuild Cannot Restore Package Operations And Standalone Keeps Them using isolated fixture state.</summary>
        [Test] public void EmbeddedOwnerRebuildCannotRestorePackageOperationsAndStandaloneKeepsThem()
        {
            var embedded = ScriptableObject.CreateInstance<AudioWindow>(); var standalone = ScriptableObject.CreateInstance<AudioWindow>();
            try
            {
                embedded.hideFlags = HideFlags.HideAndDontSave;
                embedded.CreateGUI(); standalone.CreateGUI();
                Assert.That(embedded.rootVisualElement.Query<VisualElement>(className: "forge-package-management").ToList(), Is.Empty);
                Assert.That(standalone.rootVisualElement.Query<VisualElement>(className: "forge-package-management").ToList().Count, Is.EqualTo(2));
                var oldCaches = ((IEnumerable)Field(embedded, "_validation")).Cast<ForgeAuthoringValidation>().ToArray();
                embedded.CreateGUI();
                Assert.That(embedded.rootVisualElement.Query<VisualElement>(className: "forge-package-management").ToList(), Is.Empty);
                Assert.Throws<ObjectDisposedException>(() => oldCaches[0].Refresh());
                Assert.That(standalone.rootVisualElement.Query<VisualElement>(className: "forge-package-management").ToList().Count, Is.EqualTo(2));
            }
            finally { Object.DestroyImmediate(embedded); Object.DestroyImmediate(standalone); }
        }
        /// <summary>Asserts relevant Undo Corrects Cached Owner Findings And Multiple Selections Keep Names using isolated fixture state.</summary>
        [Test] public void RelevantUndoCorrectsCachedOwnerFindingsAndMultipleSelectionsKeepNames()
        {
            var first = new GameObject("AUD_Audio_FirstOwner"); var second = new GameObject("AUD_Audio_SecondOwner"); var sound = ScriptableObject.CreateInstance<AudioSoundDefinition>(); UnityEditor.Editor editor = null;
            try
            {
                var one = first.AddComponent<AudioEmitter>(); var two = second.AddComponent<AudioEmitter>(); sound.Id = "valid_sound"; one.Sound = sound;
                editor = UnityEditor.Editor.CreateEditor(new Object[] { one, two });
                var evaluate = editor.GetType().GetMethod("EvaluateAuthoring", BindingFlags.NonPublic | BindingFlags.Instance);
                var results = ((IEnumerable<ForgeAuthoringObjectResult>)evaluate.Invoke(editor, null)).ToArray();
                Assert.That(results.Any(result => result.Owner.Contains(first.name)), Is.True); Assert.That(results.Any(result => result.Owner.Contains(second.name) && result.Findings.Any()), Is.True);
                using (var cache = new ForgeAuthoringValidation(() => AudioAuthoringRules.Evaluate(two)))
                {
                    Assert.That(cache.Summary().Severity, Is.EqualTo(FORGE_AUTHORING_SEVERITY.ERROR));
                    Undo.RecordObject(two, "Correct Audio source"); two.Sound = sound; EditorUtility.SetDirty(two); Undo.FlushUndoRecordObjects(); cache.Invalidate();
                    Assert.That(cache.Summary().FindingCount, Is.Zero); Undo.PerformUndo(); Assert.That(cache.Summary().FindingCount, Is.GreaterThan(0));
                }
            }
            finally { if (editor) Object.DestroyImmediate(editor); Object.DestroyImmediate(first); Object.DestroyImmediate(second); Object.DestroyImmediate(sound); }
        }
        /// <summary>Asserts reload Release Disposes Caches And Late Creation Cannot Reacquire Them using isolated fixture state.</summary>
        [Test] public void ReloadReleaseDisposesCachesAndLateCreationCannotReacquireThem()
        {
            var window = ScriptableObject.CreateInstance<AudioWindow>();
            try
            {
                window.CreateGUI(); var caches = ((IEnumerable)Field(window, "_validation")).Cast<ForgeAuthoringValidation>().ToArray(); Assert.That(caches.Length, Is.GreaterThan(4));
                Call(window, "ReleaseResources"); foreach (var cache in caches) Assert.Throws<ObjectDisposedException>(() => cache.Refresh());
                window.CreateGUI(); Assert.That(((IList)Field(window, "_validation")).Count, Is.Zero); Call(window, "Refresh");
            }
            finally { Object.DestroyImmediate(window); }
        }
        /// <summary>Asserts authored Owner Outside Bootstrap Rejects Before Scene Or Backend Mutation using isolated fixture state.</summary>
        [Test] public void AuthoredOwnerOutsideBootstrapRejectsBeforeSceneOrBackendMutation()
        {
            Scene previous = SceneManager.GetActiveScene(); Scene temporary = EditorSceneManager.NewPreviewScene();
            GameObject owner = null, bootstrapObject = null;
            try
            {
                Scene bootstrap;
                try { bootstrap = ForgeBootstrap.RequireOwnershipScene(); }
                catch (InvalidOperationException) { bootstrapObject = new GameObject("CTRL_Audio_TestBootstrap"); SceneManager.MoveGameObjectToScene(bootstrapObject, previous); bootstrapObject.AddComponent<ForgeBootstrap>(); bootstrap = previous; }
                owner = new GameObject("CTRL_Audio_TestOwner"); SceneManager.MoveGameObjectToScene(owner, bootstrap);
                Assert.That(AudioSourceRules.BindingOwnership(owner), Is.Null);
                Scene wrong = temporary;
                SceneManager.MoveGameObjectToScene(owner, wrong); int roots = wrong.rootCount;
                Assert.That(AudioSourceRules.BindingOwnership(owner), Is.Not.Null); Assert.That(wrong.rootCount, Is.EqualTo(roots)); Assert.That(owner.scene, Is.EqualTo(wrong));
            }
            finally { if (owner) Object.DestroyImmediate(owner); if (bootstrapObject) Object.DestroyImmediate(bootstrapObject); EditorSceneManager.ClosePreviewScene(temporary); }
        }
        /// <summary>Asserts public Asset Creation Persists Library And Refuses Existing Identity Or Outside Paths using isolated fixture state.</summary>
        [Test] public void PublicAssetCreationPersistsLibraryAndRefusesExistingIdentityOrOutsidePaths()
        {
            string folder = "Assets/AudioAuthoringTest_" + Guid.NewGuid().ToString("N"); AssetDatabase.CreateFolder("Assets", Path.GetFileName(folder));
            try
            {
                string path = folder + "/DATA_Audio_UnityConfiguration.asset"; var configuration = AudioSetup.CreateConfiguration(path); string guid = AssetDatabase.AssetPathToGUID(path); byte[] bytes = File.ReadAllBytes(path);
                Assert.That(configuration.Library.name, Is.EqualTo("DATA_Audio_SoundLibrary")); Assert.That(AssetDatabase.LoadAllAssetsAtPath(path), Does.Contain(configuration.Library));
                Assert.Throws<InvalidOperationException>(() => AudioSetup.CreateConfiguration(path)); Assert.That(AssetDatabase.AssetPathToGUID(path), Is.EqualTo(guid)); Assert.That(File.ReadAllBytes(path), Is.EqualTo(bytes));
                Assert.Throws<ArgumentException>(() => AudioSetup.CreateConfiguration("Assets/../outside.asset")); Assert.Throws<ArgumentException>(() => AudioSetup.CreateConfiguration("Packages/forbidden.asset"));
            }
            finally { AssetDatabase.DeleteAsset(folder); }
        }
    }
}
