// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Geurts.GameForge.Audio.Editor;
using Geurts.GameForge.God;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Scripting;
using UnityEngine.UIElements;

namespace Geurts.GameForge.Audio.Tests
{
    /// <summary>Checks package discovery, lifecycle safety, and silent menu opening.</summary>
    public sealed class AudioStarterTests
    {
        /// <summary>Checks the installed package identity, version, mandatory dependency, and stripping declarations.</summary>
        [Test]
        [Category("AudioHeadless")]
        public void PackageContractMatchesManifestAndPreservation()
        {
            var brick = new AudioBrick();
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(AudioBrick).Assembly);
            Assert.That(package, Is.Not.Null, "Run from an installed UPM package, not copied source files.");
            Assert.That(package.name, Is.EqualTo(brick.Id));
            Assert.That(package.version, Is.EqualTo(brick.Version));
            Assert.That(brick.Dependencies, Is.EqualTo(new[] { BrickHost.GodId }));
            Assert.That(package.dependencies.Count(dependency => dependency.name.StartsWith("com.geurts.", StringComparison.Ordinal)), Is.EqualTo(1));
            Assert.That(package.dependencies.Single(dependency => dependency.name == BrickHost.GodId).version, Is.EqualTo("0.27.0"));
            Assert.That(typeof(AudioBrick).GetCustomAttribute<BrickAttribute>(), Is.Not.Null);
            Assert.That(typeof(AudioBrick).GetCustomAttribute<PreserveAttribute>(), Is.Not.Null);
            Assert.That(File.ReadAllText(Path.Combine(package.resolvedPath, "Runtime", "link.xml")), Does.Contain(typeof(AudioBrick).FullName));
            MethodInfo opener = typeof(AudioWindow).GetMethod(nameof(AudioWindow.Open));
            Assert.That(opener.GetCustomAttribute<BrickEditorMenuAttribute>().PackageId, Is.EqualTo(brick.Id));
            Assert.That(opener.GetCustomAttribute<MenuItem>().menuItem, Is.EqualTo("Tools/Geurts Game Forge/Audio"));
        }

        /// <summary>Checks dependency waiting, repeated starts and stops without writing settings or creating gameplay objects.</summary>
        [Test]
        [Category("AudioHeadless")]
        public void LifecycleWaitsForGodAndLeavesProjectContentUnchanged()
        {
            string storePath = Path.Combine(Path.GetTempPath(), "GeurtsStarterTests", Guid.NewGuid().ToString("N"));
            string[] beforeScenes = SceneState();
            ulong[] beforeObjects = SceneObjects();
            var brick = new AudioBrick();
            brick.Stop();
            brick.Stop();
            using (var registry = new BrickRegistry(new BrickSettingsStore(storePath)))
            {
                Assert.That(registry.Register(brick), Is.True);
                Assert.That(registry.Find(brick.Id).Status, Is.EqualTo(BRICK_STATUS.WAITING_FOR_DEPENDENCY));
                registry.Register(new TestGod());
                Assert.That(registry.Find(brick.Id).Status, Is.EqualTo(BRICK_STATUS.RUNNING));
                registry.Unregister(BrickHost.GodId);
                Assert.That(registry.Find(brick.Id).Status, Is.EqualTo(BRICK_STATUS.WAITING_FOR_DEPENDENCY));
                registry.Register(new TestGod());
                Assert.That(registry.Find(brick.Id).Status, Is.EqualTo(BRICK_STATUS.RUNNING));
            }
            Assert.That(Directory.Exists(storePath), Is.False, "Informational registration must not create settings.");
            Assert.That(SceneState(), Is.EqualTo(beforeScenes));
            Assert.That(SceneObjects(), Is.EqualTo(beforeObjects));
        }

        /// <summary>Checks menu reachability, truthful scope, theme reuse, and preservation of existing scene and settings state.</summary>
        [Test]
        [Category("AudioHeadless")]
        public void UnshownSetupTreeIsTruthfulAndReadOnly()
        {
            // Menu metadata is checked separately; this tree test does not open a native view.
            string[] beforeScenes = SceneState();
            ulong[] beforeObjects = SceneObjects();
            string settingsPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ProjectSettings", "GeurtsGameForge", AudioBrick.PackageId + ".json"));
            byte[] beforeSettings = File.Exists(settingsPath) ? File.ReadAllBytes(settingsPath) : null;
            AudioWindow window = null;
            try
            {
                window = ScriptableObject.CreateInstance<AudioWindow>();
                window.CreateGUI();
                VisualElement root = window.rootVisualElement;
                Assert.That(root.ClassListContains(ForgeEditorTheme.RootClass), Is.True);
                Assert.That(root.styleSheets.count, Is.GreaterThan(0));
                Assert.That(root.Q<ScrollView>("audio_content"), Is.Not.Null);
                Assert.That(root.Q<Label>("audio_status"), Is.Not.Null);
                Assert.That(root.Q<Label>("audio_result").text, Does.Contain("explicit action"));
                Assert.That(root.Q<Button>("open_game_forge_god"), Is.Not.Null);
                Assert.That(AudioPreview.Playing, Is.False);
                Assert.That(SceneState(), Is.EqualTo(beforeScenes));
                Assert.That(SceneObjects(), Is.EqualTo(beforeObjects));
                Assert.That(File.Exists(settingsPath) ? File.ReadAllBytes(settingsPath) : null, Is.EqualTo(beforeSettings));
            }
            finally
            {
                if (window != null) UnityEngine.Object.DestroyImmediate(window);
            }
        }

