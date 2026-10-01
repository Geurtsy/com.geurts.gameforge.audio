// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using UnityEngine;
namespace Geurts.GameForge.Audio
{
    [AddComponentMenu("")]
    internal sealed class AudioDriver : MonoBehaviour
    {
        internal AudioService Service;
        private void Update() => Service?.Tick();
        private void OnApplicationFocus(bool focused) => Service?.Focus(focused);
    }
}
