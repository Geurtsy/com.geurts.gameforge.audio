// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Geurts.GameForge.God.Editor;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
namespace Geurts.GameForge.Audio.Editor
{
    /// <summary>Shared themed source editors work with Unity audio and no FMOD package.</summary>
    internal abstract class AudioCommonSourceEditor : ForgeThemedEditor
    {
        protected override IEnumerable<ForgeAuthoringObjectResult> EvaluateAuthoring() { foreach (var owner in targets) foreach (var result in AudioAuthoringRules.Evaluate(owner)) yield return result; }
        /// <summary>Retains Odin and Undo while blocking authored-source editing in Play Mode.</summary>
        public override void OnInspectorGUI()
        { using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode)) base.OnInspectorGUI(); }
    }
    [CustomEditor(typeof(AudioSoundDefinition), true), CanEditMultipleObjects]
    internal sealed class AudioSoundDefinitionEditor : AudioCommonSourceEditor { }
    [CustomEditor(typeof(AudioProjectConfiguration), true), CanEditMultipleObjects]
    internal sealed class AudioProjectConfigurationEditor : AudioCommonSourceEditor { }
    [CustomEditor(typeof(SoundLibrary)), CanEditMultipleObjects]
    internal sealed class SoundLibraryEditor : AudioCommonSourceEditor { }
    [CustomEditor(typeof(AudioBootstrapBinding)), CanEditMultipleObjects]
    internal sealed class AudioBootstrapBindingEditor : AudioCommonSourceEditor { }
    [CustomEditor(typeof(AudioPoolCompletion)), CanEditMultipleObjects]
    internal sealed class AudioPoolCompletionEditor : AudioCommonSourceEditor { }
    [CustomEditor(typeof(AudioPreferencesBinding)), CanEditMultipleObjects]
    internal sealed class AudioPreferencesBindingEditor : AudioCommonSourceEditor { }
    [CustomEditor(typeof(AudioInterfaceBinding)), CanEditMultipleObjects]
    internal sealed class AudioInterfaceBindingEditor : AudioCommonSourceEditor { }
    [CustomEditor(typeof(AudioAmbienceZone)), CanEditMultipleObjects]
    internal sealed class AudioAmbienceZoneEditor : AudioCommonSourceEditor { }
    [CustomEditor(typeof(DialogueLineDefinition)), CanEditMultipleObjects]
    internal sealed class DialogueLineDefinitionEditor : AudioCommonSourceEditor { }
    [CustomEditor(typeof(AudioEmitter)), CanEditMultipleObjects]
    internal sealed class AudioEmitterEditor : AudioCommonSourceEditor
    {
        private ForgeEditorTheme _controlsTheme;
        /// <summary>Runs explicit transient controls only in Play, without modifying sound assignments.</summary>
        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI(); if (!Application.isPlaying || targets.Length != 1) return;
            _controlsTheme = _controlsTheme ?? new ForgeEditorTheme();
            using (_controlsTheme.Scope())
            {
                var emitter = (AudioEmitter)target;
                if (GUILayout.Button("Play owned sound")) emitter.Play();
                if (GUILayout.Button("Stop owned sounds")) emitter.Stop();
                if (GUILayout.Button("Pause owned sounds")) emitter.Pause(true);
                if (GUILayout.Button("Resume owned sounds")) emitter.Pause(false);
            }
        }
        protected override void OnDisable() { _controlsTheme?.Dispose(); _controlsTheme = null; base.OnDisable(); }
    }
}
