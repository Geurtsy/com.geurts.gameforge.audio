# Audio runtime API 0.3.0

All calls run on Unity's main thread. God is the only mandatory Geurts brick. Resolve optional contracts again when the registry/capability changes; do not keep a stopped provider as if it were available. The service's state is independent of God's Running registration state.

## Optional consumers

```csharp
using Geurts.GameForge.God;

if (BrickHost.Current != null &&
    BrickHost.Current.TryGet<IForgeAudioPlayback>(out var audio))
{
    ForgeAudioResult result = audio.PlayOneShot(
        new ForgeAudioRequest("Interface.Confirm", "menu-confirm"));
    // Inspect result.Accepted / Status. Acceptance is not proof of audible output.
}
```

Identifiers are ordinal and case sensitive. The shared facade accepts one-shots only. Accepted shared one-shots remain owned by Audio after a view closes. The same definition must be in the bound SoundLibrary. FMOD event GUIDs, rather than guessed paths, determine native identity.

## Explicit banks and handles

```csharp
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.Audio;
using Geurts.GameForge.God;
using UnityEngine;

public static class PreparedAudioExample
{
    public static async Task<ForgeAudioResult> Play(
        SoundDefinition sound, GameObject owner, CancellationToken cancellation)
    {
        AudioService audio = AudioService.Current;
        if (audio == null) return new ForgeAudioResult(FORGE_AUDIO_STATUS.AUDIO_UNAVAILABLE);
        using (AudioBankLease prepared = await audio.AcquireBankGroupAsync(sound.BankGroup, cancellation))
        {
            return audio.TryPlay(sound, new AudioPlayRequest {
                Owner = owner, Attachment = owner.transform,
                HasPosition = true, Position = owner.transform.position,
                Gain = 1, OwnerLimit = sound.Loop ? 1 : 4
            }, out AudioHandle handle);
        }
    }
}
```

The native instance retains its own bank interest after the preparation lease is released. Metadata IO occurs synchronously at the explicit preparation boundary; the asynchronous method waits for sample readiness and does not promise nonblocking native IO. Cancellation releases only the caller's interest. `TryPlay` never implicitly loads banks.

Keep the returned handle when subsequent control is required. `TryStop(handle)` allows authored fadeout; `TryStop(handle, true)` releases immediately. `TryPause`, `TrySetVolume`, numeric/exact-label `TrySetParameter` and `IsActive` validate the service and slot generation. Old handles cannot control a reused slot. Completion is normally observed on the 50 ms maintenance interval plus frame scheduling; immediate owner/service cleanup completes synchronously. Callback failures are isolated from cleanup.

The 256 preallocated managed slots include loops, fading transitions, one-shots and snapshots. Default per-definition capacity is 16; emitters allow four one-shots or one loop. Overflow rejects the newest request. Definition gain, emitter multiplier, request multiplier and transition envelope remain separate. Zero is a real value.

Local parameter metadata is cached for a loaded-bank lifetime. Unknown, duplicate, automatic, read-only, global, non-finite, fractional discrete, out-of-range and wrong-label local parameters reject before playback. Global numeric/label setters are separate explicit APIs. Releasing banks invalidates metadata caches.

## Category behavior

`Music.PlayCue(sound)` and `Ambience.Play(sound)` prepare incoming banks before replacing the current cue. They use at most two active/fading layers. New requests replace pending requests; the same active cue does not restart. Music fades over 1.5 seconds, ambience over one second. `Music.PlayCue(sound, authoredTransition: true)` delegates transitions to FMOD instead of adding wrapper fades. `SetIntensity` changes an actual named local parameter.

`AudioAmbienceZone` counts designated-listener colliders, selects highest priority, then ordinal ZoneId, and falls back to Project.DefaultAmbience. It does not select arbitrary cameras. One startup discovery restores registries for reload-disabled operation; normal changes use registrations and bounded maintenance.

`DialogueLineDefinition.CreateRequest(owner, attachment)` produces a request with channel, subtitle key and Queue/Reject/Interrupt policy. `Dialogue.Enqueue` preserves submission order while preparing banks. The controller supports at most 16 channel identities per service binding, one playing line and eight queued/preparing lines per channel. Full capacity rejects the newest request, including an interrupt when no preparation slot is free. `CancelOwner` cancels owned queued/preparing/active lines. Started/Completed callbacks carry subtitle keys; Audio implements no conversation logic or subtitle renderer.

Generated content includes an authored `GeurtsDialogueDuck` snapshot: Music -6 dB, Ambience -3 dB, 100 ms attack and 350 ms release. Dialogue takes reference-counted interests; the last speaker releases ducking. Player preference values remain independent. Put the snapshot bank in a prepared group; generated Core does so. `AcquireSnapshot` also supports explicitly authored two-dimensional controlled snapshots.

