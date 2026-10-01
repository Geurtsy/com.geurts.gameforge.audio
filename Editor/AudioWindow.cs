// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using Geurts.GameForge.God;
using Geurts.GameForge.God.Editor;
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
        void Build(VisualElement parent, EditorWindow owner);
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
        public static string BankFolder { get => EditorPrefs.GetString("Geurts.Audio.BankFolder." + Application.dataPath, string.Empty); set => EditorPrefs.SetString("Geurts.Audio.BankFolder." + Application.dataPath, value); }
        /// <summary>Opens the single Audio catalogue workspace without starting audio or changing content.</summary>
        [MenuItem("Tools/Geurts Game Forge/Audio"), BrickEditorMenu(AudioBrick.PackageId)]
        public static void Open() => ForgeEditorTheme.OpenWindow<AudioWindow>(new Vector2(440, 440), "Audio");
        /// <summary>Builds explicit setup controls using God's shared theme.</summary>
        public void CreateGUI()
        {
            _refresh?.Pause(); _panel?.Dispose(); _panel = null;
            var root = rootVisualElement; root.Clear(); ForgeEditorTheme.ApplyToolkit(root);
            var scroll = new ScrollView { name = "audio_content" }; root.Add(scroll);
            var header = Card(scroll, "Audio", "Set up one playback backend, then manage shared sound levels.", "audio_header");
            header.AddToClassList("forge-header");
            _status = Text(header, "Audio " + AudioBrick.PackageVersion, "audio_status");
            Callout(header, "Information · Choose the integration you need",
                "Unity audio works without FMOD. Existing FMOD configurations keep their selected backend. Switching retains separate sound assignments and starts only the selected backend.");
            _editState = Text(scroll, string.Empty, "audio_edit_state");
            _editable = new VisualElement(); scroll.Add(_editable);
            var binding = Card(_editable, "Configuration & scene binding", "Use these shared controls for either integration.", "audio_binding");
            Callout(binding, "Information · Select before switching", "Choose your configuration and its listener first. Unity needs an AudioListener; FMOD needs a StudioListener. Select the backend only after its content is ready.");
            var configuration = new ObjectField("Audio configuration") { objectType = typeof(AudioProjectConfiguration), value = _configuration, allowSceneObjects = false, name = "audio_configuration" };
            configuration.RegisterValueChangedCallback(e => { _configuration = e.newValue as AudioProjectConfiguration; CreateGUI(); }); binding.Add(configuration);
            var listener = new ObjectField("Bootstrap listener") { objectType = typeof(Component), value = _listener, allowSceneObjects = true, name = "audio_listener" };
            listener.RegisterValueChangedCallback(e => _listener = e.newValue as Component); binding.Add(listener);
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
                _result.text = "Backend selected with Undo. Save the configuration explicitly. Only this backend starts on the next Audio binding.";
            })); binding.Add(backend);
            Button(binding, "Validate selected configuration", () =>
            {
                if (!_configuration) throw new InvalidOperationException("Select an Audio configuration.");
                using (var candidate = AudioBackends.Create(_configuration.BackendId))
                { string error = candidate.Validate(_configuration, _listener); _result.text = error == null ? "Source configuration valid. " + candidate.Limitations + " Runtime readiness and listening require separate checks." : "Failed · " + error; if (error != null) _result.parent.AddToClassList("forge-error"); }
            });
            Button(binding, "Bind selected bootstrap object", () => { AudioSetup.BindSelected(Selection.activeGameObject, _configuration, _listener); _result.text = "Bootstrap binding updated with Undo. The scene remains unsaved."; });
            Callout(binding, "Information · Validate, bind, then save", "Select the owner in your retained bootstrap scene. Validate the configuration, then bind that object. Binding supports Undo and leaves the scene unsaved. Save your intended assets and scene yourself.");
            var unity = Section(_editable, "Unity integration", "Built-in audio · no FMOD installation needed", "audio_unity_integration", _configuration == null || _configuration.BackendId == AudioBackends.UnityId);
            Callout(unity, "1 · Create your configuration", "Create a Unity configuration, or select an existing one above. A new configuration includes an empty sound library.");
            Button(unity, "Create Unity configuration", () => { _configuration = AudioSetup.CreateConfiguration(); CreateGUI(); });
            Callout(unity, "2 · Add sounds to the library", "Select an imported AudioClip before creating a sound. Set the sound ID, category and playback mode in its Inspector, then add it to your configuration's library.");
            Button(unity, "Create Unity sound from selected clip", () => Selection.activeObject = AudioSetup.CreateSound(Selection.activeObject as AudioClip));
            Callout(unity, "3 · Bind and check playback", "Assign an enabled AudioListener above. Validate and bind the bootstrap object, then save. Enter Play Mode with Audio enabled in God and trigger your AudioEmitter. Clip Inspector audition is available in Edit Mode.");
            Callout(unity, "Information · Unity content", "Unity uses AudioClips and optional AudioMixer routing. FMOD events, banks, global parameters and snapshots require the FMOD integration; they are separate authored assets.");
            var fmod = Section(_editable, "FMOD integration", "Optional · licensed FMOD for Unity 2.03.14", "audio_fmod_integration", _configuration != null && _configuration.BackendId == AudioBackends.FmodId);
            Callout(fmod, "1 · Import the licensed vendor", "Choose your FMOD for Unity 2.03.14 .unitypackage below. Installation is explicit and Unity audio stays available without it.");

            Button(fmod, "Import licensed FMOD Unity package…", () =>
            {
                string path = EditorUtility.OpenFilePanel("Choose licensed FMOD Unity 2.03.14 package", string.Empty, "unitypackage");
                if (!string.IsNullOrEmpty(path)) AssetDatabase.ImportPackage(path, true);
            });
            Callout(fmod, "2 · Install Audio's FMOD integration", "After Unity finishes importing the vendor, install the optional integration. God manages the package operation. Use the standalone Audio window for package installation; God's embedded view hides package actions. Installation does not change your selected backend.");
            var install = Button(fmod, "Install optional FMOD integration", () => AudioSetup.InstallFmod());
            install.AddToClassList("forge-package-management");
            Callout(fmod, "3 · Prepare content, then select FMOD", "Use the FMOD setup below to verify banks and bind your project with a StudioListener. Existing FMOD projects retain their selection. For another configuration, explicitly select FMOD above after its assignments validate.");
            var installedPanel = TypeCache.GetTypesDerivedFrom<IAudioEditorPanel>().FirstOrDefault(type => !type.IsAbstract && type.GetConstructor(Type.EmptyTypes) != null);
            if (installedPanel != null) { _panel = (IAudioEditorPanel)Activator.CreateInstance(installedPanel); var panelRoot = new VisualElement { name = "audio_fmod_setup" }; fmod.Add(panelRoot); _panel.Build(panelRoot, this); }
            else Callout(fmod, "Unavailable · FMOD authoring tools", "Complete steps 1 and 2 to show the native bank, project, authoring and audition controls here.");
            var pooling = Section(_editable, "Object Pooling cooperation", "Optional · completion uses the selected backend", "audio_pooling", false);
            Button(pooling, "Add shared Audio completion to selected pooled object", () => AudioSetup.AddPoolingToSelected());
            Callout(pooling, "Information · Return on completion", "With Object Pooling installed, open the intended prefab in Prefab Mode and add shared Audio completion. Assign the sound, select this component in the pool's Completion Sources, then enable Return On Completion. Pause, stop and failure do not count as natural completion. Use an explicit return or lifetime for loops. Legacy FMOD completion is configured inside FMOD integration.");
            var defaults = Section(_editable, "Project volume defaults", "Shared by both backends · takes effect at the next Audio start", "audio_defaults", false);
            Callout(defaults, "Information · Defaults and overrides", "Save these starting levels for the project. Existing player preferences and Settings overrides are retained.");
            DrawDefaults(defaults);
            var player = Section(scroll, "Player mix & playback", "Live owned audio · available in Play Mode", "audio_live_mix", false);
            _mixOwnership = Callout(player, "Information · Mix ownership", string.Empty, "audio-mix-ownership");
            _mix = new VisualElement { name = "audio-player-mix" }; player.Add(_mix);
            for (int i = 0; i < 6; i++)
            {
                var category = (FORGE_AUDIO_CATEGORY)i;
                var slider = new Slider(category.ToString().Replace('_', ' '), 0, 1) { showInputField = true };
                slider.RegisterValueChangedCallback(e => Act(() => Require(AudioService.Current.Preferences.SetVolume(category, e.newValue)))); _sliders[i] = slider; _mix.Add(slider);
                var mute = new Toggle("Mute " + category); mute.RegisterValueChangedCallback(e => Act(() => Require(AudioService.Current.Preferences.SetMuted(category, e.newValue)))); _mutes[i] = mute; _mix.Add(mute);
            }
            Button(_mix, "Save player mix", () => Require(AudioService.Current.Preferences.Flush()));
            Button(player, "Inspect owned playback", () => _result.text = AudioService.Current?.DescribeActive() ?? "Audio is unavailable.");
            var god = new Button(BrickManagerWindow.Open) { text = "Open Game Forge God", name = "open_game_forge_god" }; scroll.Add(god);
            _result = Callout(scroll, "Action result", "Ready for an explicit action.", "audio_result");
            _refresh = root.schedule.Execute(Refresh).Every(200); Refresh();
        }
        private void DrawDefaults(VisualElement parent)
        {
            try
            {
                var expected = AudioProjectDefaults.Read(); var volumes = new float[6]; var mutes = new bool[6];
                for (int i = 0; i < 6; i++)
                {
                    int index = i; string key = ((FORGE_AUDIO_CATEGORY)i).ToString();
                    volumes[i] = expected[key]?.Value<float?>("volume") ?? (i == 0 ? .8f : 1); mutes[i] = expected[key]?.Value<bool?>("muted") ?? false;
                    var slider = new Slider("Default " + key, 0, 1) { value = volumes[i], showInputField = true }; slider.RegisterValueChangedCallback(e => volumes[index] = e.newValue); parent.Add(slider);
                    var mute = new Toggle("Default mute " + key) { value = mutes[i] }; mute.RegisterValueChangedCallback(e => mutes[index] = e.newValue); parent.Add(mute);
                }
                Button(parent, "Save shared defaults for next start", () => { AudioProjectDefaults.Save(expected, volumes, mutes); expected = AudioProjectDefaults.Read(); _result.text = "God's shared defaults saved. Player and Settings overrides were retained."; });
            }
            catch (Exception error) { Text(parent, error.Message); }
        }
        private void Refresh()
        {
            var service = AudioService.Current;
            _status.text = service == null ? "Audio " + AudioBrick.PackageVersion + " · runtime unavailable" : service.BackendId + " · " + service.State + " · " + service.ActiveCount + " owned voices · " + service.LastError;
            bool playing = EditorApplication.isPlayingOrWillChangePlaymode;
            bool compiling = EditorApplication.isCompiling;
            bool importing = EditorApplication.isUpdating;
            bool busy = PackageOperations.instance.Busy;
            _editable.SetEnabled(!playing && !compiling && !importing && !busy);
            _editState.text = playing ? "Unavailable · Setup requires Edit Mode. Exit Play Mode to edit the configuration." : compiling || importing ? "Unavailable · Unity is compiling or importing. Wait for it to finish before editing setup." : busy ? "Unavailable · A God package operation is running. Wait for its result before editing setup." : "Setup is editable. Opening this window does not install packages or start playback.";
            bool settings = BrickHost.Current != null && BrickHost.Current.TryGet<IForgeSettingsProviderRegistry>(out _);
            _mixOwnership.text = settings ? "The Settings System controls sound levels. Use its Sound settings and Apply." : "Player mix changes apply immediately and save to this player's data. Controls require Play Mode and a Ready Audio service.";
            _mix.SetEnabled(Application.isPlaying && service != null && service.State == FORGE_AUDIO_STATE.READY && !settings);
            if (service != null) for (int i = 0; i < 6; i++) { _sliders[i].SetValueWithoutNotify(service.Preferences.GetVolume((FORGE_AUDIO_CATEGORY)i)); _mutes[i].SetValueWithoutNotify(service.Preferences.GetMuted((FORGE_AUDIO_CATEGORY)i)); }
        }
        private void Act(Action action) { try { _result?.parent.RemoveFromClassList("forge-error"); action(); } catch (Exception error) { if (_result != null) { _result.text = "Failed · " + error.Message; _result.parent.AddToClassList("forge-error"); } } }
        private Button Button(VisualElement parent, string label, Action action)
        {
            var button = new Button(() => Act(action)) { text = label }; button.AddToClassList("forge-primary"); parent.Add(button); return button;
        }
        private static VisualElement Card(VisualElement parent, string title, string description, string name)
        {
            var card = new VisualElement { name = name }; card.AddToClassList("forge-card");
            Text(card, title).AddToClassList("forge-title"); Text(card, description).AddToClassList("forge-secondary"); parent.Add(card); return card;
        }
        private static VisualElement Section(VisualElement parent, string title, string description, string name, bool expanded)
        {
            var foldout = new Foldout { text = title, value = expanded, name = name, viewDataKey = name };
            foldout.AddToClassList("forge-card"); parent.Add(foldout);
            var heading = foldout.Q<Toggle>(); if (heading != null) { heading.style.unityFontStyleAndWeight = FontStyle.Bold; var label = heading.Q<Label>(); if (label != null) label.style.color = ForgeEditorTheme.Green; }
            Text(foldout, description).AddToClassList("forge-secondary"); return foldout;
        }
        private static Label Callout(VisualElement parent, string title, string message, string name = null)
        {
            var box = new HelpBox(string.Empty, HelpBoxMessageType.Info);
            box.style.flexDirection = FlexDirection.Column;
            // The native HelpBox row is replaced by readable title/body lines; the shared callout styling remains.
            var nativeLabel = box.Q<Label>(); if (nativeLabel != null) nativeLabel.style.display = DisplayStyle.None;
            var nativeIcon = box.Q(className: "unity-help-box__icon"); if (nativeIcon != null) nativeIcon.style.display = DisplayStyle.None;
            parent.Add(box);
            var heading = Text(box, title); heading.style.unityFontStyleAndWeight = FontStyle.Bold; return Text(box, message, name);
        }
        private static Label Text(VisualElement parent, string value, string name = null) { var label = new Label(value) { name = name }; label.style.whiteSpace = WhiteSpace.Normal; parent.Add(label); return label; }
        private static void Require(ForgeAudioResult result) { if (!result.Accepted) throw new InvalidOperationException(result.Explanation ?? result.Status.ToString()); }
        private void OnDisable() { _refresh?.Pause(); _panel?.Dispose(); _panel = null; }
    }
}
