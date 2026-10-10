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
        protected override string Help => target is AudioBootstrapBinding ?
            "Purpose: bind one Audio project and listener to the retained bootstrap scene.\n\nPrerequisites and no-code setup: enable God and Audio, complete Build Forge setup, create a Unity Audio configuration in the Audio window, then select a bootstrap object, configuration and listener and choose Bind Selected. FMOD is optional and has separate vendor prerequisites.\n\nSettings and example: Project selects the sound library/backend; Listener selects its active listener, while Backend Listeners retain compatible authored alternatives. A Unity configuration and AudioListener can play a sound definition from a scene Audio binding without user-written code. Save your scene explicitly.\n\nProblems: missing projects, duplicate listeners, unsupported backends and content-scene ownership are shown in the shared authoring findings. Resolve them in Edit Mode before binding.\n\nExtensions: AudioSetup.BindSelected uses the same validation and Undo path as the window; runtime callers use the registered Audio service and stable sound IDs." :
            "Purpose: author Audio definitions and scene bindings through the shared Audio service.\n\nPrerequisites and setup: enable God and Audio, create a configuration/library in the Audio window, and bind its project/listener to SCN_BigBang. Select this asset or component and edit the labelled fields; changes use normal Unity/Odin serialization and Undo.\n\nSettings and example: use stable lower_snake_case sound IDs, an authored clip and a library entry; select that sound in an Audio binding for a normal no-code playback workflow. Pooling, Settings and FMOD cooperation remain optional.\n\nProblems: use the findings above to resolve missing references, duplicate IDs, backend compatibility and ownership before playback; source editing is blocked in Play Mode.\n\nExtensions: use AudioSetup for the same explicit authoring path, or the God-registered Audio service for custom playback. Current examples and backend limits are in Documentation~/AIUsability.md.";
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