`AudioInterfaceBinding` exposes Click, Confirm, Back and optional Hover. Hover is disabled initially. Each cue is throttled to 50 ms per binding. Accepted interface one-shots survive view closure.

## Mixing and persistence

Master starts at 0.8; all five content categories start at 1; mute starts false. `IForgeAudioPreferences` accepts finite normalized values from zero to one. Mute retains the chosen volume. Changes apply immediately; saves coalesce for 500 ms. `SaveState` and `SaveStateChanged` distinguish Pending, Saved and Failed. A failed save does not undo the in-memory mix or cause automatic retry every frame; `Flush` explicitly retries.

Shared defaults live in the Audio God record's `audioDefaults` object. The Audio window edits them only in Edit Mode; export them through God's ordinary settings build mechanism. Player values live in `audioPlayerOverrides` under `Application.persistentDataPath/GeurtsGameForge`, including Editor Play. Example category content is `"MUSIC": { "volume": 0.7, "muted": false }`. Unknown JSON fields and the current enabled flag are retained. Malformed records are reported, never silently replaced. Reset removes only owned override keys, exposing the currently loaded defaults. Restart the service after changing project defaults.

`AudioPreferencesBinding` adapts typed UnityEvents to sliders and toggles without a UI package dependency. Connect CurrentVolume/CurrentMuted to controls' silent setters where available; hydration is also guarded against synchronous callback loops. AvailabilityChanged can disable unavailable controls. UI Foundations can wire its typed channels to these same methods; it is not required by Audio.

Acquire a pause lease with `AcquirePause(categories)` and dispose only that lease on resume. The default pauses Sound Effects, Ambience and Dialogue; Music and Interface continue. Time scale does not pause audio. Focus loss fades only Audio-owned event instance envelopes over 200 ms and retains the VCA base gains and preferences. `UNITY_SERVER` suppresses native initialization before binding.

For Scene Loading cooperation, prepare the destination's required bank group before allowing gameplay, retain its lease until the owning scene is done, and cancel preparation with the scene operation. Scene unload releases nonpersistent owned instances; Music remains service-owned. Core Audio has no concrete Scene Loading, UI, Settings, Diagnostics, Save or Pooling reference.

## Inspector and command surfaces

Source authoring is disabled during Play for definitions, libraries, projects and bootstrap bindings. Runtime emitter controls are transient. Player preferences are the deliberate persistent exception. Native metadata inspection is silent and explicit; preview owns an independent FMOD system, defaults to 25% gain, allows one audition, times out after 30 seconds and stops on owning surface closure, import, project change, reload or Play transition.

Quantum Console exposes `GeurtsGameForge.Audio.Status`, `ListSounds`, `ListBanks`, `ListActiveSounds`, `Validate` as Developer commands; `SetVolume`, `SetMuted`, `ResetPreferences` as Player commands. Existing God/Diagnostics invocation policy applies; no alternate fallback evaluator or development network port is enabled.

## Optional Settings integration (0.3.0)

Audio publishes six immutable float descriptors through God: `geurts.audio.masterVolume`, `geurts.audio.musicVolume`, `geurts.audio.soundEffectsVolume`, `geurts.audio.ambienceVolume`, `geurts.audio.interfaceVolume` and `geurts.audio.dialogueVolume`. Each ranges from 0 to 1, uses an authored project default and applies after explicit Apply. Generated Settings UI uses sliders. The optional Settings brick owns pending, committed and persisted proposals.

The adapter reads the actual native VCA base gain, the controllable value FMOD `VCA.getVolume(out volume)` returns. It is not an Audio cache and does not report the final snapshot-modulated or focus-attenuated amplitude as a user preference. Apply and Restore validate cancellation, availability, native result and matching readback. Restore uses the actual captured native gain. Stopped services, missing content and invalid native handles remain unavailable.

Construction, registration, Stage, preset selection and hydration never write mixer state. When native startup banks become READY, Audio refreshes its one provider registration so Settings can activate saved desired values through its explicit initialization boundary. Descriptor identities remain stable and Settings retains pending drafts. Audio owns one capability subscription and one disposable registration, releasing the latter before its backend stops.

While the Settings registry is present, legacy Audio preference SetVolume/SetMuted/Reset/Flush calls reject and standalone preference writes are dormant. Existing standalone files remain untouched. Provider arrival and withdrawal preserve the current native mix; withdrawal hydrates compatibility values without writing effects or files. Later standalone edits may explicitly change and persist them. Do not wire both the legacy preference UI and the Settings controls as competing writers. No voice, audio-device switch, speaker-layout or DSP reinitialization capability is implied.
