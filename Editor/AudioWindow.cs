// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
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
        private Label _status, _result, _mixOwnership;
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
            _status = Text(scroll, "Audio " + AudioBrick.PackageVersion, "audio_status");
            Text(scroll, "New configurations use Unity AudioClips. Existing FMOD definitions retain FMOD. Backend assignments are separate and retained when switching.");
            _editable = new VisualElement(); scroll.Add(_editable);
            var configuration = new ObjectField("Audio configuration") { objectType = typeof(AudioProjectConfiguration), value = _configuration, allowSceneObjects = false, name = "audio_configuration" };
            configuration.RegisterValueChangedCallback(e => { _configuration = e.newValue as AudioProjectConfiguration; CreateGUI(); }); _editable.Add(configuration);
            var listener = new ObjectField("Bootstrap listener") { objectType = typeof(Component), value = _listener, allowSceneObjects = true, name = "audio_listener" };
            listener.RegisterValueChangedCallback(e => _listener = e.newValue as Component); _editable.Add(listener);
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
            })); _editable.Add(backend);
            Button(_editable, "Create Unity configuration", () => { _configuration = AudioSetup.CreateConfiguration(); CreateGUI(); });
            Button(_editable, "Create Unity sound from selected clip", () => Selection.activeObject = AudioSetup.CreateSound(Selection.activeObject as AudioClip));
            Button(_editable, "Validate selected configuration", () =>
            {
                if (!_configuration) throw new InvalidOperationException("Select an Audio configuration.");
                using (var candidate = AudioBackends.Create(_configuration.BackendId))
                { string error = candidate.Validate(_configuration, _listener); _result.text = error ?? "Source configuration valid. " + candidate.Limitations + " Runtime readiness and listening require separate checks."; }
            });
            Button(_editable, "Bind selected bootstrap object", () => { AudioSetup.BindSelected(Selection.activeGameObject, _configuration, _listener); _result.text = "Bootstrap binding updated with Undo. The scene remains unsaved."; });
            Text(_editable, "Keep the binding in the retained bootstrap scene. Assign an AudioListener for Unity or StudioListener for FMOD. Unity clip Inspector audition is available outside Play; owned runtime playback is tested in Play Mode.");
            Text(_editable, "FMOD installation is explicit: import your licensed FMOD for Unity 2.03.14 package first, then install Audio's optional integration. Vendor absence does not block Unity audio.");
            Button(_editable, "Import licensed FMOD Unity package…", () =>
            {
                string path = EditorUtility.OpenFilePanel("Choose licensed FMOD Unity 2.03.14 package", string.Empty, "unitypackage");
                if (!string.IsNullOrEmpty(path)) AssetDatabase.ImportPackage(path, true);
            });
            Button(_editable, "Install optional FMOD integration", () => AudioSetup.InstallFmod());
            var installedPanel = TypeCache.GetTypesDerivedFrom<IAudioEditorPanel>().FirstOrDefault(type => !type.IsAbstract && type.GetConstructor(Type.EmptyTypes) != null);
            if (installedPanel != null) { _panel = (IAudioEditorPanel)Activator.CreateInstance(installedPanel); var panelRoot = new VisualElement { name = "audio_fmod_setup" }; _editable.Add(panelRoot); _panel.Build(panelRoot, this); }
            else Text(scroll, "FMOD authoring and native validation controls appear here after the optional integration is installed.");
            Button(_editable, "Add shared Audio completion to selected pooled object", () => AudioSetup.AddPoolingToSelected());
            Text(_editable, "Object Pooling is optional. The shared completion component plays the selected Audio backend and returns natural completion separately from pause, stop and failure. FMOD's legacy native completion component remains in its integration panel.");
            DrawDefaults(_editable);
            _mixOwnership = Text(scroll, string.Empty, "audio-mix-ownership");
            _mix = new VisualElement { name = "audio-player-mix" }; scroll.Add(_mix);
            for (int i = 0; i < 6; i++)
            {
                var category = (FORGE_AUDIO_CATEGORY)i;
                var slider = new Slider(category.ToString().Replace('_', ' '), 0, 1) { showInputField = true };
                slider.RegisterValueChangedCallback(e => Act(() => Require(AudioService.Current.Preferences.SetVolume(category, e.newValue)))); _sliders[i] = slider; _mix.Add(slider);
                var mute = new Toggle("Mute " + category); mute.RegisterValueChangedCallback(e => Act(() => Require(AudioService.Current.Preferences.SetMuted(category, e.newValue)))); _mutes[i] = mute; _mix.Add(mute);
            }
            Button(_mix, "Save player mix", () => Require(AudioService.Current.Preferences.Flush()));
            Button(scroll, "Inspect owned playback", () => _result.text = AudioService.Current?.DescribeActive() ?? "Audio is unavailable.");
            var god = new Button(BrickManagerWindow.Open) { text = "Open Game Forge God", name = "open_game_forge_god" }; scroll.Add(god);
            _result = Text(scroll, "Ready for an explicit action.", "audio_result");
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
            _editable.SetEnabled(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !PackageOperations.instance.Busy);
            bool settings = BrickHost.Current != null && BrickHost.Current.TryGet<IForgeSettingsProviderRegistry>(out _);
            _mixOwnership.text = settings ? "The Settings System controls sound levels. Use its Sound settings and Apply." : "Player mix changes apply immediately and save to this player's data.";
            _mix.SetEnabled(Application.isPlaying && service != null && service.State == FORGE_AUDIO_STATE.READY && !settings);
            if (service != null) for (int i = 0; i < 6; i++) { _sliders[i].SetValueWithoutNotify(service.Preferences.GetVolume((FORGE_AUDIO_CATEGORY)i)); _mutes[i].SetValueWithoutNotify(service.Preferences.GetMuted((FORGE_AUDIO_CATEGORY)i)); }
        }
        private void Act(Action action) { try { action(); } catch (Exception error) { if (_result != null) _result.text = error.Message; } }
        private void Button(VisualElement parent, string label, Action action) => parent.Add(new Button(() => Act(action)) { text = label });
        private static Label Text(VisualElement parent, string value, string name = null) { var label = new Label(value) { name = name }; label.style.whiteSpace = WhiteSpace.Normal; parent.Add(label); return label; }
        private static void Require(ForgeAudioResult result) { if (!result.Accepted) throw new InvalidOperationException(result.Explanation ?? result.Status.ToString()); }
        private void OnDisable() { _refresh?.Pause(); _panel?.Dispose(); _panel = null; }
    }
}
