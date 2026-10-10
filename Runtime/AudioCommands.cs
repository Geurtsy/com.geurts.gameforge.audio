// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Linq;
using Geurts.GameForge.God;
using QFSW.QC;
using UnityEngine.Scripting;

namespace Geurts.GameForge.Audio
{
    /// <summary>Ordinary QC commands; God's existing invocation gate remains the sole command authority.</summary>
    [Preserve]
    public static class AudioCommands
    {
        /// <summary>Returns readiness and bounded owned resource counts through the existing command policy.</summary>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        [Command("GeurtsGameForge.Audio.Status", "Shows Audio readiness and owned resource counts."), ForgeCommand(FORGE_AUDIENCE.DEVELOPER), Preserve]
        public static string Status() => AudioService.Current == null ? "AUDIO_UNAVAILABLE" : AudioService.Current.State + "; instances=" + AudioService.Current.ActiveCount + "; banks=" + AudioService.Current.BankCount + "; " + AudioService.Current.LastError;
        /// <summary>Lists up to 256 configured stable sound identifiers without starting playback.</summary>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        [Command("GeurtsGameForge.Audio.ListSounds", "Lists up to 256 configured sound IDs."), ForgeCommand(FORGE_AUDIENCE.DEVELOPER), Preserve]
        public static string ListSounds() => AudioService.Current?.Project?.Library == null ? "Audio is unconfigured." : string.Join("\n", AudioService.Current.Project.Library.Sounds.Take(256).Select(sound => sound ? sound.Id : "Missing sound"));
        /// <summary>Lists configured startup groups and the number of currently owned banks.</summary>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        [Command("GeurtsGameForge.Audio.ListBanks", "Lists configured groups and current owned bank count."), ForgeCommand(FORGE_AUDIENCE.DEVELOPER), Preserve]
        public static string ListBanks() => AudioService.Current?.Project == null ? "Audio is unconfigured." : AudioService.Current.DescribeBackend();
        /// <summary>Returns the bounded active-instance inventory without exposing native handles.</summary>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        [Command("GeurtsGameForge.Audio.ListActiveSounds", "Lists bounded owned sound instances."), ForgeCommand(FORGE_AUDIENCE.DEVELOPER), Preserve]
        public static string ListActiveSounds() => AudioService.Current?.DescribeActive() ?? "AUDIO_UNAVAILABLE";
        /// <summary>Reports source configuration validity without authoring assets or loading banks.</summary>
        /// <returns>An actionable invalid-input reason, or an empty string/null for supported values as defined by this owner.</returns>
        [Command("GeurtsGameForge.Audio.Validate", "Checks Audio source configuration without loading banks or changing content."), ForgeCommand(FORGE_AUDIENCE.DEVELOPER), Preserve]
        public static string Validate() => AudioService.Current?.Project == null ? "Audio is unconfigured." : AudioService.Current.Project.Validate() ?? "Source configuration valid. Native readiness is reported separately.";
        /// <summary>Validates and applies an ordinary player volume preference; persistence status remains separately observable.</summary>
        /// <param name="category">Caller-supplied FORGE_AUDIO_CATEGORY input selecting the category for this operation.</param>
        /// <param name="value">The float value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        [Command("GeurtsGameForge.Audio.SetVolume", "Applies and schedules an ordinary player volume preference from 0 to 1."), ForgeCommand(FORGE_AUDIENCE.PLAYER), Preserve]
        public static string SetVolume(FORGE_AUDIO_CATEGORY category, float value) => AudioService.Current?.Preferences.SetVolume(category, value).Status.ToString() ?? "AUDIO_UNAVAILABLE";
        /// <summary>Applies a separate player mute flag while retaining the chosen volume.</summary>
        /// <param name="category">Caller-supplied FORGE_AUDIO_CATEGORY input selecting the category for this operation.</param>
        /// <param name="muted">Caller-supplied bool input selecting the muted for this operation.</param>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        [Command("GeurtsGameForge.Audio.SetMuted", "Applies an ordinary player mute preference."), ForgeCommand(FORGE_AUDIENCE.PLAYER), Preserve]
        public static string SetMuted(FORGE_AUDIO_CATEGORY category, bool muted) => AudioService.Current?.Preferences.SetMuted(category, muted).Status.ToString() ?? "AUDIO_UNAVAILABLE";
        /// <summary>Removes Audio player overrides so current project defaults apply; source assets remain unchanged.</summary>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        [Command("GeurtsGameForge.Audio.ResetPreferences", "Removes Audio player overrides while retaining shared defaults."), ForgeCommand(FORGE_AUDIENCE.PLAYER), Preserve]
        public static string ResetPreferences() => AudioService.Current?.Preferences.ResetPreferences().Status.ToString() ?? "AUDIO_UNAVAILABLE";
    }
}
