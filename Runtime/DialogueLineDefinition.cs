// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Geurts.GameForge.Audio
{
    /// <summary>Reusable dialogue presentation data, independent of conversation logic and subtitle rendering.</summary>
    [CreateAssetMenu(menuName = "Geurts Game Forge/Audio/Dialogue Line")]
    public sealed class DialogueLineDefinition : ScriptableObject
    {
        [BoxGroup("Line"), Required] public AudioSoundDefinition Sound;
        [BoxGroup("Line"), Tooltip("Passed to presentation callbacks; Audio does not render subtitles.")] public string SubtitleKey;
        [BoxGroup("Channel"), Required] public string Channel = "Default";
        [BoxGroup("Channel")] public AUDIO_DIALOGUE_POLICY Policy = AUDIO_DIALOGUE_POLICY.QUEUE;
        /// <summary>Validates authored dialogue identity without starting playback or conversation logic.</summary>
        public string Validate()
        {
            if (!Sound || Sound.Validate() != null || Sound.Loop || Sound.Category != FORGE_AUDIO_CATEGORY.DIALOGUE) return "Select a valid Dialogue one-shot.";
            if (string.IsNullOrWhiteSpace(Channel) || Channel.Length > 64 || !System.Enum.IsDefined(typeof(AUDIO_DIALOGUE_POLICY), Policy)) return "Choose a channel of 1 to 64 characters and a valid admission policy.";
            return null;
        }
        /// <summary>Creates an independent request with an explicit owner and optional spatial attachment.</summary>
        public DialogueLine CreateRequest(Object owner, Transform attachment = null)
        { return new DialogueLine { Sound = Sound, SubtitleKey = SubtitleKey, Channel = Channel, Policy = Policy, Owner = owner, Attachment = attachment }; }
    }
}
