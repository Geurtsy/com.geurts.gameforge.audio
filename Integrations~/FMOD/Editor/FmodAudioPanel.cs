// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using Newtonsoft.Json.Linq;
using Geurts.GameForge.God;
using Geurts.GameForge.God.Editor;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Geurts.GameForge.Audio.Editor
{
    /// <summary>Explicit content authoring and runtime inspection. Opening this window is read-only and silent.</summary>
    public sealed class FmodAudioPanel : IAudioEditorPanel
    {
        private SoundLibrary _library;
        private SoundDefinition _selected;
        private string _search = string.Empty;
        private AudioContentImport.Draft _draft;
        private Label _status, _result, _previewResult, _mixOwnership;
        private VisualElement _libraryRows, _authoring, _mix;
        private IVisualElementScheduledItem _refresh;
        private readonly Slider[] _volumes = new Slider[6];
        private readonly Toggle[] _mutes = new Toggle[6];
        private TextField _bankFolder, _recipePath, _studioPath, _shellPath;
        private AudioAuthoringJob _job;
        private AudioProjectDefinition _project;
        private FMODUnity.StudioListener _listener;
        private VisualElement _setup;
        private Label _setupState;
        private double _nextSetupCheck;
        private AudioRecipeDraft _creation = new AudioRecipeDraft();
        private VisualElement _defaultsPanel;
        private string _verifiedBankStamp;
        private Label _poolingState;
        private Toggle _poolingToggle;
        private Button _poolingAdd;
        public static string BankFolder
        {
            get => EditorPrefs.GetString("Geurts.Audio.BankFolder." + Application.dataPath, LocalTool("bankDirectory"));
            set => EditorPrefs.SetString("Geurts.Audio.BankFolder." + Application.dataPath, value);
        }
        private VisualElement rootVisualElement;
        private EditorWindow _owner;
        public string Id => AudioBackends.FmodId;
        public void Build(VisualElement parent, EditorWindow owner) { rootVisualElement = parent; _owner = owner; CreateGUI(); }
        /// <summary>Builds the Audio workspace; authoring and audition actions remain explicitly user-triggered.</summary>
        public void CreateGUI()
        {
            _refresh?.Pause();
            var root = rootVisualElement; root.Clear(); ForgeEditorTheme.ApplyToolkit(root);
            var scroll = new VisualElement { name = "audio-content" }; root.Add(scroll);
            var header = Panel(scroll, "FMOD content setup", "Native events and banks · optional Audio integration");
            _status = Text("Unconfigured", "audio-status"); header.Add(_status);
            header.Add(new HelpBox("Information · Native content readiness is checked separately from the brick status. Prepare content in Edit Mode; check owned playback in Play Mode. Opening this panel does not play audio.", HelpBoxMessageType.Info));
            var setup = Panel(scroll, "Bank & scene setup", "Follow these steps for your FMOD project"); _setup = setup;
            _setupState = Text("Checking setup…"); setup.Add(_setupState);
            setup.Add(new HelpBox("1 · Choose your complete built-bank folder and Verify bank bundle. Verify again after banks change. Then configure the verified folder as the bank-only source.", HelpBoxMessageType.Info));
            _bankFolder = new TextField("Built bank folder") { value = BankFolder };
            _bankFolder.RegisterValueChangedCallback(e => { BankFolder = e.newValue; _verifiedBankStamp = null; }); setup.Add(_bankFolder);
            setup.Add(Action("Verify bank bundle", () => { AudioContentImport.VerifyBundle(_bankFolder.value); _verifiedBankStamp = BankStamp(); _nextSetupCheck = 0; ShowResult("Complete bank bundle verified by hashes. Runtime playback is checked separately."); }));
            setup.Add(new HelpBox("Information · Configure banks changes FMOD settings only when they are clean and disables automatic bank loading. Review unsaved FMOD settings before continuing.", HelpBoxMessageType.Info));
            setup.Add(Action("Configure verified built-bank source", () => { FmodAudioSetup.ConfigureBuiltBanks(_bankFolder.value); ShowResult("Configured bank-only consumption and explicit loading."); }));
            setup.Add(new HelpBox("2 · Assign your FMOD Audio project and an enabled StudioListener. Select the retained bootstrap owner, then bind it. Binding uses Undo; save your intended scene explicitly.", HelpBoxMessageType.Info));
            var projectField = new ObjectField("Audio project") { objectType = typeof(AudioProjectDefinition), allowSceneObjects = false, value = _project };
            projectField.RegisterValueChangedCallback(e => { _project = e.newValue as AudioProjectDefinition; _nextSetupCheck = 0; }); setup.Add(projectField);
            var listenerField = new ObjectField("Scene listener") { objectType = typeof(FMODUnity.StudioListener), allowSceneObjects = true, value = _listener };
            listenerField.RegisterValueChangedCallback(e => { _listener = e.newValue as FMODUnity.StudioListener; _nextSetupCheck = 0; }); setup.Add(listenerField);
            setup.Add(Action("Bind selected bootstrap object", () => { FmodAudioSetup.BindSelected(Selection.activeGameObject, _project, _listener); ShowResult("Selected bootstrap binding updated with Undo. The scene has not been saved."); }));
            var exchange = Panel(scroll, "Studio project & export", "Optional · expand when creating a new project or sharing bank-only content");
            var templateDestination = new TextField("New Studio folder") { value = "External/Audio/FMOD/NewAudio" }; exchange.Add(templateDestination);
            exchange.Add(Action("Create native blank Studio project", () => ShowResult("Created " + FmodAudioSetup.CreateStudioProject(templateDestination.value))));
            var exportDestination = new TextField("New consumer bundle") { value = "External/Audio/Exports/AudioContent" }; exchange.Add(exportDestination);
            exchange.Add(Action("Export bank-only consumer bundle", () => ShowResult("Exported " + FmodAudioSetup.ExportConsumerBundle(_project, _bankFolder.value, exportDestination.value))));
            exchange.Add(new Button(BrickManagerWindow.Open) { text = "Open Game Forge God", name = "open-game-forge-god" });
            var pooling = Panel(scroll, "FMOD Object Pooling", "Optional Object Pooling cooperation · applied on the next Audio start");
            _poolingState = Text("Checking optional Object Pooling…", "audio-pooling-state"); pooling.Add(_poolingState);
            _poolingToggle = new Toggle("Enable FMOD Object Pooling") { name = "audio-pooling-enabled" };
            _poolingToggle.RegisterValueChangedCallback(e =>
            {
                try { AudioProjectDefaults.SetFmodPoolingEnabled(e.newValue); ShowResult("FMOD pooling setup saved for the next Audio start."); }
                catch (Exception error) { ShowResult(error.Message); }
                RefreshPoolingSetup();
            });
            pooling.Add(_poolingToggle);
            _poolingAdd = Action("Add FMOD completion to selected object", () => { FmodAudioSetup.AddPoolingToSelected(); ShowResult("Audio FMOD component added with Undo. Assign its event, save the intended prefab, then select it in the pool definition's Completion Sources and enable Return On Completion."); });
            _poolingAdd.name = "audio-pooling-add"; pooling.Add(_poolingAdd);
            pooling.Add(new HelpBox("Information · Open the intended pooled prefab in Prefab Mode. Add the component, assign its FMOD event and load the event banks through your Audio setup. Select the component in Object Pooling's Completion Sources and enable Return On Completion. Waiting, paused and failed playback never count as natural completion. Use lifetime or explicit return for loops.", HelpBoxMessageType.Info));
            pooling.Add(new Button(BrickManagerWindow.Open) { text = "Open Game Forge God" });
            var catalogue = Panel(scroll, "FMOD sound library", "Reusable sound definitions");
            var libraryField = new ObjectField("Sound library") { objectType = typeof(SoundLibrary), allowSceneObjects = false, value = _library };
            libraryField.RegisterValueChangedCallback(e => { _library = e.newValue as SoundLibrary; DrawLibrary(); }); catalogue.Add(libraryField);
            var searchField = new TextField("Search") { value = _search }; searchField.RegisterValueChangedCallback(e => { _search = e.newValue; DrawLibrary(); }); catalogue.Add(searchField);
            _libraryRows = new VisualElement(); catalogue.Add(_libraryRows); DrawLibrary();
            var preview = Panel(scroll, "FMOD audition", "Editor output · 25% gain · 30-second limit");
            var selection = new ObjectField("Sound") { objectType = typeof(SoundDefinition), allowSceneObjects = false, value = _selected };
            selection.RegisterValueChangedCallback(e => { AudioPreview.Stop(); _selected = e.newValue as SoundDefinition; }); preview.Add(selection);
            preview.Add(Action("Play audition", () => AudioPreview.Play(_selected, _bankFolder.value, _owner)));
            preview.Add(new Button(AudioPreview.Stop) { text = "Stop audition" }); _previewResult = Text(AudioPreview.LastResult); preview.Add(_previewResult);
            var create = Panel(scroll, "Create FMOD sound", "Prepare a recipe without changing your Studio project");
            create.Add(new HelpBox("1 · Fill in the recording and destination fields. Prepare creation draft to review the targets. Create recipe file only when the draft is correct. This does not build or import banks.", HelpBoxMessageType.Info));
            DraftText(create, "Stable ID", _creation.Id, value => _creation.Id = value);
            DraftText(create, "Display name", _creation.DisplayName, value => _creation.DisplayName = value);
            DraftText(create, "Recording", _creation.Source, value => _creation.Source = value);
            DraftText(create, "Studio project", _creation.StudioProject, value => _creation.StudioProject = value);
            DraftText(create, "Library asset", _creation.LibraryPath, value => _creation.LibraryPath = value);
            var template = new DropdownField("Template", new System.Collections.Generic.List<string>(AudioRecipeDraft.Templates), Array.IndexOf(AudioRecipeDraft.Templates, _creation.Template));
            template.RegisterValueChangedCallback(e => _creation.Template = e.newValue); create.Add(template);
            var categoryChoice = new DropdownField("Category", new System.Collections.Generic.List<string>(AudioRecipeDraft.Categories), Array.IndexOf(AudioRecipeDraft.Categories, _creation.Category));
            categoryChoice.RegisterValueChangedCallback(e => _creation.Category = e.newValue); create.Add(categoryChoice);
            DraftFloat(create, "Gain", _creation.Gain, value => _creation.Gain = value);
            DraftFloat(create, "Minimum metres", _creation.MinimumDistance, value => _creation.MinimumDistance = value);
            DraftFloat(create, "Maximum metres", _creation.MaximumDistance, value => _creation.MaximumDistance = value);
            create.Add(Action("Prepare creation draft", () => ShowResult(_creation.Prepare().ToString())));
            create.Add(Action("Create recipe file", () => { string path = _creation.CreateRecipe(); _recipePath.value = path; ShowResult("Created recipe: " + path + ". Apply, Build and Import are explicit steps below."); }));
            create.Add(new Button(() => { _creation = new AudioRecipeDraft(); CreateGUI(); }) { text = "Cancel creation draft" });
            _authoring = Panel(scroll, "Build & import FMOD content", "Explicit actions · review each result before continuing");
            _authoring.Add(new HelpBox("2 · Select the recipe and tool paths. Inspect and Validate first. Apply changes the Studio project; Build produces banks; Verify checks the output.\n3 · Prepare Unity import to review the asset changes, then Apply prepared Unity import. Cancel draft leaves the prepared changes unapplied.", HelpBoxMessageType.Info));
            _recipePath = new TextField("Recipe file") { value = EditorPrefs.GetString("Geurts.Audio.Recipe." + Application.dataPath, string.Empty) };
            _recipePath.RegisterValueChangedCallback(e => EditorPrefs.SetString("Geurts.Audio.Recipe." + Application.dataPath, e.newValue)); _authoring.Add(_recipePath);
            _studioPath = new TextField("Studio command-line tool") { value = EditorPrefs.GetString("Geurts.Audio.Studio", LocalTool("studioExecutable")) };
            _studioPath.RegisterValueChangedCallback(e => EditorPrefs.SetString("Geurts.Audio.Studio", e.newValue)); _authoring.Add(_studioPath);
            _shellPath = new TextField("PowerShell 7 executable") { value = EditorPrefs.GetString("Geurts.Audio.PowerShell", LocalTool("powerShellExecutable", "pwsh.exe")) };
            _shellPath.RegisterValueChangedCallback(e => EditorPrefs.SetString("Geurts.Audio.PowerShell", e.newValue)); _authoring.Add(_shellPath);
            foreach (string operation in new[] { "Inspect", "Validate", "Apply", "Build", "Verify" })
            {
                string captured = operation;
                _authoring.Add(Action(operation + " Studio recipe", () => { if (_job != null && !_job.Finished) throw new InvalidOperationException("An authoring job is already running."); AudioPreview.Stop(); _job?.Dispose(); _job = null; _job = AudioAuthoringJob.Start(captured, _recipePath.value, _studioPath.value, _shellPath.value); ShowResult(captured + " is running. Its report records completed phases."); }));
            }
            _authoring.Add(Action("Prepare Unity import", () => { _draft?.Dispose(); _draft = AudioContentImport.Prepare(_recipePath.value); ShowResult(_draft.Summary); }));
            _authoring.Add(Action("Apply prepared Unity import", () => { var sound = AudioContentImport.Apply(_draft); _draft.Dispose(); _draft = null; ShowResult("Imported " + sound.Id + ". No scene was saved."); DrawLibrary(); }));
            _authoring.Add(new Button(() => { _draft?.Dispose(); _draft = null; ShowResult("Draft cancelled. No draft assets were created."); }) { text = "Cancel draft" });
            scroll.Add(Action("Cancel active authoring job", () => { _job?.Cancel(); ShowResult("Cancellation requested. Wait for the final report."); }));
            var resultBox = new HelpBox("Ready for an explicit action.", HelpBoxMessageType.Info);
            _result = resultBox.Q<Label>(); _result.name = "audio-result"; scroll.Add(resultBox);
            _refresh = root.schedule.Execute(Refresh).Every(100); Refresh();
        }
        private void DrawLibrary()
        {
            if (_libraryRows == null) return; _libraryRows.Clear();
            if (!_library) { _libraryRows.Add(Text("Select a library to inspect its content.")); return; }
            _library.TryBuild(out _, out string error);
            if (error != null) _libraryRows.Add(new HelpBox(error, HelpBoxMessageType.Error));
            foreach (var sound in _library.Sounds ?? Array.Empty<AudioSoundDefinition>())
            {
                if (!sound || (!string.IsNullOrEmpty(_search) && (sound.Id ?? "").IndexOf(_search, StringComparison.OrdinalIgnoreCase) < 0 && (sound.DisplayName ?? "").IndexOf(_search, StringComparison.OrdinalIgnoreCase) < 0)) continue;
                var captured = sound;
                _libraryRows.Add(new Button(() => Selection.activeObject = captured) { text = sound.Id + " · " + sound.Category + " · " + sound.Mode });
            }
        }
        private void Refresh()
        {
            var service = AudioService.Current;
            _status.text = service == null ? "Audio unavailable" : service.State + " / " + service.ActiveCount + " owned instances / " + service.BankCount + " owned banks / preferences " + service.Preferences.SaveState;
            _authoring.SetEnabled(!EditorApplication.isPlayingOrWillChangePlaymode && (_job == null || _job.Finished));
            _previewResult.text = AudioPreview.LastResult;
            if (_job != null && _job.Finished && !_job.Reported) { ShowResult(_job.ReadResult()); _job.Reported = true; }
            if (EditorApplication.timeSinceStartup >= _nextSetupCheck) { _nextSetupCheck = EditorApplication.timeSinceStartup + 1; RefreshSetup(); }
        }
        private void RefreshSetup()
        {
            RefreshPoolingSetup();
            bool banks = !string.IsNullOrEmpty(_verifiedBankStamp) && _verifiedBankStamp == BankStamp();
            bool project = _project && _project.Validate() == null;
            bool listener = _listener && _listener.isActiveAndEnabled;
            var binding = Selection.activeGameObject ? Selection.activeGameObject.GetComponent<AudioBootstrapBinding>() : null;
            bool bound = binding && binding.Project == _project && binding.Listener == _listener && project && listener;
            _setupState.text = (banks ? "✓" : "□") + " 1. Bundle verified; file identities/sizes/times unchanged\n" + (project ? "✓" : "□") + " 2. Selected project fields valid\n" + (listener ? "✓" : "□") + " 3. Explicit scene listener assigned\n" + (bound ? "✓" : "□") + " 4. Selected bootstrap object bound\nUse Verify again after content changes. Runtime readiness is verified separately in Play Mode.";
            Color border = banks && bound ? ForgeEditorTheme.Green : ForgeEditorTheme.Border;
            _setup.style.borderLeftColor = _setup.style.borderRightColor = _setup.style.borderTopColor = _setup.style.borderBottomColor = border;
            _setup.style.borderLeftWidth = _setup.style.borderRightWidth = _setup.style.borderTopWidth = _setup.style.borderBottomWidth = 1;
        }
        private void RefreshPoolingSetup()
        {
            if (_poolingState == null) return;
            bool available = FmodAudioSetup.PoolingAvailable(out string reason);
            bool editing = !EditorApplication.isPlayingOrWillChangePlaymode;
            try
            {
                bool enabled = AudioProjectDefaults.ReadFmodPoolingEnabled();
                _poolingToggle.SetValueWithoutNotify(enabled);
                _poolingToggle.SetEnabled(editing && (available || enabled));
                var selected = Selection.activeGameObject;
                bool editableSelection = selected && !EditorUtility.IsPersistent(selected);
                _poolingAdd.SetEnabled(editing && available && enabled && editableSelection);
                bool running = BrickHost.Current != null && BrickHost.Current.TryGet<IForgeObjectPooling>(out _);
                _poolingState.text = (available ? "✓" : "□") + " 1. " + reason + "\n" + (enabled ? "✓" : "□") + " 2. Audio pooling setup " + (enabled ? "enabled" : "disabled") + ".\n" + (running ? "✓" : "□") + " 3. Runtime provider " + (running ? "available" : "unavailable; start or enable Object Pooling before spawning") + ".\n" + (!editing ? "Setup editing requires Edit Mode." : !enabled ? "Enable setup to add a component." : !editableSelection ? "Select an object in a scene or open the prefab in Prefab Mode." : "The selected object can receive an FMOD completion component.");
            }
            catch (Exception error)
            { _poolingToggle.SetEnabled(false); _poolingAdd.SetEnabled(false); _poolingState.text = "Failed: " + error.Message; }
        }
        private string BankStamp()
        {
            try
            {
                var paths = new System.Collections.Generic.List<string>(Directory.GetFiles(_bankFolder.value, "*.bank"));
                paths.Add(Path.GetFullPath(Path.Combine(_bankFolder.value, "../../AudioContentManifest.json"))); paths.Sort(StringComparer.Ordinal);
                var stamp = new System.Text.StringBuilder();
                foreach (string path in paths) { var file = new FileInfo(path); stamp.Append(file.FullName).Append('|').Append(file.Length).Append('|').Append(file.LastWriteTimeUtc.Ticks).Append('\n'); }
                return stamp.ToString();
            }
            catch { return string.Empty; }
        }
        private static void DraftText(VisualElement parent, string label, string value, System.Action<string> changed)
        { var field = new TextField(label) { value = value }; field.RegisterValueChangedCallback(e => changed(e.newValue)); parent.Add(field); }
        private static void DraftFloat(VisualElement parent, string label, float value, System.Action<float> changed)
        { var field = new FloatField(label) { value = value }; field.RegisterValueChangedCallback(e => changed(e.newValue)); parent.Add(field); }
        private static VisualElement Panel(VisualElement parent, string title, string subtitle)
        {
            var panel = new Foldout { text = title, value = title == "FMOD content setup" || title == "Bank & scene setup" };
            panel.AddToClassList("forge-card"); var heading = panel.Q<Toggle>();
            if (heading != null) { heading.style.unityFontStyleAndWeight = FontStyle.Bold; var label = heading.Q<Label>(); if (label != null) label.style.color = ForgeEditorTheme.Green; }
            var description = Text(subtitle); description.AddToClassList("forge-secondary"); panel.Add(description); parent.Add(panel); return panel;
        }
        private Button Action(string label, System.Action action)
        {
            var button = new Button(() => { try { _result?.RemoveFromClassList("forge-error"); action(); } catch (Exception error) { ShowResult("Failed · " + error.Message); _result?.AddToClassList("forge-error"); } }) { text = label };
            button.AddToClassList("forge-primary"); return button;
        }
        private static Label Text(string value, string name = null) { var label = new Label(value) { name = name }; label.style.whiteSpace = WhiteSpace.Normal; return label; }
        private void ShowResult(string message)
        {
            if (_result == null) return;
            _result.text = message;
            _result.style.color = message.StartsWith("Failed", StringComparison.Ordinal) ? ForgeEditorTheme.Error : ForgeEditorTheme.Text;
        }
        private static string LocalTool(string key, string fallback = "")
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/GeurtsAudioAuthoring/tools.json"));
            try { return File.Exists(path) ? JObject.Parse(File.ReadAllText(path)).Value<string>(key) ?? fallback : fallback; } catch { return fallback; }
        }
        public void Dispose() { _refresh?.Pause(); _draft?.Dispose(); _draft = null; AudioPreview.StopOwned(_owner); _job?.Dispose(); _job = null; }
    }
}
