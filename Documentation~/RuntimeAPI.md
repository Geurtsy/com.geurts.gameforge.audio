# Audio runtime API 0.9.24
All playback calls require Unity's main thread. God 0.49.0 is the sole mandatory Geurts brick. Audio starts without acquired backend resources; Running registration does not certify a configured, Ready service. Resolve optional capabilities after registry changes and never retain a stopped provider.

## Optional consumers

Use God's IForgeAudioPlayback facade for optional one-shot consumers without an Audio or FMOD assembly reference. Resolve it with BrickHost.Current.TryGet<IForgeAudioPlayback>, then call PlayOneShot(new ForgeAudioRequest("button_click", "menu_confirm")). Inspect Accepted and Status; admission is not proof of audible output. Definitions must be in the bound SoundLibrary. Identifiers are ordinal and case sensitive; new authored IDs use lower_snake_case, while existing IDs remain intact. Accepted facade one-shots stay service-owned after their originating view closes.

## Binding and preparation

AudioBootstrapBinding.Project accepts AudioProjectConfiguration; Listener accepts the selected backend's compatible Component. Unity configurations use an enabled AudioListener and AudioClips. Spatial playback requires a ready selected listener and exactly one active listener in the loaded inventory. The inventory refreshes on scene load and unload and includes inactive listeners. Readiness reflects an authored listener's current enabled state and stops when a duplicate is found. Optional native configurations and listeners remain in BackendConfigurations and BackendListeners, resolved only for the selected backend.

The binding owner must be in the loaded ordinary bootstrap returned by ForgeBootstrap.RequireOwnershipScene(). Content-scene owners reject before backend acquisition or runtime-host creation. Audio's controller and voice objects stay in that bootstrap without first-party DontDestroyOnLoad. Asset/scene identities and saves remain explicit. Unloading the bootstrap releases owned playback.

Use AudioService.Current.PrepareSoundAsync(AudioSoundDefinition, cancellation) and retain its disposable preparation interest while needed. Call TryPlay(sound, new AudioPlayRequest { Owner = owner, Attachment = owner.transform, Gain = 1, OwnerLimit = 4 }, out AudioHandle handle). Accepted voices retain their own resource interests after the caller's preparation lease closes. TryPlay never implicitly prepares missing content. Native IO may occur synchronously at explicit preparation; awaiting readiness does not promise nonblocking native IO. Cancellation releases only the caller's interest. The built-in backend follows attached voices at the maintenance cadence and skips writing an unchanged world position. It corrects the voice if its transform or parent moved.

TryStop, TryPause, TrySetVolume, numeric/exact-label TrySetParameter and IsActive validate service and slot generations. Stale handles cannot control replacement voices. TryStop(handle, true) requests immediate owned release; authored fade behavior depends on the backend. Owner/scene release, binding loss, backend replacement and shutdown release owned resources. Completion observers cannot prevent cleanup.

The service preallocates 256 managed slots; configurations can select a smaller capacity. Default definition capacity is 16; emitters default to four one-shots or one loop. Overflow rejects the newest request. Definition, emitter, request and transition gains remain separate, including valid zero gain. Collected source rules retain runtime first-failure admission contracts without repair or playback.

During silence, Audio continues ambience selection and advances the focus envelope. Maintenance scans the voice table while voices are active, including when an ambience refresh starts playback.

## Help with voice admission

Audio tracks occupied voice slots so admission and cleanup skip empty entries. It still selects the lowest available slot within the configured capacity, and a recycled slot has a new handle generation.

Assign the sound's **Concurrent Limit** to cap voices for that definition. **Managed Capacity** in the Audio configuration caps the service's managed voice slots. Custom calls to `TryPlay` also set `AudioPlayRequest.OwnerLimit` for the supplied owner. For example, set a looping sound's limit to one to keep a second request from starting another instance. Audio reports `VOICE_LIMIT_REACHED` and returns an invalid handle when any limit is reached. Wait for a voice to finish or release a handle you own before requesting another. See [the tested recipe](GameIntegration.md) for preparation, admission and cleanup.

