// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using UnityEngine;
namespace Geurts.GameForge.Audio
{
    /// <summary>Bridges Unity frame and focus callbacks to the Audio service owned by this runtime host.</summary>
    [AddComponentMenu("")]
    internal sealed class AudioDriver : MonoBehaviour
    {
        internal AudioService Service;
        /// <summary>Advances frame-driven fades and scheduled voice maintenance using the service's Unity time sources.</summary>
        private void Update() => Service?.Tick();
        /// <summary>Passes application focus changes to the service's playback envelope.</summary>
        /// <param name="focused">Whether Unity currently has application focus.</param>
        private void OnApplicationFocus(bool focused) => Service?.Focus(focused);
    }
}
