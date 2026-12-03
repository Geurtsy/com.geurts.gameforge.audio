// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Geurts.GameForge.God;
using Geurts.GameForge.God.Editor;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Geurts.GameForge.Audio.Editor
{
    /// <summary>Audio-owned optional panels hosted inside the single Audio window.</summary>
    public interface IAudioEditorPanel : IDisposable
    {
        string Id { get; }
        /// <summary>Builds a read-only initial panel; actions must be explicit.</summary>
        /// <param name="parent">Caller-supplied VisualElement input selecting the parent for this operation.</param>
        /// <param name="owner">Caller-supplied EditorWindow input selecting the owner for this operation.</param>
        void Build(VisualElement parent, EditorWindow owner);
    }
    /// <summary>Optional retained authoring presentation; legacy panel implementations keep their existing lifecycle.</summary>
    public interface IAudioEditorPanelFeedback : IAudioEditorPanel
    {
        /// <summary>Invalidates owner feedback after relevant source, draft or operation changes.</summary>
        event Action FindingsChanged;
        /// <summary>Returns read-only source/context findings without factories, native initialization or effects.</summary>
        /// <returns>The IEnumerable&lt;ForgeAuthoringObjectResult&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        IEnumerable<ForgeAuthoringObjectResult> EvaluateAuthoring();
        /// <summary>Attaches only this panel's required operation/cancel/results outside the owner's form scroll.</summary>
        /// <param name="parent">Caller-supplied VisualElement input selecting the parent for this operation.</param>
        void AttachOperationControls(VisualElement parent);
    }
    /// <summary>Shared setup, backend selection and actual owned volume inspection.</summary>
    public sealed class AudioWindow : EditorWindow
    {
        private AudioProjectConfiguration _configuration;
        private Component _listener;
        private IAudioEditorPanel _panel;
        private Label _status, _result, _mixOwnership, _editState;
        private VisualElement _editable, _mix;
        private readonly Slider[] _sliders = new Slider[6];
        private readonly Toggle[] _mutes = new Toggle[6];
        private IVisualElementScheduledItem _refresh;
        private readonly List<ForgeAuthoringSection> _sections = new List<ForgeAuthoringSection>();
        private readonly List<ForgeAuthoringValidation> _validation = new List<ForgeAuthoringValidation>();
        private readonly Dictionary<string, ForgeAuthoringValidation> _sectionValidation = new Dictionary<string, ForgeAuthoringValidation>();
        private readonly Button[] _tabs = new Button[3];
        private readonly Image[] _tabIcons = new Image[3];
        private VisualElement _setupView, _defaultsView, _runtimeView;
        private Button _playerSave;
        private int _activeTab;
        private JObject _defaultsExpected;
        private float[] _defaultVolumes;
        private bool[] _defaultMutes;
        private string _defaultsReadError;
        private AudioService _observedService;
        private FORGE_AUDIO_STATE _observedState;
        private bool _observedPlaying, _observedSettings;
        private long _observedDefaultsStamp;
        private string _defaultsSettingsPath;
        private (string Backend, FORGE_AUDIO_STATE State, int Voices, string Error)? _displayedRuntimeStatus;
        private const int RuntimeTab = 2;
        private const string RuntimeUnavailable = "Audio " + AudioBrick.PackageVersion + " · runtime unavailable";
        private bool _released, _lifetimeEnded;
        private bool _navigationDirty = true;
        public static string BankFolder { get => EditorPrefs.GetString("Geurts.Audio.BankFolder." + Application.dataPath, string.Empty); set => EditorPrefs.SetString("Geurts.Audio.BankFolder." + Application.dataPath, value); }
        /// <summary>Opens the single Audio catalogue workspace without starting audio or changing content.</summary>
        [MenuItem("Tools/Geurts Game Forge/Audio"), BrickEditorMenu(AudioBrick.PackageId)]
        public static void Open() => ForgeEditorTheme.OpenWindow<AudioWindow>(new Vector2(440, 440), "Audio");
        /// <summary>Builds explicit setup controls using God's shared theme.</summary>
        public void CreateGUI()
        {
            if (_lifetimeEnded) return;
            ReleaseView(false); _released = false; _navigationDirty = true;
            _defaultsSettingsPath = AudioProjectDefaults.SettingsPath;
            var root = rootVisualElement; root.Clear(); ForgeEditorTheme.ApplyToolkit(root);
            var header = Card(root, "Audio", "Set up one playback backend, then manage shared sound levels.", "audio_header");
            header.AddToClassList("forge-header"); header.style.flexShrink = 0;
            _status = Text(header, "Audio " + AudioBrick.PackageVersion, "audio_status");
            var navigation = new VisualElement { name = "audio_tabs" }; navigation.style.flexDirection = FlexDirection.Row; navigation.style.flexWrap = Wrap.Wrap; navigation.style.flexShrink = 0; root.Add(navigation);
            for (int i = 0; i < 3; i++)
            {
                int selected = i; var button = new Button(() => SelectTab(selected)); button.style.flexGrow = 1; button.style.minWidth = 136; button.style.whiteSpace = WhiteSpace.Normal; button.name = "audio_tab_" + i;
                button.style.minHeight = 36; button.style.paddingLeft = 36;
                var icon = new Image(); icon.style.position = Position.Absolute; icon.style.left = 8; icon.style.top = 8; icon.style.width = 20; icon.style.height = 20; button.Add(icon); _tabs[i] = button; _tabIcons[i] = icon; navigation.Add(button);
            }
            var scroll = new ScrollView { name = "audio_content" }; scroll.style.flexGrow = 1; scroll.style.minHeight = 48; root.Add(scroll);
            _editState = Text(scroll, string.Empty, "audio_edit_state");
            _editable = new VisualElement(); scroll.Add(_editable);
            _setupView = new VisualElement { name = "audio_setup_workflow" }; _editable.Add(_setupView);
            _defaultsView = new VisualElement { name = "audio_defaults_workflow" }; _editable.Add(_defaultsView);
            _runtimeView = new VisualElement { name = "audio_runtime_workflow" }; scroll.Add(_runtimeView);
            Callout(_setupView, "Information · Choose the integration you need",
                "Unity audio works without FMOD. Existing FMOD configurations keep their selected backend. Switching retains separate sound assignments and starts only the selected backend.");
            var binding = Section(_setupView, "Configuration & scene binding", "Use these shared controls for either integration. These source checks do not initialize audio or certify native readiness.", "audio_binding", true);
            Callout(binding, "Information · Select before switching", "Choose your configuration and its listener first. Unity needs an AudioListener; FMOD needs a StudioListener. Select the backend only after its content is ready.");
            var configuration = new ObjectField("Audio configuration") { objectType = typeof(AudioProjectConfiguration), value = _configuration, allowSceneObjects = false, name = "audio_configuration" };
            configuration.RegisterValueChangedCallback(e => { _configuration = e.newValue as AudioProjectConfiguration; CreateGUI(); }); binding.Add(configuration);
            var listener = new ObjectField("Bootstrap listener") { objectType = typeof(Component), value = _listener, allowSceneObjects = true, name = "audio_listener" };
            listener.RegisterValueChangedCallback(e => { _listener = e.newValue as Component; Invalidate(); }); binding.Add(listener);
            var backend = new DropdownField("Backend", new System.Collections.Generic.List<string> { "Unity audio", "FMOD" }, _configuration && _configuration.BackendId == AudioBackends.FmodId ? 1 : 0) { name = "audio_backend" };
            backend.RegisterValueChangedCallback(e => Act(() =>
            {
                if (!_configuration) throw new InvalidOperationException("Select a configuration first.");
                var id = e.newValue == "FMOD" ? AudioBackends.FmodId : AudioBackends.UnityId;
                try
                {
                    using (var candidate = AudioBackends.Create(id))
                    {
                        string error = candidate.Validate(_configuration, _listener);
                        if (error != null) throw new InvalidOperationException(error + " Selection and assignments were retained.");
                    }
                }
                catch { backend.SetValueWithoutNotify(_configuration.BackendId == AudioBackends.FmodId ? "FMOD" : "Unity audio"); throw; }
                Undo.RecordObject(_configuration, "Select Audio backend"); _configuration.SelectBackend(id); EditorUtility.SetDirty(_configuration);
                Invalidate();
                _result.text = "Backend selected with Undo. Save the configuration explicitly. Only this backend starts on the next Audio binding.";
            })); binding.Add(backend);
            Button(binding, "Validate selected configuration", () =>
            {
                if (!_configuration) throw new InvalidOperationException("Select an Audio configuration.");
                using (var candidate = AudioBackends.Create(_configuration.BackendId))
                { string error = candidate.Validate(_configuration, _listener); Result(error == null ? "Source configuration valid. " + candidate.Limitations + " Runtime readiness and listening require separate checks." : "Error · " + error, error == null ? HelpBoxMessageType.Info : HelpBoxMessageType.Error); }
            });
            Button(binding, "Bind selected bootstrap object", () => { AudioSetup.BindSelected(Selection.activeGameObject, _configuration, _listener); _result.text = "Bootstrap binding updated with Undo. The scene remains unsaved."; });
            Callout(binding, "Information · Validate, bind, then save", "Select the owner in your retained bootstrap scene. Validate the configuration, then bind that object. Binding supports Undo and leaves the scene unsaved. Save your intended assets and scene yourself.");
            var unity = Section(_setupView, "Unity integration", "Built-in audio · no FMOD installation needed", "audio_unity_integration", _configuration == null || _configuration.BackendId == AudioBackends.UnityId);
            Callout(unity, "1 · Create your configuration", "Create a Unity configuration, or select an existing one above. A new configuration includes an empty sound library.");
            Button(unity, "Create Unity configuration", () => { _configuration = AudioSetup.CreateConfiguration(); CreateGUI(); });
            Callout(unity, "2 · Add sounds to the library", "Select an imported AudioClip before creating a sound. Set the sound ID, category and playback mode in its Inspector, then add it to your configuration's library.");
            Button(unity, "Create Unity sound from selected clip", () => Selection.activeObject = AudioSetup.CreateSound(Selection.activeObject as AudioClip));
            Callout(unity, "3 · Bind and check playback", "Assign an enabled AudioListener above. Validate and bind the bootstrap object, then save. Enter Play Mode with Audio enabled in God and trigger your AudioEmitter. Clip Inspector audition is available in Edit Mode.");
            Callout(unity, "Information · Unity content", "Unity uses AudioClips and optional AudioMixer routing. FMOD events, banks, global parameters and snapshots require the FMOD integration; they are separate authored assets.");
            var fmod = Section(_setupView, "FMOD integration", "Optional · licensed FMOD for Unity 2.03.14", "audio_fmod_integration", _configuration != null && _configuration.BackendId == AudioBackends.FmodId);
            Callout(fmod, "1 · Import the licensed vendor", "Choose your FMOD for Unity 2.03.14 .unitypackage below. Installation is explicit and Unity audio stays available without it.");

            var importVendor = Button(fmod, "Import licensed FMOD Unity package…", () =>
            {
                string path = EditorUtility.OpenFilePanel("Choose licensed FMOD Unity 2.03.14 package", string.Empty, "unitypackage");
                if (!string.IsNullOrEmpty(path)) UnityEditor.AssetPackage.Package.Import(path, true);
            });
            Callout(fmod, "2 · Install Audio's FMOD integration", "After Unity finishes importing the vendor, install the optional integration. God manages the package operation. Use the standalone Audio window for package installation; God's embedded view hides package actions. Installation does not change your selected backend.");
            var install = Button(fmod, "Install optional FMOD integration", () => AudioSetup.InstallFmod());
            importVendor.AddToClassList("forge-package-management"); install.AddToClassList("forge-package-management");
            // God creates its independent owner with HideAndDontSave. Retain that context across
            // configuration/reload rebuilds so a rebuilt view cannot restore package operations.
            if ((hideFlags & HideFlags.HideAndDontSave) == HideFlags.HideAndDontSave)
            { importVendor.RemoveFromHierarchy(); install.RemoveFromHierarchy(); }
            Callout(fmod, "3 · Prepare content, then select FMOD", "Use the FMOD setup below to verify banks and bind your project with a StudioListener. Existing FMOD projects retain their selection. For another configuration, explicitly select FMOD above after its assignments validate.");
            var installedPanel = TypeCache.GetTypesDerivedFrom<IAudioEditorPanel>().FirstOrDefault(type => !type.IsAbstract && type.GetConstructor(Type.EmptyTypes) != null);
            if (installedPanel != null)
            {
                if (_panel?.GetType() != installedPanel) { _panel?.Dispose(); _panel = (IAudioEditorPanel)Activator.CreateInstance(installedPanel); }
                var panelRoot = new VisualElement { name = "audio_fmod_setup" }; fmod.Add(panelRoot); _panel.Build(panelRoot, this);
                if (_panel is IAudioEditorPanelFeedback feedback) feedback.FindingsChanged += Invalidate;
                _sectionValidation["audio_fmod_integration"].Invalidate();
            }
            else { _panel?.Dispose(); _panel = null; Callout(fmod, "Unavailable · FMOD authoring tools", "Complete steps 1 and 2 to show the native bank, project, authoring and audition controls here."); }
            var pooling = Section(_setupView, "Object Pooling cooperation", "Optional · completion uses the selected backend", "audio_pooling", false);
            Button(pooling, "Add shared Audio completion to selected pooled object", () => AudioSetup.AddPoolingToSelected());
            Callout(pooling, "Information · Return on completion", "With Object Pooling installed, open the intended prefab in Prefab Mode and add shared Audio completion. Assign the sound, select this component in the pool's Completion Sources, then enable Return On Completion. Pause, stop and failure do not count as natural completion. Use an explicit return or lifetime for loops. Legacy FMOD completion is configured inside FMOD integration.");
            var defaults = Section(_defaultsView, "Project volume defaults", "Shared by both backends · takes effect at the next Audio start", "audio_defaults", false);
            Callout(defaults, "Information · Defaults and overrides", "Save these starting levels for the project. Existing player preferences and Settings overrides are retained.");
            DrawDefaults(defaults);
            Button(_defaultsView, "Save shared defaults for next start", () => { string error = AudioProjectDefaults.ValidateSave(_defaultsExpected, _defaultVolumes, _defaultMutes); if (error != null) { Result("Error · " + error, HelpBoxMessageType.Error); Invalidate(); return; } AudioProjectDefaults.Save(_defaultsExpected, _defaultVolumes, _defaultMutes); _defaultsExpected = AudioProjectDefaults.Read(); Invalidate(); Result("God's shared defaults saved. Player and Settings overrides were retained."); });
            Button(_defaultsView, "Reload shared defaults", () => { LoadDefaults(); CreateGUI(); });
            var player = Section(_runtimeView, "Player mix & playback", "Live owned audio · available in Play Mode", "audio_live_mix", false);
            _mixOwnership = Callout(player, "Information · Mix ownership", string.Empty, "audio-mix-ownership");
            _mix = new VisualElement { name = "audio-player-mix" }; player.Add(_mix);
            for (int i = 0; i < 6; i++)
            {
                var category = (FORGE_AUDIO_CATEGORY)i;
                var slider = new Slider(category.ToString().Replace('_', ' '), 0, 1) { showInputField = true };
                slider.RegisterValueChangedCallback(e => Act(() => Require(AudioService.Current.Preferences.SetVolume(category, e.newValue)))); _sliders[i] = slider; _mix.Add(slider);
                var mute = new Toggle("Mute " + category); mute.RegisterValueChangedCallback(e => Act(() => Require(AudioService.Current.Preferences.SetMuted(category, e.newValue)))); _mutes[i] = mute; _mix.Add(mute);
            }
            _playerSave = Button(_runtimeView, "Save player mix", () => Require(AudioService.Current.Preferences.Flush()));
            Button(player, "Inspect owned playback", () => _result.text = AudioService.Current?.DescribeActive() ?? "Audio is unavailable.");
            // Preserve a readable form row and let the independent action area scroll within its remaining height.
            // Actions/results stay outside the form scroll and every collapsed authoring section.
            var actions = new ScrollView(ScrollViewMode.Vertical) { name = "audio_actions" };
            actions.style.flexShrink = 1; actions.style.minHeight = 48; actions.style.maxHeight = Length.Percent(35); root.Add(actions);
            var god = new Button(BrickManagerWindow.Open) { text = "Open Game Forge God", name = "open_game_forge_god" }; actions.Add(god);
            _result = Callout(actions, "Action result", "Ready for an explicit action.", "audio_result");
            if (_panel is IAudioEditorPanelFeedback operationPanel) operationPanel.AttachOperationControls(actions);
            _refresh = root.schedule.Execute(Refresh).Every(200); Refresh();
        }
        /// <summary>Draws editable controls for the retained shared defaults draft.</summary>
        /// <param name="parent">The container for the category defaults controls.</param>
        private void DrawDefaults(VisualElement parent)
        {
            try
            {
                if (_defaultsExpected == null && _defaultsReadError == null) LoadDefaults();
                if (_defaultsReadError != null) { Callout(parent, "Unavailable · Shared defaults", _defaultsReadError); return; }
                for (int i = 0; i < 6; i++)
                {
                    int index = i; string key = ((FORGE_AUDIO_CATEGORY)i).ToString();
                    var slider = new Slider("Default " + key, 0, 1) { value = _defaultVolumes[i], showInputField = true }; slider.RegisterValueChangedCallback(e => { _defaultVolumes[index] = e.newValue; Invalidate(); }); parent.Add(slider);
                    var mute = new Toggle("Default mute " + key) { value = _defaultMutes[i] }; mute.RegisterValueChangedCallback(e => { _defaultMutes[index] = e.newValue; Invalidate(); }); parent.Add(mute);
                }
                Callout(parent, "Information · Retained draft", "Changing configuration or collapsing a section retains these unsaved defaults. Reload explicitly discards this draft and reads the current shared defaults. Save rejects a stale snapshot.");
            }
            catch (Exception error) { _defaultsReadError = error.Message; Callout(parent, "Unavailable · Shared defaults", error.Message); if (!(error is InvalidDataException || error is JsonException || error is ArgumentException || error is InvalidCastException)) ForgeLog.Exception(error, null, "Editor"); }
        }
        /// <summary>Loads the current defaults into a new draft or records why the source is unavailable.</summary>
        private void LoadDefaults()
        {
            _defaultsReadError = null;
            try
            {
                var expected = AudioProjectDefaults.Read(); var volumes = new float[6]; var mutes = new bool[6];
                for (int i = 0; i < 6; i++) { string key = ((FORGE_AUDIO_CATEGORY)i).ToString(); volumes[i] = expected[key]?.Value<float?>("volume") ?? (i == 0 ? .8f : 1); mutes[i] = expected[key]?.Value<bool?>("muted") ?? false; }
                _defaultsExpected = expected; _defaultVolumes = volumes; _defaultMutes = mutes;
            }
            catch (Exception error) { _defaultsExpected = null; _defaultsReadError = error.Message; if (!(error is InvalidDataException || error is JsonException || error is ArgumentException || error is InvalidCastException)) ForgeLog.Exception(error, null, "Editor"); }
            Invalidate();
        }
        /// <summary>Observes live status, edit gates and shared-default changes without repainting stable values.</summary>
        private void Refresh()
        {
            if (_released || _status == null) return;

            var service = AudioService.Current;
            var state = service?.State ?? FORGE_AUDIO_STATE.UNCONFIGURED;
            RefreshRuntimeStatus(service, state);

            bool playing = EditorApplication.isPlayingOrWillChangePlaymode;
            bool compiling = EditorApplication.isCompiling;
            bool importing = EditorApplication.isUpdating;
            bool busy = PackageOperations.instance.Busy;
            SetEnabledIfChanged(_editable, !playing && !compiling && !importing && !busy);
            SetTextIfChanged(_editState, playing ? "Unavailable · Setup requires Edit Mode. Exit Play Mode to edit the configuration."
                : compiling || importing ? "Unavailable · Unity is compiling or importing. Wait for it to finish before editing setup."
                : busy ? "Unavailable · A God package operation is running. Wait for its result before editing setup."
                : "Setup is editable. Opening this window does not install packages or start playback.");

            bool settings = BrickHost.Current != null && BrickHost.Current.TryGet<IForgeSettingsProviderRegistry>(out _);
            long stamp = File.GetLastWriteTimeUtc(_defaultsSettingsPath).Ticks;
            if (_observedService != service || _observedState != state || _observedPlaying != playing || _observedSettings != settings || _observedDefaultsStamp != stamp)
            {
                _observedService = service;
                _observedState = state;
                _observedPlaying = playing;
                _observedSettings = settings;
                _observedDefaultsStamp = stamp;
                Invalidate();
            }

            SetTextIfChanged(_mixOwnership, settings ? "The Settings System controls sound levels. Use its Sound settings and Apply."
                : "Player mix changes apply immediately and save to this player's data. Controls require Play Mode and a Ready Audio service.");
            bool canChangeMix = Application.isPlaying && service != null && state == FORGE_AUDIO_STATE.READY && !settings;
            SetEnabledIfChanged(_mix, canChangeMix);
            SetEnabledIfChanged(_playerSave, canChangeMix);
            if (_activeTab == RuntimeTab && service != null) RefreshRuntimeMix(service.Preferences);
            RefreshTabs();
        }

        /// <summary>Formats the live header only when a displayed Audio value changes.</summary>
        /// <param name="service">The currently observed runtime service, if available.</param>
        /// <param name="state">The observed service lifecycle state.</param>
        private void RefreshRuntimeStatus(AudioService service, FORGE_AUDIO_STATE state)
        {
            if (service == null)
            {
                _displayedRuntimeStatus = null;
                SetTextIfChanged(_status, RuntimeUnavailable);
                return;
            }

            var snapshot = (Backend: service.BackendId, State: state, Voices: service.ActiveCount, Error: service.LastError);
            if (_displayedRuntimeStatus.HasValue && _displayedRuntimeStatus.Value == snapshot) return;

            _status.text = snapshot.Backend + " · " + snapshot.State + " · " + snapshot.Voices + " owned voices · " + snapshot.Error;
            _displayedRuntimeStatus = snapshot;
        }

        /// <summary>Mirrors changed preference values when the Runtime tab is visible without firing edit callbacks.</summary>
        /// <param name="preferences">Player preferences owned by the observed Audio service.</param>
        private void RefreshRuntimeMix(AudioPreferences preferences)
        {
            for (int i = 0; i < _sliders.Length; i++)
            {
                var category = (FORGE_AUDIO_CATEGORY)i;
                float volume = preferences.GetVolume(category);
                bool muted = preferences.GetMuted(category);
                if (_sliders[i].value != volume) _sliders[i].SetValueWithoutNotify(volume);
                if (_mutes[i].value != muted) _mutes[i].SetValueWithoutNotify(muted);
            }
        }

        /// <summary>Updates the local enabled flag only when the owned control changes state.</summary>
        /// <param name="element">The owned UI Toolkit control.</param>
        /// <param name="enabled">Whether the control should accept input locally.</param>
        private static void SetEnabledIfChanged(VisualElement element, bool enabled)
        {
            if (element.enabledSelf != enabled) element.SetEnabled(enabled);
        }

        /// <summary>Applies the next label value only when the visible text changes.</summary>
        /// <param name="label">The owned label to update.</param>
        /// <param name="text">The status to display.</param>
        private static void SetTextIfChanged(Label label, string text)
        {
            if (label.text != text) label.text = text;
        }
        /// <summary>Updates the action result and its severity in the current window.</summary>
        /// <param name="text">The action message to display.</param>
        /// <param name="type">The severity of that message.</param>
        private void Result(string text, HelpBoxMessageType type = HelpBoxMessageType.Info) { if (_result != null) { _result.text = text; _result.parent.RemoveFromClassList("forge-error"); if (_result.parent is HelpBox box) box.messageType = type; } }
        /// <summary>Runs one explicit Audio action, then refreshes findings and presents any actionable failure.</summary>
        /// <param name="action">The selected authoring or runtime action.</param>
        private void Act(Action action) { try { Result("Ready for an explicit action."); action(); Invalidate(); } catch (Exception error) { Result("Error · " + error.Message, HelpBoxMessageType.Error); if (!(error is InvalidOperationException || error is ArgumentException || error is InvalidDataException || error is JsonException)) ForgeLog.Exception(error, null, "Editor"); Invalidate(); } }
        /// <summary>Creates a themed button that invokes the supplied explicit action.</summary>
        /// <param name="parent">The destination for the button.</param>
        /// <param name="label">The user-visible action label.</param>
        /// <param name="action">The callback invoked through the action result handler.</param>
        /// <returns>The attached button.</returns>
        private Button Button(VisualElement parent, string label, Action action)
        {
            var button = new Button(() => Act(action)) { text = label }; button.AddToClassList("forge-primary"); parent.Add(button); return button;
        }
        /// <summary>Creates a titled instructional card in the selected workflow container.</summary>
        /// <param name="parent">The destination for the card.</param>
        /// <param name="title">The visible card heading.</param>
        /// <param name="description">The instructional card copy.</param>
        /// <param name="name">The stable Editor element name.</param>
        /// <returns>The attached card container.</returns>
        private static VisualElement Card(VisualElement parent, string title, string description, string name)
        {
            var card = new VisualElement { name = name }; card.AddToClassList("forge-card");
            Text(card, title).AddToClassList("forge-title"); Text(card, description).AddToClassList("forge-secondary"); parent.Add(card); return card;
        }
        /// <summary>Creates a collapsible section with a cached read-only Audio validation provider.</summary>
        /// <param name="parent">The destination for the section.</param>
        /// <param name="title">The visible section heading.</param>
        /// <param name="description">The instructions shown inside the section.</param>
        /// <param name="name">The stable section name used for validation routing.</param>
        /// <param name="expanded">Whether the section starts expanded.</param>
        /// <returns>The attached section content container.</returns>
        private VisualElement Section(VisualElement parent, string title, string description, string name, bool expanded)
        {
            var cache = new ForgeAuthoringValidation(() => EvaluateSection(name)); _validation.Add(cache); _sectionValidation[name] = cache;
            cache.Invalidated += NavigationChanged;
            var section = new ForgeAuthoringSection(title, "", cache, expanded, name); section.Root.name = name; _sections.Add(section); parent.Add(section.Root);
            Text(section.Controls, description).AddToClassList("forge-secondary"); return section.Controls;
        }
        /// <summary>Dispatches one workflow section to its read-only source checks and reports unsupported scope.</summary>
        /// <param name="name">The workflow section to inspect.</param>
        /// <returns>The read-only results and their checked scope.</returns>
        private IEnumerable<ForgeAuthoringObjectResult> EvaluateSection(string name)
        {
            if (name == "audio_binding" || name == "audio_unity_integration")
            {
                if (name == "audio_unity_integration" && _configuration && _configuration.BackendId != AudioBackends.UnityId) { yield return new ForgeAuthoringObjectResult("Unity integration", FORGE_AUTHORING_STATE.NOT_CHECKED, detail: "Unity is not this project's selected backend. Authored assignments are retained."); yield break; }
                yield return AudioAuthoringRules.Binding(_configuration, _listener);
                if (name == "audio_binding" && Selection.activeGameObject)
                {
                    string ownership = AudioSourceRules.BindingOwnership(Selection.activeGameObject);
                    yield return ForgeAuthoringObjectResult.Checked(Selection.activeGameObject, ownership == null ? Array.Empty<ForgeAuthoringFinding>() : new[] { new ForgeAuthoringFinding("", "Selected owner scene", ownership) });
                }
                yield break;
            }
            if (name == "audio_fmod_integration")
            {
                if (_panel is IAudioEditorPanelFeedback feedback)
                    foreach (var result in feedback.EvaluateAuthoring()) yield return result;
                if (_configuration && _configuration.BackendId == AudioBackends.FmodId) yield return AudioAuthoringRules.Binding(_configuration, _listener);
                else yield return new ForgeAuthoringObjectResult("FMOD integration", FORGE_AUTHORING_STATE.NOT_CHECKED, detail: "FMOD is optional and is not the selected backend. Vendor-specific authoring and native lifetime acceptance are separate; opening this section does not install or initialize it.");
                yield break;
            }
            if (name == "audio_defaults")
            {
                if (_defaultsExpected == null && _defaultsReadError == null) LoadDefaults();
                if (_defaultsReadError != null) { yield return new ForgeAuthoringObjectResult("Shared defaults", FORGE_AUTHORING_STATE.UNAVAILABLE, detail: _defaultsReadError); yield break; }
                string error;
                try { error = AudioProjectDefaults.ValidateSave(_defaultsExpected, _defaultVolumes, _defaultMutes); }
                catch (InvalidDataException readError) { error = readError.Message; }
                catch (JsonException readError) { error = readError.Message; }
                yield return new ForgeAuthoringObjectResult("Shared defaults draft", FORGE_AUTHORING_STATE.CHECKED, error == null ? null : new[] { new ForgeAuthoringFinding("", "Defaults", error) }); yield break;
            }
            if (name == "audio_pooling")
            {
                if (!AudioSetup.PoolingAvailable(out string reason)) { yield return new ForgeAuthoringObjectResult("Optional Object Pooling", FORGE_AUTHORING_STATE.UNAVAILABLE, detail: reason); yield break; }
                yield return new ForgeAuthoringObjectResult("Optional Object Pooling", FORGE_AUTHORING_STATE.NOT_CHECKED, detail: reason + " Select the intended opened prefab/scene object, then configure Completion Sources and Return On Completion. Source availability alone does not certify its lease workflow."); yield break;
            }
            yield return new ForgeAuthoringObjectResult("Live audio", FORGE_AUTHORING_STATE.NOT_CHECKED, detail: "These controls expose actual runtime ownership. They do not start a health check or certify physical listening/device acceptance.");
        }
        /// <summary>Opens a workflow and applies its current values before the next scheduled refresh.</summary>
        /// <param name="tab">The Audio workflow tab selected by the user.</param>
        private void SelectTab(int tab)
        {
            _activeTab = tab;
            SessionState.SetInt("Geurts.Audio.WorkflowTab", tab);
            NavigationChanged();
            Refresh();
        }

        /// <summary>Marks tab findings stale without rebuilding navigation during the live-status poll.</summary>
        private void NavigationChanged() { _navigationDirty = true; }
        /// <summary>Invalidates owned source findings and the dependent navigation summaries.</summary>
        private void Invalidate() { NavigationChanged(); foreach (var cache in _validation) cache.Invalidate(); }
        /// <summary>Updates navigation only after a tab, validation input or owned context changes.</summary>
        private void RefreshTabs()
        {
            if (_released || _setupView == null || !_navigationDirty) return;
            _navigationDirty = false;
            _setupView.style.display = _activeTab == 0 ? DisplayStyle.Flex : DisplayStyle.None; _defaultsView.style.display = _activeTab == 1 ? DisplayStyle.Flex : DisplayStyle.None; _runtimeView.style.display = _activeTab == RuntimeTab ? DisplayStyle.Flex : DisplayStyle.None;
            var names = new[] { new[] { "audio_binding", "audio_unity_integration", "audio_fmod_integration", "audio_pooling" }, new[] { "audio_defaults" }, new[] { "audio_live_mix" } }; var titles = new[] { "Setup", "Defaults", "Runtime" };
            for (int i = 0; i < 3; i++)
            {
                var summaries = names[i].Where(name => _sectionValidation.ContainsKey(name)).Select(name => _sectionValidation[name].Summary()).ToArray();
                var highest = summaries.OrderByDescending(summary => (int)summary.Severity).FirstOrDefault(summary => summary.FindingCount > 0);
                string state = highest != null ? highest.SeverityLabel : summaries.Any(summary => summary.UnavailableObjects > 0) ? "Unavailable" : summaries.All(summary => summary.Clean) ? "Checked" : "Not checked";
                _tabs[i].text = titles[i] + " — " + state; _tabIcons[i].image = ForgeAuthoringPresentation.Icon(highest?.Severity ?? FORGE_AUTHORING_SEVERITY.INFORMATION);
                _tabs[i].EnableInClassList("forge-primary", _activeTab == i);
            }
        }
        /// <summary>Creates a named HelpBox message label for owned status updates.</summary>
        /// <param name="parent">The destination for the HelpBox.</param>
        /// <param name="title">The visible message heading.</param>
        /// <param name="message">The message body.</param>
        /// <param name="name">An optional stable Editor element name.</param>
        /// <returns>The wrapped message label inside the HelpBox.</returns>
        private static Label Callout(VisualElement parent, string title, string message, string name = null)
        {
            // Let Unity lay out one wrapped text column beside its native severity icon.
            var box = new HelpBox(title + "\n" + message, HelpBoxMessageType.Info);
            box.style.flexShrink = 0; parent.Add(box);
            var label = box.Q<Label>(); label.name = name;
            label.style.whiteSpace = WhiteSpace.Normal; label.style.minWidth = 0; label.style.flexShrink = 1;
            return label;
        }
        /// <summary>Adds a named, wrapping text label to the selected workflow container.</summary>
        /// <param name="parent">The destination for the label.</param>
        /// <param name="value">The text to display.</param>
        /// <param name="name">An optional stable Editor element name.</param>
        /// <returns>The attached wrapping label.</returns>
        private static Label Text(VisualElement parent, string value, string name = null) { var label = new Label(value) { name = name }; label.style.whiteSpace = WhiteSpace.Normal; label.style.flexShrink = 0; parent.Add(label); return label; }
        /// <summary>Reports a failed Audio operation with its supplied explanation or status.</summary>
        /// <param name="result">The result returned by the selected Audio operation.</param>
        private static void Require(ForgeAudioResult result) { if (!result.Accepted) throw new InvalidOperationException(result.Explanation ?? result.Status.ToString()); }
        /// <summary>Stops status refresh and disposes section validation, releasing the optional panel when requested.</summary>
        /// <param name="releasePanel">Whether to dispose the optional panel instead of retaining a reusable feedback panel.</param>
        private void ReleaseView(bool releasePanel = true)
        {
            _released = true; _refresh?.Pause(); _refresh = null;
            _defaultsSettingsPath = null;
            _displayedRuntimeStatus = null;
            if (_panel is IAudioEditorPanelFeedback feedback) feedback.FindingsChanged -= Invalidate;
            if (releasePanel || !(_panel is IAudioEditorPanelFeedback)) { _panel?.Dispose(); _panel = null; }
            foreach (var section in _sections) section.Dispose(); _sections.Clear();
            foreach (var cache in _validation) cache.Dispose(); _validation.Clear(); _sectionValidation.Clear();
        }
        /// <summary>Marks the window lifetime ended and releases every owned view resource.</summary>
        private void ReleaseResources() { _lifetimeEnded = true; ReleaseView(); }
        /// <summary>Restores the last workflow tab and registers reload and quit cleanup.</summary>
        private void OnEnable() { _lifetimeEnded = false; _activeTab = Mathf.Clamp(SessionState.GetInt("Geurts.Audio.WorkflowTab", 0), 0, 2); AssemblyReloadEvents.beforeAssemblyReload += ReleaseResources; EditorApplication.quitting += ReleaseResources; }
        /// <summary>Withdraws cleanup callbacks and releases resources when the window closes.</summary>
        private void OnDisable() { AssemblyReloadEvents.beforeAssemblyReload -= ReleaseResources; EditorApplication.quitting -= ReleaseResources; ReleaseResources(); }
    }
}