        /// <summary>Builds an unshown Editor element tree and checks optional ownership feedback without native input.</summary>
        [Test, Category("AudioHeadless")]
        public void UnshownPlayerMixReportsSettingsOwnershipWithoutChangingScenes()
        {
            var hostField = typeof(BrickHost).GetField("<Current>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
            var previousHost = BrickHost.Current;
            string storePath = Path.Combine(Path.GetTempPath(), "GeurtsStarterTests", Guid.NewGuid().ToString("N"));
            string[] beforeScenes = SceneState(); ulong[] beforeObjects = SceneObjects();
            AudioWindow window = null;
            using (var registry = new BrickRegistry(new BrickSettingsStore(storePath)))
            {
                try
                {
                    hostField.SetValue(null, registry); registry.Register(new TestGod());
                    window = ScriptableObject.CreateInstance<AudioWindow>(); window.CreateGUI();
                    var ownership = window.rootVisualElement.Q<Label>("audio-mix-ownership");
                    Assert.That(ownership.text, Does.Contain("apply immediately"));
                    registry.Register(new SettingsOwnershipPeer());
                    typeof(AudioWindow).GetMethod("Refresh", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, null);
                    Assert.That(ownership.text, Does.Contain("Settings System controls sound levels"));
                    Assert.That(ownership.text, Does.Contain("Apply"));
                    Assert.That(window.rootVisualElement.Q("audio-player-mix").enabledSelf, Is.False);
                    registry.Unregister("com.geurts.gameforge.audio.testsettings");
                    typeof(AudioWindow).GetMethod("Refresh", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, null);
                    Assert.That(ownership.text, Does.Contain("apply immediately"));
                    Assert.That(AudioPreview.Playing, Is.False);
                    Assert.That(SceneState(), Is.EqualTo(beforeScenes)); Assert.That(SceneObjects(), Is.EqualTo(beforeObjects));
                    Assert.That(Directory.Exists(storePath), Is.False);
                }
                finally { if (window != null) UnityEngine.Object.DestroyImmediate(window); hostField.SetValue(null, previousHost); }
            }
        }
        private sealed class SettingsOwnershipPeer : IBrick, IForgeSettingsProviderRegistry
        {
            public string Id => "com.geurts.gameforge.audio.testsettings"; public string DisplayName => "Test Settings ownership"; public string Version => "1.0.0"; public string[] Dependencies => new[] { BrickHost.GodId };
            public void Start(BrickContext context) => context.Provide<IForgeSettingsProviderRegistry>(this);
            public void Stop() { }
            public IDisposable Register(IForgeSettingsProvider provider) => null;
        }

        private static string[] SceneState()
        {
            return Enumerable.Range(0, SceneManager.sceneCount).Select(index =>
            {
                Scene scene = SceneManager.GetSceneAt(index);
                return scene.handle + "|" + scene.path + "|" + scene.isLoaded + "|" + scene.isDirty + "|" + (scene == SceneManager.GetActiveScene());
            }).ToArray();
        }

        private static ulong[] SceneObjects()
        {
            return Resources.FindObjectsOfTypeAll<GameObject>()
                .Where(item => item.scene.IsValid())
                .Select(item => EntityId.ToULong(item.GetEntityId())).OrderBy(id => id).ToArray();
        }

        /// <summary>Checks executable authoring/template payload paths after splitting the package root.</summary>
        [Test, Category("AudioHeadless")]
        public void NativeAuthoringPayloadComesFromOptionalPackage()
        {
            var assembly = typeof(FmodAudioSetup).Assembly;
            var job = assembly.GetType("Geurts.GameForge.Audio.Editor.AudioAuthoringJob", true);
            string root = (string)job.GetProperty("PackageRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(assembly);
            Assert.That(package.name, Is.EqualTo(AudioSetup.FmodPackageId));
            Assert.That(root, Is.EqualTo(package.resolvedPath));
            Assert.That(File.Exists(Path.Combine(root, "Tools~/AudioAuthoring/InvokeAudioAuthoring.ps1")), Is.True);
            Assert.That(Directory.Exists(Path.Combine(root, "Tools~/AudioAuthoring/Templates/BlankProject")), Is.True);
        }
        // This isolated dependency stub prevents tests from starting God's real project integrations.
        private sealed class TestGod : IBrick
        {
            public string Id => BrickHost.GodId;
            public string DisplayName => "Test God";
            public string Version => "0.20.0";
            public string[] Dependencies => Array.Empty<string>();
            /// <summary>Starts the isolated dependency stub without project integration.</summary>
            public void Start(BrickContext context) { }
            /// <summary>Stops the isolated dependency stub without side effects.</summary>
            public void Stop() { }
        }
    }
}