## Backends and native API migration

New common configurations select AudioBackends.UnityId (unity_audio). Source selection is explicit outside Play, validates before saving and retains alternative assignments. SwitchBackend(id) is runtime-only: source rejection retains existing playback; accepted replacement stops owned resources before initializing one candidate. Native initialization failure reports failure without silent fallback. Saved asset selection is unchanged.

Unity uses owned AudioSources/AudioClips and optional AudioMixer routing. It multiplies master/category/local gains and clamps final source volume to one. Category gain changes refresh voices in that category. Master gain refreshes all owned voices. It never changes global AudioListener volume/pause or exposed mixer parameters. Native local/global parameters and snapshots reject explicitly. Stop has no authored FMOD fade. Clip Inspector audition is available in Edit Mode; runtime playback requires Play.

FMOD-specific SoundDefinition, AudioProjectDefinition, AudioBankGroup, AudioBankLease and native bank extension methods live in the optional Geurts.GameForge.Audio.FMOD assembly under Integrations~/FMOD. They require the separately licensed supported vendor and built banks. Existing native script GUIDs/types remain assignable to common base classes. Direct native consumers must reference the optional assembly; core consumers do not need it. Event GUIDs, built spatial/loop metadata and exact parameters govern admission. Unknown, duplicate, automatic, read-only, global, nonfinite, fractional discrete, out-of-range and wrong-label local parameters reject before playback; global setters are separate explicit APIs. Releasing banks invalidates metadata caches.

The audited FMOD Unity 2.03.14 RuntimeManager internally uses DontDestroyOnLoad without a supported disabling setting found in installed source. This remains a vendor lifetime compatibility gap. First-party bootstrap ownership does not certify vendor compliance. Other vendor versions, listening and physical devices remain unverified.

## Controllers and no-code adapters

Music.PlayCue and Ambience.Play prepare incoming content before replacing a cue, retain at most two active/fading layers and do not restart an identical active cue. New requests replace pending requests. Wrapper transitions are 1.5 seconds for Music and one second for Ambience. Authored native transitions/intensity require a supporting backend.

AudioAmbienceZone counts designated-listener colliders, selects highest priority then ordinal ZoneId and falls back to Project.DefaultAmbience. It does not select arbitrary cameras. Startup discovery restores registrations with reload disabled; subsequent work uses registrations and bounded maintenance. Empty zones with a settled count skip the Unity enablement check. Enter, exit and maintenance still update tracked contacts.

DialogueLineDefinition.CreateRequest supplies channel, subtitle key and Queue/Reject/Interrupt policy. Dialogue.Enqueue retains order while preparing content. A binding supports 16 channel identities, one playing line and eight queued/preparing lines per channel. Full capacity rejects the newest request. CancelOwner releases owned queued/preparing/active lines. Started/Completed expose subtitle keys without implementing conversations or rendering. Authored ducking snapshots require a supporting native backend; Unity does not acquire an unsupported snapshot.

AudioInterfaceBinding supplies Click, Confirm, Back and optional Hover. Hover starts disabled; only enabled hover requires a cue. Each cue is throttled to 50 ms per binding. Accepted one-shots survive view closure. AudioEmitter supplies playback events and transient runtime controls. AudioPoolCompletion uses God's optional pool contract with a current exact lease and assigned prepared sound; only natural completion returns a configured object. Pause, waiting, failure and requested stop do not imply natural completion. Loops need explicit return/lifetime policy.

## Mixing, pause and persistence

During each built-in spatial maintenance pass, eligible Unity voices share the current listener check. A completion callback invalidates that check before later voices are processed. Persistent voices skip owner-liveness checks during maintenance. Nonpersistent voices release when their owner is destroyed, a Behaviour owner is no longer active and enabled, or a GameObject owner becomes inactive in the hierarchy.

