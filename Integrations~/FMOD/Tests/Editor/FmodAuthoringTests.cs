// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Geurts.GameForge.Audio.Editor;
using Geurts.GameForge.God.Editor;
using Geurts.GameForge.God;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Geurts.GameForge.Audio.Tests
{
    /// <summary>Native Editor regressions for retained authoring state and pure metadata; rendered/physical acceptance is separate.</summary>
    [Category("AudioHeadless")]
    public sealed class FmodAuthoringTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private sealed class CapturedFailure : IForgeLogCapture
        {
            internal readonly System.Collections.Generic.List<ForgeLogMessage> Messages = new System.Collections.Generic.List<ForgeLogMessage>();
            public int ContractVersion => 1;
            /// <summary>Retains the isolated operation message without forwarding it back into Unity.</summary>
            /// <param name="message">The immutable shared logging message emitted by the tested operation.</param>
            public void Capture(ForgeLogMessage message) => Messages.Add(message);
        }
        private static object Field(object owner, string name) => owner.GetType().GetField(name, Private).GetValue(owner);
        private static void Set(object owner, string name, object value) => owner.GetType().GetField(name, Private).SetValue(owner, value);
        private static void Click(Button button)
        { using (var evt = NavigationSubmitEvent.GetPooled()) typeof(Clickable).GetMethod("Invoke", Private).Invoke(button.clickable, new object[] { evt }); }

        /// <summary>Asserts invalid Sources Collect All Findings And Retain First Admission Without Native Acquisition using isolated fixture state.</summary>
        [Test] public void InvalidSourcesCollectAllFindingsAndRetainFirstAdmissionWithoutNativeAcquisition()
        {
            var sound = ScriptableObject.CreateInstance<SoundDefinition>();
            var banks = ScriptableObject.CreateInstance<AudioBankGroup>();
            var service = AudioService.Current;
            try
            {
                sound.Id = " invalid "; sound.Category = Geurts.GameForge.God.FORGE_AUDIO_CATEGORY.MASTER;
                sound.Gain = float.NaN; sound.Parameters = null;
                var issues = sound.DescribeFmodConfiguration().ToArray();
                Assert.That(issues.Select(issue => issue.Field), Does.Contain("Id").And.Contain("Event").And.Contain("BankGroup"));
                Assert.That(issues.Any(issue => issue.Section == "Playback"), Is.True);
                Assert.That(issues.Any(issue => issue.Section == "Backend assignments"), Is.True);
                Assert.That(sound.ValidateFmod(), Is.EqualTo("Assign a stable sound ID without surrounding spaces."));
                banks.Id = "group"; banks.Banks = new[] { null, "Master.bank", "Master", "Master" };
                Assert.That(banks.DescribeConfiguration().Count(), Is.EqualTo(3));
                Assert.That(banks.Validate(), Is.EqualTo("Banks must be simple bank names."));
                Assert.That(AudioService.Current, Is.SameAs(service)); Assert.That(AudioPreview.Playing, Is.False);
            }
            finally { UnityEngine.Object.DestroyImmediate(sound); UnityEngine.Object.DestroyImmediate(banks); }
        }

        /// <summary>Asserts project Collector Handles Every Invalid Category Without Native State Or Mutation using isolated fixture state.</summary>
        [Test] public void ProjectCollectorHandlesEveryInvalidCategoryWithoutNativeStateOrMutation()
        {
            var project = ScriptableObject.CreateInstance<AudioProjectDefinition>(); var library = ScriptableObject.CreateInstance<SoundLibrary>();
            try
            {
                project.Library = library; project.StartupGroups = null;
                project.Categories = new[] { new AudioCategoryMapping { Category = (Geurts.GameForge.God.FORGE_AUDIO_CATEGORY)99, VcaPath = "vca:/invalid" }, new AudioCategoryMapping() };
                var categories = project.Categories;
                var issues = project.DescribeFmodConfiguration().ToArray();
                Assert.That(project.ValidateFmod(), Is.EqualTo("Project lists cannot be null."));
                Assert.That(issues.Count(issue => issue.Section == "Categories and mix"), Is.EqualTo(3));
                Assert.That(project.Categories, Is.SameAs(categories)); Assert.That(project.StartupGroups, Is.Null);
            }
            finally { UnityEngine.Object.DestroyImmediate(project); UnityEngine.Object.DestroyImmediate(library); }
        }

        /// <summary>Asserts parent Reconstruction Retains Native Controls Draft And Pinned Operations using isolated fixture state.</summary>
        [Test] public void ParentReconstructionRetainsNativeControlsDraftAndPinnedOperations()
        {
            var window = ScriptableObject.CreateInstance<AudioWindow>(); var draft = new AudioContentImport.Draft();
            try
            {
                window.CreateGUI(); var panel = (FmodAudioPanel)Field(window, "_panel"); Assert.That(panel, Is.Not.Null);
                var root = window.rootVisualElement; var fields = root.Query<TextField>().ToList();
                var id = fields.Single(field => field.label == "Stable ID"); id.value = "retained_sound";
                var library = fields.Single(field => field.label == "Library asset"); library.value = "Assets/_Project/Data/Audio/CustomLibrary.asset";
                var section = root.Q<Foldout>("Create FMOD sound"); section.value = false;
                Set(panel, "_draft", draft);
                var operations = root.Q("audio-fmod-operations"); Assert.That(operations.GetFirstAncestorOfType<ScrollView>(), Is.SameAs(root.Q<ScrollView>("audio_actions"))); Assert.That(operations.GetFirstAncestorOfType<Foldout>(), Is.Null);
                Assert.That(root.Q<ScrollView>("audio_actions").GetFirstAncestorOfType<ScrollView>(), Is.Null, "The pinned actions viewport must remain outside the scrolling authoring content.");
                window.CreateGUI();
                Assert.That(Field(window, "_panel"), Is.SameAs(panel)); Assert.That(Field(panel, "_draft"), Is.SameAs(draft));
                Assert.That(root.Query<TextField>().ToList().Single(field => field.label == "Stable ID"), Is.SameAs(id));
                Assert.That(id.value, Is.EqualTo("retained_sound")); Assert.That(library.value, Does.Contain("CustomLibrary"));
                Assert.That(root.Q<Foldout>("Create FMOD sound"), Is.SameAs(section)); Assert.That(section.value, Is.False);
                Assert.That(root.Q("audio-fmod-operations"), Is.SameAs(operations)); Assert.That(root.Query<Foldout>().ToList().Count(foldout => foldout.name == "Create FMOD sound"), Is.EqualTo(1));
                panel.Dispose(); panel.Build(new VisualElement(), window); Assert.That(Field(panel, "_draft"), Is.Null);
                Assert.That(AudioPreview.Playing, Is.False);
            }
            finally { UnityEngine.Object.DestroyImmediate(window); }
        }

        /// <summary>Asserts creation Cancellation Retains Unrelated Controls And Prepared Import using isolated fixture state.</summary>
        [Test] public void CreationCancellationRetainsUnrelatedControlsAndPreparedImport()
        {
            var window = ScriptableObject.CreateInstance<AudioWindow>();
            try
            {
                window.CreateGUI(); var panel = (FmodAudioPanel)Field(window, "_panel");
                var root = window.rootVisualElement; var id = root.Query<TextField>().ToList().Single(field => field.label == "Stable ID"); id.value = "edited_sound";
                var export = root.Query<TextField>().ToList().Single(field => field.label == "New consumer bundle"); export.value = "External/Audio/Exports/Retained";
                var draft = new AudioContentImport.Draft(); Set(panel, "_draft", draft);
                Click(root.Query<Button>().ToList().Single(button => button.text == "Cancel creation draft"));
                Assert.That(id.value, Is.EqualTo("new_sound")); Assert.That(export.value, Does.EndWith("Retained")); Assert.That(Field(panel, "_draft"), Is.SameAs(draft));
                Click(root.Query<Button>().ToList().Single(button => button.text == "Cancel Unity import draft")); Assert.That(Field(panel, "_draft"), Is.Null);
                Assert.That(root.Q<Label>("audio-result").text, Does.Contain("Draft cancelled"));
            }
            finally { UnityEngine.Object.DestroyImmediate(window); }
        }

        /// <summary>Asserts inactive Setup Feedback Includes Closed Fmod Draft Without Tools Or Native Playback using isolated fixture state.</summary>
        [Test] public void InactiveSetupFeedbackIncludesClosedFmodDraftWithoutToolsOrNativePlayback()
        {
            var window = ScriptableObject.CreateInstance<AudioWindow>();
            try
            {
                window.CreateGUI(); var root = window.rootVisualElement; var panel = (FmodAudioPanel)Field(window, "_panel");
                var section = root.Q<Foldout>("Create FMOD sound"); section.value = false;
                Set(window, "_activeTab", 1);
                // This tree is unshown: native value-change events require an attached panel. Set the owned data for this metadata/cache check.
                ((AudioRecipeDraft)Field(panel, "_creation")).Id = "BAD ID";
                typeof(FmodAudioPanel).GetMethod("Invalidate", Private).Invoke(panel, null);
                typeof(AudioWindow).GetMethod("RefreshTabs", Private).Invoke(window, null);
                Assert.That(root.Q<Button>("audio_tab_0").text, Does.Contain("Error")); Assert.That(section.value, Is.False);
                Assert.That(panel.EvaluateAuthoring().SelectMany(result => result.Findings).Any(finding => finding.Field == "Id"), Is.True);
                ((AudioRecipeDraft)Field(panel, "_creation")).Id = "corrected_sound";
                typeof(FmodAudioPanel).GetMethod("Invalidate", Private).Invoke(panel, null);
                Assert.That(panel.EvaluateAuthoring().SelectMany(result => result.Findings).Any(finding => finding.Field == "Id"), Is.False);
                Assert.That(Field(panel, "_job"), Is.Null); Assert.That(AudioPreview.Playing, Is.False);
                Assert.That(root.Q("audio-fmod-operations").style.display.value, Is.Not.EqualTo(DisplayStyle.None));
            }
            finally { UnityEngine.Object.DestroyImmediate(window); }
        }

        /// <summary>Asserts creation Outputs Are Typed Bounded And Pure Findings Do Not Write using isolated fixture state.</summary>
        [Test] public void CreationOutputsAreTypedBoundedAndPureFindingsDoNotWrite()
        {
            var draft = new AudioRecipeDraft { Id = new string('a', 120), Source = "External/Audio/Incoming/MissingRecording.wav", StudioProject = "External/Audio/FMOD/Missing.fspro" };
            string root = Path.GetDirectoryName(Application.dataPath), definition = Path.Combine(root, draft.DefinitionPath);
            var issues = draft.DescribeConfiguration().ToArray();
            Assert.That(Path.GetFileNameWithoutExtension(definition).Length, Is.LessThanOrEqualTo(64)); Assert.That(Path.GetFileNameWithoutExtension(definition), Does.Match("^DATA_Audio_[A-Z][A-Za-z0-9]*$"));
            Assert.That(new AudioRecipeDraft { Id = "button_click" }.DefinitionPath, Does.EndWith("DATA_Audio_FmodSoundButtonClick.asset"));
            Assert.That(issues.Select(issue => issue.Field), Does.Contain("Source").And.Contain("StudioProject")); Assert.That(File.Exists(definition), Is.False);
            draft.LibraryPath = "Assets/_Project/Data/Audio/" + new string('a', 240) + ".asset";
            Assert.That(draft.DescribeConfiguration().Any(issue => issue.Message.Contains("below 260")), Is.True);
            Assert.That(File.Exists(Path.Combine(root, draft.RecipePath)), Is.False);
        }

        /// <summary>Asserts actual Multi Object Inspector Rules Retain Owner Context And Undo Corrections using isolated fixture state.</summary>
        [Test] public void ActualMultiObjectInspectorRulesRetainOwnerContextAndUndoCorrections()
        {
            var first = ScriptableObject.CreateInstance<AudioBankGroup>(); first.name = "DATA_Audio_FirstBankGroup";
            var second = ScriptableObject.CreateInstance<AudioBankGroup>(); second.name = "DATA_Audio_SecondBankGroup";
            UnityEditor.Editor editor = null;
            try
            {
                first.Id = "first"; first.Banks = new[] { "Master" }; second.Id = "second"; second.Banks = new[] { "Invalid.bank" };
                editor = UnityEditor.Editor.CreateEditor(new UnityEngine.Object[] { first, second });
                var evaluate = editor.GetType().BaseType.GetMethod("EvaluateAuthoring", Private);
                using (var cache = new ForgeAuthoringValidation(() => (System.Collections.Generic.IEnumerable<ForgeAuthoringObjectResult>)evaluate.Invoke(editor, null)))
                {
                    Assert.That(cache.Results.Count(result => result.State == FORGE_AUTHORING_STATE.CHECKED), Is.EqualTo(2));
                    Assert.That(cache.Results.Single(result => result.Owner.StartsWith(second.name) && result.State == FORGE_AUTHORING_STATE.CHECKED).Findings.Single().Field, Does.Contain("Banks[0]"));
                    Undo.RecordObject(second, "Correct FMOD bank metadata"); second.Banks = new[] { "Master" }; Undo.FlushUndoRecordObjects(); cache.Invalidate();
                    Assert.That(cache.Summary().FindingCount, Is.Zero); Assert.That(cache.Summary().Clean, Is.False, "Native readiness remains separately unchecked.");
                    Undo.PerformUndo(); Assert.That(cache.Summary().FindingCount, Is.EqualTo(1));
                }
                editor.GetType().BaseType.GetMethod("EndLifetime", Private).Invoke(editor, null);
                Assert.DoesNotThrow(editor.OnInspectorGUI, "Late drawing must not recreate native controls after reload release.");
                Assert.That(editor.GetType().GetField("_controlsTheme", Private).GetValue(editor), Is.Null);
            }
            finally { if (editor) UnityEngine.Object.DestroyImmediate(editor); UnityEngine.Object.DestroyImmediate(first); UnityEngine.Object.DestroyImmediate(second); }
        }

        /// <summary>Asserts published Generation Names Remain Occupied And Bank Names Have Exactly Three Segments using isolated fixture state.</summary>
        [Test] public void PublishedGenerationNamesRemainOccupiedAndBankNamesHaveExactlyThreeSegments()
        {
            var helper = typeof(AudioContentImport).Assembly.GetType("Geurts.GameForge.Audio.Editor.AudioOutputPaths");
            foreach (string description in new[] { "GeurtsInterface", new string('a', 180), "button_click" })
            {
                string name = (string)helper.GetMethod("TypedName").Invoke(null, new object[] { "DATA_Audio_FmodBankGroup", description });
                Assert.That(name, Does.Match("^DATA_Audio_[A-Z][A-Za-z0-9]*$")); Assert.That(name.Length, Is.LessThanOrEqualTo(64));
            }
            var draft = new AudioRecipeDraft { Id = "published_" + Guid.NewGuid().ToString("N") };
            string published = (string)helper.GetMethod("HistoricalTypedName").Invoke(null, new object[] { "DATA_Audio_FmodSound", draft.Id });
            string full = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Assets/_Project/Data/Audio/Sounds/" + published + ".asset");
            Directory.CreateDirectory(Path.GetDirectoryName(full)); AssetDatabase.DisallowAutoRefresh();
            try { File.WriteAllText(full, "Published owned source sentinel"); Assert.That(draft.DescribeConfiguration().Any(issue => issue.Message.Contains("occupied")), Is.True); Assert.That(File.ReadAllText(full), Is.EqualTo("Published owned source sentinel")); }
            finally { File.Delete(full); AssetDatabase.AllowAutoRefresh(); }
        }

        /// <summary>Asserts unimported Foreign Asset And Metadata Reject Without Mutation using isolated fixture state.</summary>
        [Test] public void UnimportedForeignAssetAndMetadataRejectWithoutMutation()
        {
            string relative = "Assets/_Project/Data/Audio/Validation/DATA_Audio_Foreign_" + Guid.NewGuid().ToString("N") + ".asset";
            string full = Path.Combine(Path.GetDirectoryName(Application.dataPath), relative);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            var check = typeof(AudioContentImport).GetMethod("CheckOwned", BindingFlags.Static | BindingFlags.NonPublic);
            AssetDatabase.DisallowAutoRefresh();
            try
            {
                File.WriteAllText(full, "Foreign unimported source sentinel");
                Assert.That(AssetDatabase.AssetPathToGUID(relative), Is.Empty, "The regression must exercise the actual unimported-file branch.");
                var error = Assert.Throws<TargetInvocationException>(() => check.Invoke(null, new object[] { new Newtonsoft.Json.Linq.JObject(), relative }));
                Assert.That(error.InnerException, Is.TypeOf<InvalidDataException>()); Assert.That(File.ReadAllText(full), Is.EqualTo("Foreign unimported source sentinel"));
                File.Delete(full); File.WriteAllText(full + ".meta", "Foreign orphan metadata sentinel");
                error = Assert.Throws<TargetInvocationException>(() => check.Invoke(null, new object[] { new Newtonsoft.Json.Linq.JObject(), relative }));
                Assert.That(error.InnerException, Is.TypeOf<InvalidDataException>()); Assert.That(File.ReadAllText(full + ".meta"), Is.EqualTo("Foreign orphan metadata sentinel"));
            }
            finally { if (File.Exists(full)) File.Delete(full); if (File.Exists(full + ".meta")) File.Delete(full + ".meta"); AssetDatabase.AllowAutoRefresh(); }
        }

        /// <summary>Asserts unexpected Action Failure Logs Once And Keeps Pinned Result using isolated fixture state.</summary>
        [Test] public void UnexpectedActionFailureLogsOnceAndKeepsPinnedResult()
        {
            bool restoreHost = BrickHost.Current != null; BrickHost.Shutdown();
            var capture = new CapturedFailure(); var registration = ForgeLog.Attach(capture);
            var window = ScriptableObject.CreateInstance<AudioWindow>();
            try
            {
                window.CreateGUI(); var panel = (FmodAudioPanel)Field(window, "_panel");
                var button = (Button)typeof(FmodAudioPanel).GetMethod("Action", Private).Invoke(panel, new object[] { "Operation fixture", (Action)(() => throw new InvalidOperationException("FMOD operation fixture failure")) });
                Click(button); Assert.That(capture.Messages.Count, Is.EqualTo(1)); Assert.That(capture.Messages.Single().Details, Does.Contain("InvalidOperationException: FMOD operation fixture failure"));
                Assert.That(window.rootVisualElement.Q<Label>("audio-result").text, Does.Contain("Failed").And.Contain("operation fixture failure"));
                typeof(FmodAudioPanel).GetMethod("Refresh", Private).Invoke(panel, null); typeof(FmodAudioPanel).GetMethod("Refresh", Private).Invoke(panel, null);
                Assert.That(capture.Messages.Count, Is.EqualTo(1)); LogAssert.NoUnexpectedReceived();
            }
            finally { UnityEngine.Object.DestroyImmediate(window); registration.Dispose(); if (restoreHost) BrickHost.Initialize(); }
        }
    }
}
