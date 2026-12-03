# Practical game integration

Select the latest compatible released package and its exact immutable Git source from the [current Commandments catalogue](https://github.com/Geurtsy/GeurtsGameForge_Commandments/blob/main/GeurtsTechniques/GeurtsBrickCatalogue.json). Install through God or Unity Package Manager, then verify resolved package versions and compilation. Catalogue refresh alone does not install packages. Dependency versions below are minimum requirements, not current installation recommendations.

## Author a sound and own playback

1. Use the Audio window and its validation to author Unity AudioProjectConfiguration, SoundLibrary and a lower_snake_case AudioSoundDefinition with a Unity clip. Put game audio in existing folder-template locations; do not copy package sources into game Assets. FMOD remains an explicitly selected optional backend.
2. Assign AudioBootstrapBinding.Project and a compatible AudioListener in the retained bootstrap. Keep gameplay emitters in their gameplay scene. Resolve AudioService.Current on the Unity thread and wait for READY; Running registration alone is insufficient. Follow [runtime API](RuntimeAPI.md) for optional God-only one-shots and preparation ownership.
3. For normal no-code use, configure AudioEmitter or the supplied controller and its authored sound. For a custom gameplay lifecycle, await GameSoundVoice.PlayAsync(service, sound, this, cancellation) and retain the returned voice. Never discard an async failure; put its explanation in the caller's readable status.
4. Dispose that voice at the owner's disable/unload boundary. Cancel pending preparation as well, await its completion, then release the completed voice if the owner has already stopped. The temporary preparation lease closes after playback admission; the accepted voice retains its own resource interest. Do not create another service or replace a voice handle during teardown.

Expected result: one owned live voice after preparation; cleanup stops exactly that voice. Missing binding, invalid content, unprepared resources and capacity rejection must remain actionable. A stale handle cannot stop a later voice. The Play test exercises actual built-in Unity playback and pre-cancelled preparation without an FMOD dependency; it does not certify listening, a sound device or native FMOD. For pooling completion use AudioPoolCompletion with the current Pooling guide.

## Checked source and fixture

This standalone example is outside normal package import. For a deliberate custom extension, adapt the source into the game's existing Scripts location, with the owning package assembly reference. For Editor-only workflows use its Editor subfolder. Create only missing folder-template paths; reuse existing ones and keep foreseeable absolute/generated paths below 260 characters. No example installs optional peers, rewrites scenes or invents game policy. Test source belongs only in a disposable test assembly, never in shipped game code.

<!-- GEURTS-EXAMPLE: Tools~/Examples/GameIntegrationRecipe.cs -->
```csharp
// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.Audio;
using UnityEngine;
namespace Geurts.GameForge.Examples
{
    /// <summary>Owns one prepared voice without owning or replacing the bootstrap Audio service.</summary>
    public sealed class GameSoundVoice : IDisposable
    {
        private AudioService _service;
        /// <summary>The immutable voice identity; do not substitute a newer voice's handle during cleanup.</summary>
        public AudioHandle Handle { get; }
        /// <summary>Retains the service and the exact voice handle released on disposal.</summary>
        /// <param name="service">The owning Audio service.</param>
        /// <param name="handle">The active voice admitted by that service.</param>
        private GameSoundVoice(AudioService service, AudioHandle handle) { this._service = service; Handle = handle; }
        /// <summary>Prepares on the Unity thread, plays once and releases temporary preparation ownership.</summary>
        /// <param name="service">Ready AudioService.Current, bound to the authored bootstrap.</param>
        /// <param name="sound">Validated sound from that service's library.</param>
        /// <param name="owner">Game object or component responsible for this voice.</param>
        /// <param name="cancellation">Cancels preparation before voice ownership is handed to the caller.</param>
        /// <returns>A voice to retain and dispose at the caller's lifecycle boundary.</returns>
        public static async Task<GameSoundVoice> PlayAsync(AudioService service, AudioSoundDefinition sound,
            UnityEngine.Object owner, CancellationToken cancellation = default)
        {
            if (service == null) throw new InvalidOperationException("Enable and bind Audio before playback.");
            if (!sound || !owner) throw new ArgumentException("Assign an authored sound and a live owner.");
            cancellation.ThrowIfCancellationRequested();
            using (await service.PrepareSoundAsync(sound, cancellation))
            {
                cancellation.ThrowIfCancellationRequested();
                var result = service.TryPlay(sound, new AudioPlayRequest { Owner = owner }, out var handle);
                if (!result.Accepted) throw new InvalidOperationException(result.Explanation);
                return new GameSoundVoice(service, handle);
            }
        }
        /// <summary>Stops exactly this voice once; completion or service shutdown makes the stale stop harmless.</summary>
        public void Dispose() { var owned = _service; _service = null; owned?.TryStop(Handle, true); }
    }
}
```

### Reproduce the recipe test (maintainers)

Complete the [account-free Steamworks.NET prerequisite](https://github.com/Geurtsy/GeurtsGameForge_Commandments/blob/main/GeurtsTechniques/GeurtsSteamIntegrationTechnique.md#package-prerequisite-and-installation) as part of fixture project setup; native Steam remains off.

Use a disposable Unity 6000.6.10f1 project with God, this package's exact catalogue Git pin, licensed Odin Inspector/Quantum Console and Test Framework 1.8.0. Add `com.geurts.gameforge.audio` to the disposable manifest's `testables`. In an existing test folder under `Assets/_Project/Scripts/Testing/EditMode/`, import exactly [the recipe source](../Tools~/Examples/GameIntegrationRecipe.cs) and [its test](../Tools~/Examples/GameIntegrationRecipeTests.cs); create `Recipe.asmref` containing `{"reference":"Geurts.GameForge.Audio.Editor.Tests"}`. This targets the owner's Editor test assembly, with its actual references and player exclusion. Never overwrite existing scripts or import into a shipped assembly.

Run the installed `Unity.exe` with `-batchmode -nographics -disable-audio -projectPath <ShortFixtureRoot> -runTests -testPlatform EditMode -testFilter Geurts.GameForge.Examples.Tests.AudioIntegrationRecipeTests.BuiltInVoiceOwnsOnlyItsHandle -testResults <ShortFixtureRoot>/recipe-results.xml -logFile <ShortFixtureRoot>/recipe.log`. Omit `-quit`; require completed exit code 0 and the named non-skipped passing XML case. This recipe needs no separately authored scenes or project marker. Keep logs/temporary storage under the task's short root. Release Git pins, test results and limits are in [AIUsabilityValidation.json](AIUsabilityValidation.json).


<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.audio",
  "packageVersion": "0.9.13",
  "dependencies": {
    "com.unity.nuget.newtonsoft-json": "3.2.2",
    "com.geurts.gameforge.god": "0.38.3",
    "com.unity.modules.uielements": "1.0.0",
    "com.unity.modules.physics": "1.0.0",
    "com.unity.modules.audio": "1.0.0"
  }
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