Master defaults to 0.8, all five content categories to one and mute false. IForgeAudioPreferences accepts finite normalized values from zero to one. Mute retains volume. Changes apply immediately; saves coalesce for 500 ms. SaveState and SaveStateChanged distinguish Pending, Saved and Failed. Save failure retains the in-memory mix without retrying every frame; Flush explicitly retries.

Project defaults occupy Audio's audioDefaults object in its God project record. The Defaults workflow saves in Edit Mode using an expected snapshot, preserving foreign keys and enabled state. Configuration changes retain unsaved drafts; Reload discards them explicitly. Stale/malformed records are reported without replacement. Export defaults through God's normal settings build workflow and restart Audio to load changed defaults.

Standalone overrides occupy audioPlayerOverrides under Application.persistentDataPath/GeurtsGameForge, including Editor Play. Reset removes only owned keys. AudioPreferencesBinding connects typed UnityEvents without requiring a UI package; use silent setters where available. Hydration guards synchronous callback loops, and AvailabilityChanged can disable unavailable controls. The binding follows God 0.49.0 registry notifications after startup or shutdown, and follows provider changes inside the current registry. Disable the component to release both subscriptions.

AcquirePause returns an owned disposable lease; its default pauses Sound Effects, Ambience and Dialogue while Music and Interface continue. Dispose only your lease to resume its interest. Time scale does not pause audio. Focus changes affect owned envelopes while retaining category preferences. UNITY_SERVER suppresses backend initialization before binding.

For optional Scene Loading cooperation, explicitly prepare destination content, retain its interest while needed and cancel it with the operation. Scene unload releases nonpersistent voices; service-owned controller work stays in the bootstrap. Core Audio has no mandatory Scene Loading, UI, Settings, Diagnostics, Save or Object Pooling assembly reference.

## Optional Settings

Audio publishes immutable float descriptors geurts.audio.masterVolume, geurts.audio.musicVolume, geurts.audio.soundEffectsVolume, geurts.audio.ambienceVolume, geurts.audio.interfaceVolume and geurts.audio.dialogueVolume. Each ranges from zero to one, uses the authored default and applies after explicit Apply. Settings owns pending/committed/persisted proposals. Adapters read/apply/restore the selected backend's actual owned category control, checking cancellation, readiness and readback. FMOD reads VCA base gain excluding downstream snapshot modulation; Unity reads its owned mix control.

Construction, registration, Stage, preset selection and hydration do not write mixer state. Readiness refreshes the one provider registration so Settings can apply saved values at its initialization boundary. Registration releases before backend shutdown. While Settings owns the registry, legacy standalone SetVolume/SetMuted/Reset/Flush reject and files remain intact. Arrival/withdrawal preserves the current mix; withdrawal hydrates compatibility values without effects/files. Avoid competing writers. No device-switch, speaker-layout or DSP-reinitialization capability is implied.

## Editor and diagnostics

Setup, Defaults and Runtime use God's canonical theme and independent read-only caches. Closed headers and inactive tabs expose highest severity with a distinct icon. Common source checks remain separate from native readiness, wiring and listening. Relevant Undo/selection/project/object/reload/context changes invalidate owned evidence. Close/reload/quit release caches and optional panel resources; late creation cannot reacquire them. God's independent hidden view retains package-action suppression after reconstruction, while standalone Audio preserves explicit import/install actions.

Definitions, libraries, configurations and bindings are disabled for source editing during Play. Runtime emitter/mix operations are transient except explicit preference persistence. Native metadata/audition belongs to the optional integration; its preview is independent, bounded and released on closure and affected project/Play transitions.

Quantum Console offers GeurtsGameForge.Audio.Status, ListSounds, ListBanks, ListActiveSounds and Validate as Developer commands; SetVolume, SetMuted and ResetPreferences as Player commands. Existing God/Diagnostics invocation policy applies, with no alternate evaluator or development network port.

See [current implementation status](ImplementationStatus.md), [authoring evidence](AuthoringValidation.md), [repeatable validation](../Tools~/Validation/README.md) and [historical 0.3 API](History/RuntimeAPI-0.3.0.md).

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.audio",
  "packageVersion": "0.9.24",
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
