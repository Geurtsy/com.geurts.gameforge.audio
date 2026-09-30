// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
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
    public sealed class AudioWindow : EditorWindow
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
        /// <summary>Opens the themed Audio window without starting playback or changing project content.</summary>
        [MenuItem("Tools/Geurts Game Forge/Audio"), BrickEditorMenu(AudioBrick.PackageId)]
        public static void Open() => ForgeEditorTheme.OpenWindow<AudioWindow>(new Vector2(420, 420), "Audio");
        /// <summary>Builds the Audio workspace; authoring and audition actions remain explicitly user-triggered.</summary>
        public void CreateGUI()
        {
            _refresh?.Pause();
            var root = rootVisualElement; root.Clear(); ForgeEditorTheme.ApplyToolkit(root);
            var scroll = new ScrollView { name = "audio-content" }; root.Add(scroll); scroll.style.flexGrow = 1;
            var header = Panel(scroll, "AUDIO", "Geurts Game Forge / " + AudioBrick.PackageVersion);
            _status = Text("Unconfigured", "audio-status"); header.Add(_status);
            header.Add(Text("Audio readiness is separate from the brick's Running status. Content authoring requires Edit Mode; player preferences apply in Play Mode."));
            var setup = Panel(scroll, "SETUP", "Steps are rechecked from current project state"); _setup = setup;
            _setupState = Text("Checking setup…"); setup.Add(_setupState);
            _bankFolder = new TextField("Built bank folder") { value = BankFolder };
            _bankFolder.RegisterValueChangedCallback(e => { BankFolder = e.newValue; _verifiedBankStamp = null; }); setup.Add(_bankFolder);
            setup.Add(Action("Verify bank bundle", () => { AudioContentImport.VerifyBundle(_bankFolder.value); _verifiedBankStamp = BankStamp(); _nextSetupCheck = 0; ShowResult("Complete bank bundle verified by hashes. Runtime playback is checked separately."); }));
            setup.Add(Text("Configure banks selects this folder as FMOD's bank-only source and disables automatic loading. It saves only clean FMOD settings. Binding changes use Undo and leave scene saving to you."));
            setup.Add(Action("Configure verified built-bank source", () => { AudioSetup.ConfigureBuiltBanks(_bankFolder.value); ShowResult("Configured bank-only consumption and explicit loading."); }));
            var projectField = new ObjectField("Audio project") { objectType = typeof(AudioProjectDefinition), allowSceneObjects = false, value = _project };
            projectField.RegisterValueChangedCallback(e => { _project = e.newValue as AudioProjectDefinition; _nextSetupCheck = 0; }); setup.Add(projectField);
            var listenerField = new ObjectField("Scene listener") { objectType = typeof(FMODUnity.StudioListener), allowSceneObjects = true, value = _listener };
            listenerField.RegisterValueChangedCallback(e => { _listener = e.newValue as FMODUnity.StudioListener; _nextSetupCheck = 0; }); setup.Add(listenerField);
            setup.Add(Action("Bind selected bootstrap object", () => { AudioSetup.BindSelected(Selection.activeGameObject, _project, _listener); ShowResult("Selected bootstrap binding updated with Undo. The scene has not been saved."); }));
            var templateDestination = new TextField("New Studio folder") { value = "External/Audio/FMOD/NewAudio" }; setup.Add(templateDestination);
            setup.Add(Action("Create native blank Studio project", () => ShowResult("Created " + AudioSetup.CreateStudioProject(templateDestination.value))));
            var exportDestination = new TextField("New consumer bundle") { value = "External/Audio/Exports/AudioContent" }; setup.Add(exportDestination);
            setup.Add(Action("Export bank-only consumer bundle", () => ShowResult("Exported " + AudioSetup.ExportConsumerBundle(_project, _bankFolder.value, exportDestination.value))));
            setup.Add(new Button(BrickManagerWindow.Open) { text = "Open Game Forge God", name = "open-game-forge-god" });
            var pooling = Panel(scroll, "FMOD OBJECT POOLING", "Optional Object Pooling cooperation · applied on the next Audio start");
            _poolingState = Text("Checking optional Object Pooling…", "audio-pooling-state"); pooling.Add(_poolingState);
            _poolingToggle = new Toggle("Enable FMOD Object Pooling") { name = "audio-pooling-enabled" };
            _poolingToggle.RegisterValueChangedCallback(e =>
            {
                try { AudioProjectDefaults.SetFmodPoolingEnabled(e.newValue); ShowResult("FMOD pooling setup saved for the next Audio start."); }
                catch (Exception error) { ShowResult(error.Message); }
                RefreshPoolingSetup();
            });
            pooling.Add(_poolingToggle);
            _poolingAdd = Action("Add FMOD completion to selected object", () => { AudioSetup.AddPoolingToSelected(); ShowResult("Audio FMOD component added with Undo. Assign its event, save the intended prefab, then select it in the pool definition's Completion Sources and enable Return On Completion."); });
            _poolingAdd.name = "audio-pooling-add"; pooling.Add(_poolingAdd);
            pooling.Add(Text("Open the intended pooled prefab in Prefab Mode. Add the component, assign its FMOD event and load the event banks through your Audio setup. Select the component in Object Pooling's Completion Sources and enable Return On Completion. Waiting, paused and failed playback never count as natural completion. Use lifetime or explicit return for loops."));
            pooling.Add(new Button(BrickManagerWindow.Open) { text = "Open Game Forge God" });
            var catalogue = Panel(scroll, "LIBRARY", "Reusable sound definitions");
            var libraryField = new ObjectField("Sound library") { objectType = typeof(SoundLibrary), allowSceneObjects = false, value = _library };
            libraryField.RegisterValueChangedCallback(e => { _library = e.newValue as SoundLibrary; DrawLibrary(); }); catalogue.Add(libraryField);
            var searchField = new TextField("Search") { value = _search }; searchField.RegisterValueChangedCallback(e => { _search = e.newValue; DrawLibrary(); }); catalogue.Add(searchField);
            _libraryRows = new VisualElement(); catalogue.Add(_libraryRows); DrawLibrary();
            var preview = Panel(scroll, "AUDITION", "Editor output · 25% gain · 30-second limit");
            var selection = new ObjectField("Sound") { objectType = typeof(SoundDefinition), allowSceneObjects = false, value = _selected };
            selection.RegisterValueChangedCallback(e => { AudioPreview.Stop(); _selected = e.newValue as SoundDefinition; }); preview.Add(selection);
            preview.Add(Action("Play audition", () => AudioPreview.Play(_selected, _bankFolder.value, this)));
            preview.Add(new Button(AudioPreview.Stop) { text = "Stop audition" }); _previewResult = Text(AudioPreview.LastResult); preview.Add(_previewResult);
            var create = Panel(scroll, "CREATE SOUND", "Edit in memory, review exact targets, then create a recipe");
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
            _authoring = Panel(scroll, "AUTHORING", "Prepare, review, then apply");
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
            _defaultsPanel = Panel(scroll, "PROJECT DEFAULTS", "Shared God settings · apply on the next service start · player overrides take precedence");
            try
            {
                var defaults = AudioProjectDefaults.Read(); var volumes = new float[6]; var mutes = new bool[6];
                for (int i = 0; i < 6; i++)
                {
                    int index = i; string key = ((FORGE_AUDIO_CATEGORY)i).ToString();
                    volumes[i] = defaults[key]?.Value<float?>("volume") ?? (i == 0 ? .8f : 1); mutes[i] = defaults[key]?.Value<bool?>("muted") ?? false;
                    var volume = new Slider(key.Replace('_', ' '), 0, 1) { value = volumes[i], showInputField = true };
                    volume.RegisterValueChangedCallback(e => volumes[index] = e.newValue); _defaultsPanel.Add(volume);
                    var mute = new Toggle("Default mute") { value = mutes[i] }; mute.RegisterValueChangedCallback(e => mutes[index] = e.newValue); _defaultsPanel.Add(mute);
                }
                _defaultsPanel.Add(Action("Save project defaults", () => { AudioProjectDefaults.Save(defaults, volumes, mutes); defaults = AudioProjectDefaults.Read(); ShowResult("Shared Audio defaults saved. Existing player overrides were retained."); }));
            }
            catch (Exception error) { _defaultsPanel.Add(new HelpBox(error.Message, HelpBoxMessageType.Error)); }
            _mixOwnership = Text(string.Empty, "audio-mix-ownership"); scroll.Add(_mixOwnership);
            _mix = Panel(scroll, "PLAYER MIX", "Standalone player preferences"); _mix.name = "audio-player-mix";
            for (int i = 0; i < 6; i++)
            {
                var category = (FORGE_AUDIO_CATEGORY)i;
                _volumes[i] = new Slider(category.ToString().Replace('_', ' '), 0, 1) { showInputField = true };
                _volumes[i].RegisterValueChangedCallback(e => ShowResult(AudioService.Current?.Preferences.SetVolume(category, e.newValue).Status.ToString() ?? "Audio unavailable"));
                _mutes[i] = new Toggle("Mute " + category.ToString().ToLowerInvariant());
                _mutes[i].RegisterValueChangedCallback(e => AudioService.Current?.Preferences.SetMuted(category, e.newValue));
                _mix.Add(_volumes[i]); _mix.Add(_mutes[i]);
            }
            _mix.Add(Action("Save player preferences", () => ShowResult(AudioService.Current?.Preferences.Flush().Status.ToString() ?? "Audio unavailable")));
            _mix.Add(Action("Reset player overrides", () => ShowResult(AudioService.Current?.Preferences.ResetPreferences().Status.ToString() ?? "Audio unavailable")));
            _mix.Add(Action("Inspect active owned sounds", () => ShowResult(AudioService.Current?.DescribeActive() ?? "Audio unavailable")));
            scroll.Add(Action("Cancel active authoring job", () => { _job?.Cancel(); ShowResult("Cancellation requested. Wait for the job's final report; native work may be partial."); }));
            _result = Text("Ready for an explicit action.", "audio-result"); scroll.Add(_result);
            _refresh = root.schedule.Execute(Refresh).Every(100); Refresh();
        }
        private void DrawLibrary()
        {
            if (_libraryRows == null) return; _libraryRows.Clear();
            if (!_library) { _libraryRows.Add(Text("Select a library to inspect its content.")); return; }
            _library.TryBuild(out _, out string error);
            if (error != null) _libraryRows.Add(new HelpBox(error, HelpBoxMessageType.Error));
            foreach (var sound in _library.Sounds ?? Array.Empty<SoundDefinition>())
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
            bool settingsOwnMix = BrickHost.Current != null && BrickHost.Current.TryGet<IForgeSettingsProviderRegistry>(out _);
            _mixOwnership.text = settingsOwnMix ? "The Settings System controls sound levels. Use its Sound settings and Apply." : "Player mix changes apply immediately and save to this player's data.";
            _mix.SetEnabled(Application.isPlaying && service != null && !settingsOwnMix);
            _defaultsPanel.SetEnabled(!EditorApplication.isPlayingOrWillChangePlaymode);
            _previewResult.text = AudioPreview.LastResult;
            if (service != null) for (int i = 0; i < 6; i++) { _volumes[i].SetValueWithoutNotify(service.Preferences.GetVolume((FORGE_AUDIO_CATEGORY)i)); _mutes[i].SetValueWithoutNotify(service.Preferences.GetMuted((FORGE_AUDIO_CATEGORY)i)); }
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
            bool available = AudioSetup.PoolingAvailable(out string reason);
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
        { var panel = new VisualElement(); panel.AddToClassList("forge-card"); var heading = Text(title); heading.AddToClassList("forge-eyebrow"); panel.Add(heading); panel.Add(Text(subtitle)); parent.Add(panel); return panel; }
        private Button Action(string label, System.Action action) => new Button(() => { try { action(); } catch (Exception error) { ShowResult(error.Message); } }) { text = label };
        private static Label Text(string value, string name = null) { var label = new Label(value) { name = name }; label.style.whiteSpace = WhiteSpace.Normal; return label; }
        private void ShowResult(string message) { if (_result != null) _result.text = message; }
        private static string LocalTool(string key, string fallback = "")
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/GeurtsAudioAuthoring/tools.json"));
            try { return File.Exists(path) ? JObject.Parse(File.ReadAllText(path)).Value<string>(key) ?? fallback : fallback; } catch { return fallback; }
        }
        private void OnDisable() { _refresh?.Pause(); _draft?.Dispose(); _draft = null; AudioPreview.StopOwned(this); _job?.Dispose(); _job = null; }
    }
}
