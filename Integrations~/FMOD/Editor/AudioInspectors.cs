// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Geurts.GameForge.God.Editor;
using UnityEditor;
using UnityEngine;
namespace Geurts.GameForge.Audio.Editor
{
    [CustomEditor(typeof(Geurts.GameForge.ObjectPooling.FMOD.ObjectPoolFmodCompletion)), CanEditMultipleObjects]
    internal sealed class FmodPoolingEditor : AudioSourceEditor { }
    internal abstract class AudioSourceEditor : ForgeThemedEditor
    {
        /// <summary>Preserves Odin multi-edit and Undo while preventing source changes during Play Mode.</summary>
        public override void OnInspectorGUI()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) EditorGUILayout.HelpBox("Source editing is disabled during Play. Runtime controls below are transient.", MessageType.Info);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode)) base.OnInspectorGUI();
        }
    }
    [CustomEditor(typeof(SoundDefinition)), CanEditMultipleObjects]
    internal sealed class SoundDefinitionEditor : AudioSourceEditor
    {
        private string _validation = "Validate built content explicitly to inspect current native metadata.";
        private ForgeEditorTheme _controlsTheme;
        private float _auditionGain = .25f;
        private AudioMetadata.Parameter[] _parameters;
        private string _parameterBuild;
        private FMOD.GUID _parameterEvent;
        private int _parameterIndex, _labelIndex;
        private float _parameterValue;
        /// <summary>Shows explicit single-selection audition and metadata actions with no audio on selection.</summary>
        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();
            _controlsTheme = _controlsTheme ?? new ForgeEditorTheme();
            using (_controlsTheme.Scope())
            {
                if (targets.Length != 1) { EditorGUILayout.HelpBox("Select one definition to validate or audition. Source fields retain multi-edit support.", MessageType.Info); return; }
                var sound = (SoundDefinition)target;
                string sourceError = sound.Validate(); if (sourceError != null) EditorGUILayout.HelpBox(sourceError, MessageType.Error);
                EditorGUILayout.LabelField("Identity", sound.Id ?? "", EditorStyles.wordWrappedLabel);
                EditorGUILayout.SelectableLabel(sound.Event.Guid.ToString(), EditorStyles.textField, GUILayout.Height(EditorGUIUtility.singleLineHeight));
                if (GUILayout.Button("Copy Sound Identifier")) EditorGUIUtility.systemCopyBuffer = sound.Id ?? "";
                if (GUILayout.Button("Locate Bank Group")) EditorGUIUtility.PingObject(sound.BankGroup);
                if (GUILayout.Button("Locate FMOD Event"))
                {
                    // The integration's event picker remains the source of native navigation and linking.
                    FMODUnity.EventBrowser.ShowWindow();
                    EditorWindow.GetWindow<FMODUnity.EventBrowser>().FrameEvent(sound.Event.Path);
                }
                using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    if (GUILayout.Button("Validate built metadata"))
                    {
                        _parameters = null;
                        try { _validation = AudioMetadata.Inspect(sound, AudioWindow.BankFolder); _parameters = AudioMetadata.ReadParameters(sound, AudioWindow.BankFolder); _parameterBuild = AudioContentImport.VerifyBundle(AudioWindow.BankFolder).Value<string>("buildId"); _parameterEvent = sound.Event.Guid; _parameterIndex = 0; _labelIndex = 0; if (_parameters.Length > 0) _parameterValue = _parameters[0].Default; }
                        catch (System.Exception error) { _validation = error.Message; }
                    }
                    DrawParameterPicker(sound);
                    _auditionGain = EditorGUILayout.Slider("Audition gain", _auditionGain, 0, 1);
                    if (GUILayout.Button("Play audition")) AudioPreview.Play(sound, AudioWindow.BankFolder, this, _auditionGain);
                }
                if (GUILayout.Button("Stop audition")) AudioPreview.Stop();
                EditorGUILayout.HelpBox(AudioPreview.LastResult, MessageType.Info);
                EditorGUILayout.SelectableLabel(_validation, EditorStyles.wordWrappedLabel, GUILayout.MinHeight(80));
            }
        }
        private void DrawParameterPicker(SoundDefinition sound)
        {
            if (_parameters == null) return;
            if (_parameters.Length == 0) { EditorGUILayout.HelpBox("This built event has no exposed parameters.", MessageType.Info); return; }
            string[] names = System.Array.ConvertAll(_parameters, item => item.Name);
            int selected = EditorGUILayout.Popup("Built parameter", _parameterIndex, names);
            if (selected != _parameterIndex) { _parameterIndex = selected; _parameterValue = _parameters[selected].Default; _labelIndex = 0; }
            var parameter = _parameters[_parameterIndex];
            EditorGUILayout.LabelField("Authored default", parameter.Default.ToString());
            if (!parameter.Writable) { EditorGUILayout.HelpBox("This parameter is global, automatic or read-only. It cannot be an instance override.", MessageType.Info); return; }
            if (parameter.Labels != null) _labelIndex = EditorGUILayout.Popup("Exact label", _labelIndex, parameter.Labels);
            else
            {
                _parameterValue = EditorGUILayout.Slider("Initial value", _parameterValue, parameter.Minimum, parameter.Maximum);
                if ((parameter.Flags & FMOD.Studio.PARAMETER_FLAGS.DISCRETE) != 0) _parameterValue = Mathf.Round(_parameterValue);
            }
            if (!GUILayout.Button("Set initial parameter override")) return;
            try
            {
                if (sound.Event.Guid != _parameterEvent || AudioContentImport.VerifyBundle(AudioWindow.BankFolder).Value<string>("buildId") != _parameterBuild) throw new System.InvalidOperationException("Selected event or built content changed. Validate metadata again before editing parameters.");
                var value = new AudioParameterValue { Name = parameter.Name, Kind = parameter.Labels == null ? AUDIO_PARAMETER_VALUE_KIND.NUMBER : AUDIO_PARAMETER_VALUE_KIND.LABEL, Value = _parameterValue, Label = parameter.Labels == null ? null : parameter.Labels[_labelIndex] };
                Undo.RecordObject(sound, "Set initial Audio parameter");
                var values = sound.Parameters ?? System.Array.Empty<AudioParameterValue>();
                int index = System.Array.FindIndex(values, item => item.Name == parameter.Name);
                if (index < 0) { index = values.Length; System.Array.Resize(ref values, index + 1); }
                values[index] = value; sound.Parameters = values; EditorUtility.SetDirty(sound);
            }
            catch (System.Exception error) { _validation = error.Message; }
        }
        protected override void OnDisable() { AudioPreview.StopOwned(this); _controlsTheme?.Dispose(); _controlsTheme = null; base.OnDisable(); }
    }
    [CustomEditor(typeof(SoundLibrary)), CanEditMultipleObjects]
    internal sealed class SoundLibraryEditor : AudioSourceEditor { }
    [CustomEditor(typeof(DialogueLineDefinition)), CanEditMultipleObjects]
    internal sealed class DialogueLineDefinitionEditor : AudioSourceEditor { }
    [CustomEditor(typeof(AudioProjectDefinition)), CanEditMultipleObjects]
    internal sealed class AudioProjectDefinitionEditor : AudioSourceEditor { }
    [CustomEditor(typeof(AudioBankGroup)), CanEditMultipleObjects]
    internal sealed class AudioBankGroupEditor : AudioSourceEditor
    {
        private string _result = "Explicit bank preparation is required. Studio is not needed to consume verified built banks.";
        private ForgeEditorTheme _controlsTheme;
        /// <summary>Separates native metadata/sample readiness and finds referring definitions only on explicit request.</summary>
        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI(); if (targets.Length != 1) return;
            _controlsTheme = _controlsTheme ?? new ForgeEditorTheme();
            using (_controlsTheme.Scope())
            {
                var group = (AudioBankGroup)target;
                if (GUILayout.Button("Inspect current bank state")) _result = AudioService.Current?.DescribeBankGroup(group) ?? "Audio is unavailable; no bank was acquired.";
                if (GUILayout.Button("Find referring sound definitions"))
                {
                    var paths = new System.Collections.Generic.List<string>();
                    foreach (string guid in AssetDatabase.FindAssets("t:SoundDefinition"))
                    { string path = AssetDatabase.GUIDToAssetPath(guid); var sound = AssetDatabase.LoadAssetAtPath<SoundDefinition>(path); if (sound && sound.BankGroup == group) paths.Add(path); }
                    _result = paths.Count == 0 ? "No referring definitions found." : string.Join("\n", paths);
                }
                EditorGUILayout.SelectableLabel(_result, EditorStyles.wordWrappedLabel, GUILayout.MinHeight(70));
            }
        }
        protected override void OnDisable() { _controlsTheme?.Dispose(); _controlsTheme = null; base.OnDisable(); }
    }
    [CustomEditor(typeof(AudioEmitter)), CanEditMultipleObjects]
    internal sealed class AudioEmitterEditor : AudioSourceEditor
    {
        private ForgeEditorTheme _controlsTheme;
        /// <summary>Shows transient owner controls without serializing native handles or applying actions to a mixed selection.</summary>
        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();
            if (!Application.isPlaying || targets.Length != 1) return;
            var emitter = (AudioEmitter)target;
            _controlsTheme = _controlsTheme ?? new ForgeEditorTheme();
            using (_controlsTheme.Scope())
            {
                if (GUILayout.Button("Play runtime sound")) emitter.Play();
                if (GUILayout.Button("Stop owned sounds")) emitter.Stop();
                if (GUILayout.Button("Pause owned sounds")) emitter.Pause(true);
                if (GUILayout.Button("Resume owned sounds")) emitter.Pause(false);
            }
        }
        protected override void OnDisable() { _controlsTheme?.Dispose(); _controlsTheme = null; base.OnDisable(); }
    }
    [CustomEditor(typeof(AudioBootstrapBinding)), CanEditMultipleObjects]
    internal sealed class AudioBootstrapBindingEditor : AudioSourceEditor { }
    [CustomEditor(typeof(AudioPreferencesBinding)), CanEditMultipleObjects]
    internal sealed class AudioPreferencesBindingEditor : ForgeThemedEditor { }
    [CustomEditor(typeof(AudioInterfaceBinding)), CanEditMultipleObjects]
    internal sealed class AudioInterfaceBindingEditor : ForgeThemedEditor { }
    [CustomEditor(typeof(AudioAmbienceZone)), CanEditMultipleObjects]
    internal sealed class AudioAmbienceZoneEditor : ForgeThemedEditor { }
}
