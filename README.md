# Geurts Game Forge Audio

## Editor performance

Refresh workflow tab summaries after actual navigation or finding changes instead of rebuilding them on each live-status poll. Live status, validation after edits and explicit action checks remain available. Consumer adoption requires a separate explicit Git package update.

See [release capabilities and supported AI usage](Documentation~/AIUsability.md) for operation inputs and [this release validation](Documentation~/AIUsabilityValidation.json) for tested scope. The [0.9.10 evidence](Documentation~/History/AIUsabilityValidation-0.9.10.json) retains the earlier admission and sound-validation measurements.

This release requires **God 0.49.0**. Optional peer integrations retain their existing boundaries.

The Audio panel reserves a readable form row when space is limited; its separate actions and results scroll within their remaining area.

**Version:** 0.9.21 · **Unity minimum:** 6000.6.3f1 · **Package:** `com.geurts.gameforge.audio`

One Audio brick owns playback handles, lifetimes, reusable sound identities, music/ambience transitions, dialogue queues, six category controls and setup. New configurations use Unity AudioClips with no FMOD installation. God is the sole mandatory Geurts brick; licensed Odin Inspector and Quantum Console remain required external tools. Settings, UI, Object Pooling and Scene Loading are optional peers using God contracts.

Install the published immutable Git release through God. Source checkouts are separate authoring repositories, never embedded consumer packages. Consumer updates remain explicit.

## Audio workspace

**Setup**, **Defaults** and **Runtime** separate the existing workflows. Tabs and boxed collapsible sections show cached source findings and their highest severity with distinct icons before opening; unavailable and not-checked scopes remain explicit. Unity/FMOD setup stays separate and inspecting a section never selects a backend. Save/reload defaults remain reachable when their fields are collapsed; the action result and God navigation stay outside owner scrolling. Changing configuration retains the unsaved volume-default draft; Reload explicitly discards it, while Save rejects stale shared defaults. Green accents reuse God's theme. Disabled setup explains Play Mode, import/compilation or package-operation blockers.

Shared read-only rules preserve existing runtime first-failure and normalization contracts. Common sound/project rules do not certify selected-backend preparation, parameter metadata, event wiring or physical listening. Scene binding uses the actual loaded ordinary bootstrap; a content-scene owner is rejected before creating a backend or runtime host. Existing bindings/scenes are retained, and any intended move remains explicit with Undo. See [the scoped authoring validation](Documentation~/AuthoringValidation.md) for exact evidence and remaining rendered/physical acceptance.

## Help for the first Unity sound

1. Open **Tools > Geurts Game Forge > Audio**, then **Setup**. Create a Unity configuration at a project-owned Audio asset path; it includes an empty library. New filename suggestions use `DATA_Audio_UnityConfiguration`, `DATA_Audio_SoundLibrary` and `DATA_Audio_UnitySound`; existing asset identities are preserved.
2. Select an imported AudioClip and choose **Create Unity sound from selected clip**. Set a unique lower_snake_case ID, content category and 2D/3D one-shot/loop mode. Add the definition to the configuration's library. Set Unity spatial distances and optional mixer output explicitly.
3. Keep the bootstrap scene loaded. Select its owner, configuration and enabled Unity AudioListener, then **Validate selected configuration** and **Bind selected bootstrap object**. Binding supports Undo and leaves the scene unsaved. Save your intended assets and scene explicitly.
4. Start Audio through God. Brick registration does not start playback; the binding prepares the selected backend. Use AudioEmitter, shared God one-shot requests or the owned controllers. No first-party Audio object uses DontDestroyOnLoad.

`AudioSoundDefinition` is the shared definition and `AudioProjectConfiguration` is the shared configuration. `Clip` and optional `BackendAssignments` are separate content, never conversions. The bootstrap binding retains `Listener` and optional `BackendListeners`; switching resolves only an explicitly assigned compatible listener.

