// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Geurts.GameForge.Audio
{
    /// <summary>Reusable dialogue presentation data, independent of conversation logic and subtitle rendering.</summary>
    [CreateAssetMenu(menuName = "Geurts Game Forge/Audio/Dialogue Line", fileName = "DATA_Audio_DialogueLine")]
    public sealed class DialogueLineDefinition : ScriptableObject
    {
        [ForgeSection("Line"), BoxGroup("Line/Values"), Required] public AudioSoundDefinition Sound;
        [ForgeSection("Line"), BoxGroup("Line/Values"), Tooltip("Passed to presentation callbacks; Audio does not render subtitles.")] public string SubtitleKey;
        [ForgeSection("Channel"), BoxGroup("Channel/Values"), Required] public string Channel = "Default";
        [ForgeSection("Channel"), BoxGroup("Channel/Values")] public AUDIO_DIALOGUE_POLICY Policy = AUDIO_DIALOGUE_POLICY.QUEUE;
        /// <summary>Validates authored dialogue identity without starting playback or conversation logic.</summary>
        /// <returns>An actionable invalid-input reason, or an empty string/null for supported values as defined by this owner.</returns>
        public string Validate() => AudioSourceRules.First(AudioSourceRules.Dialogue(this));
        /// <summary>Creates an independent request with an explicit owner and optional spatial attachment.</summary>
        /// <param name="owner">Caller-supplied Object input selecting the owner for this operation.</param>
        /// <param name="attachment">Caller-supplied Transform input selecting the attachment for this operation.</param>
        /// <returns>The DialogueLine result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public DialogueLine CreateRequest(Object owner, Transform attachment = null)
        { return new DialogueLine { Sound = Sound, SubtitleKey = SubtitleKey, Channel = Channel, Policy = Policy, Owner = owner, Attachment = attachment }; }
    }
}