```csharp
using Geurts.GameForge.Audio;
using Geurts.GameForge.God;

// Optional consumer: no Audio or FMOD assembly dependency is needed for this facade.
if (BrickHost.Current != null && BrickHost.Current.TryGet<IForgeAudioPlayback>(out var audio))
    audio.PlayOneShot(new ForgeAudioRequest("button_click"));

// Audio owner: definition is AudioSoundDefinition; owner is your existing scene object.
var service = AudioService.Current;
if (service != null)
    service.TryPlay(definition, new AudioPlayRequest { Owner = owner }, out var handle);
```

Prepare optional content with `using (await service.PrepareSoundAsync(definition, cancellation))`. Accepted voices retain their own resource interest. Service-generation and slot-generation handles cannot control replacement voices. Owner release, scene unload, binding loss, backend replacement and God shutdown release only owned work. Persistent controller playback stays under the bootstrap scene, so unloading that scene stops it.

## Optional FMOD

FMOD-specific source, references, banks, event metadata, native preview and Studio authoring tools live in the Audio-maintained package `com.geurts.gameforge.audio.fmod` **0.2.2**, at `Integrations~/FMOD` in this repository. It is an optional integration, with no IBrick or top-level God catalogue entry.

Import your separately licensed **FMOD for Unity 2.03.14** explicitly using Audio's package-import action or the vendor-supported import workflow. This project neither downloads nor redistributes the licensed vendor. Then choose **Install optional FMOD integration** in Audio; it submits an exact Git installation to God's existing queue. Installation does not select FMOD or rewrite assets. Source and native checks use FMOD 2.03.14; other versions are not certified. See [FMOD 2.03 integration guide](https://fmod.com/docs/2.03/unity/user-guide.html).

The integration panel inside Audio retains Studio recipe preparation, explicit Apply/Build/Verify, bank-only source configuration, metadata inspection, limited native Editor audition, exports and optional native FMOD pooling setup. These operations retain authored asset GUIDs and refuse conflicting or dirty tool-owned content. No licensed recordings are shipped.

For a new common configuration, put a native `AudioProjectDefinition` in `BackendConfigurations`; it owns explicit bank groups and six distinct Audio-owned VCAs. Put a native `SoundDefinition` in each common sound's `BackendAssignments`, with matching category and playback mode. These native assignment assets retain their own event GUID, bank group and native parameter defaults. Choose FMOD explicitly and assign a StudioListener. Validate before selecting; native readiness still requires Play Mode and built banks.

## Existing FMOD projects and API migration

Audio 0.5.0 was FMOD-specific. Update God to 0.35.0 first. With the existing vendor installed, use God's reusable `PackageOperations.BeginTogether` from an explicit Editor automation to install Audio 0.9.0 and compatible Audio FMOD 0.2.2 at their verified immutable Git commits in one transaction. This avoids an intermediate package graph with missing FMOD asset types. Do not install the optional package beside Audio 0.5.0: the legacy classes would collide. Do not remove vendor or assignment assets as part of the update. A consumer update must be authorized separately.

Legacy `SoundDefinition`, `AudioProjectDefinition`, bank group and `ObjectPoolFmodCompletion` script GUIDs and fully qualified types are retained in the optional assembly. Shared serialized field names now live in base classes, and bootstrap `Project`/`Listener` fields accept those existing objects. A legacy FMOD configuration with no new selection field continues selecting FMOD; vendor presence never changes a new Unity configuration. No asset rewrite is required. Missing integration yields actionable setup failure, never automatic Unity fallback. Preserve existing assets until the integration is installed; Unity retains missing script references for recovery.

This pre-1.0 release changes C# field/property types in libraries, emitters, dialogue and controllers to `AudioSoundDefinition` / `AudioProjectConfiguration` / `Component`. Existing FMOD objects remain assignable; code requiring a concrete native return type must cast explicitly. Native bank methods are extension methods supplied by the integration. Editor native setup is now `FmodAudioSetup`; shared setup is `AudioSetup`. Code with assembly definitions that directly uses native Audio types must add `Geurts.GameForge.Audio.FMOD` (and its Editor assembly where applicable). Settings' production neutral contract is unchanged; its native test harness was updated deliberately.

The former `com.geurts.gameforge.objectpooling.fmod` package was retired by Audio 0.5.0. Keep it removed. Its original completion component GUID is still retained inside the Audio FMOD package. Audio's common `AudioPoolCompletion` provides selected-backend cooperation through God for Object Pooling 0.4.0 or newer. It requires an active exact pool lease, prepared content and an explicitly assigned sound; pause, waiting, failure and requested stop never count as natural completion. Add components with Undo inside Audio setup; save prefabs explicitly.

Backend selection is an explicit configuration edit outside Play, validated before saving. A runtime `SwitchBackend(id)` validates first, leaves the old playback intact on source rejection, then stops all old owned voices/resources before preparing the new backend. It does not persist or mutate the asset selection. Initialization failure stops playback and reports failure; it never runs both backends or falls back silently. Assignment assets and alternative listener references remain intact.

## Shared behavior and limits

Both backends implement one-shots, spatial positioning/attachments, controlled loops, owned pause, local gain, per-definition/owner/capacity limits, natural completion, scene cleanup and master/category volume controls. For configuration and recovery, see [voice admission Help](Documentation~/RuntimeAPI.md#help-with-voice-admission). Settings owns transactional Apply/Cancel and persistence when installed; Audio adapters read and restore the selected backend's actual owned controls. Standalone preferences retain separate mute and volume, debounce saving and preserve foreign God settings fields.

Unity controls its owned AudioSources and multiplies master/category/local gains. It never changes global AudioListener volume/pause or exposed mixer parameters. Unity clips have no FMOD events, banks, authored labels, global parameters or snapshots: these requests reject explicitly. Unity's final AudioSource gain clamps to one; Stop has no authored FMOD fade. Clip Inspector audition is supported outside Play; owned runtime audition requires Play.

FMOD validates built event 2D/3D and one-shot/loop metadata, exact parameters, banks and snapshots. Category control reads native VCA base gains, excluding downstream snapshot modulation; shutdown restores original owned gains. The vendor 2.03.14 RuntimeManager internally uses DontDestroyOnLoad without a supported disabling option in the installed source. This is a vendor compatibility limitation; Audio does not patch or own that vendor system, and all first-party Audio runtime objects stay in the bootstrap scene.

See [repeatable validation](Tools~/Validation/README.md), [current runtime API](Documentation~/RuntimeAPI.md), [historical authoring evidence](Documentation~/AuthoringValidation.md) and [historical 0.6 evidence](Documentation~/Validation.md). Automated compilation/operation results do not certify listening, visual interaction or physical devices.

## Panel layout correction (0.9.0)

The header keeps its natural height; the longer integration introduction scrolls with Setup. Tabs reserve an icon gutter. Information and action-result callouts use native wrapped HelpBox text beside the severity icon. An independently scrolling action area is bounded to 35% of the panel height, keeping the form reachable with the existing optional FMOD actions. Actions remain outside authoring foldouts and the form scroll. No backend selection, authored content, vendor source or live consumer changes are made.

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.audio",
  "packageVersion": "0.9.21",
  "dependencies": {
    "com.unity.nuget.newtonsoft-json": "3.2.2",
    "com.geurts.gameforge.god": "0.49.0",
    "com.unity.modules.uielements": "1.0.0",
    "com.unity.modules.physics": "1.0.0",
    "com.unity.modules.audio": "1.0.0"
  }
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->

Use [practical game integration](Documentation~/GameIntegration.md) for setup, use, failure handling and cleanup.

[Steam preparation and validation](Documentation~/SteamReadiness.md) records current source-bound checks and the remaining game/account boundary.
