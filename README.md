# Geurts Game Forge Audio

**Version:** 0.5.0 · **Unity:** 6000.6.3f1 · **Package:** `com.geurts.gameforge.audio`

FMOD playback ownership, explicit bank preparation, reusable sound definitions, player mixing, music/ambience transitions, dialogue queues and authoring tools. God registration and Audio readiness are separate states. Opening the Audio window or selecting an asset is silent; runtime native work requires an explicit bootstrap binding, or explicit FMOD pooling setup followed by a valid pool spawn.

This release adds optional transactional Settings integration with actual FMOD readback and a single persistence owner. See [Validation](Documentation~/Validation.md) for the exact automated evidence and remaining visual/listening checks.

## Dependencies and installation

Use God **0.24.0** or newer, FMOD Studio/Unity **2.03.14**, Unity **6000.6.3f1**, licensed Odin Inspector and Quantum Console. Earlier validation used Unity 6000.3.24f1, Odin 4.0.2.4 and Quantum Console 2.6.7. FMOD's real assemblies are `FMODUnity` and `FMODUnityEditor`. Licensed dependencies and native FMOD libraries are supplied separately. God has no FMOD or Audio reference; it is the sole required Geurts peer.

Install God first from its published Git release, then install or update Audio through Game Forge God. Direct UPM installs use `https://github.com/Geurtsy/com.geurts.gameforge.audio.git#v0.5.0`. Source checkouts are authoring workspaces only. Keep the consumer on its old published Git version while developing; validate a pushed Git candidate, merge to remote main, publish a higher immutable version and update the catalogue before consumer updates. Newtonsoft JSON 3.2.2 preserves unknown preference fields and validates authoring records.

## First sound

1. Open **Tools > Geurts Game Forge > Audio**. Create a native blank Studio project at an unused `External/Audio/FMOD/...` directory, or select an existing explicitly owned project. The package includes a Studio-created blank template, with no vendor recordings.
2. Supply your recording under `External/Audio/Incoming`. Edit the **Create sound** draft, review exact paths, then create the recipe. Cancel creates nothing. Choose installed Studio and PowerShell executables in **Authoring**; existing execution policy is respected.
3. Run **Validate**, **Apply**, **Build** and **Verify** separately. Build emits a complete Desktop bank inventory and hashes, including master/strings banks. A failed predecessor does not imply later success.
4. **Prepare Unity import**, review the summary, then **Apply**. Unity creates the Sound Definition, bank group, library and project configuration through its own APIs. Repeat imports retain GUIDs; changed tool-owned fields cause a conflict.
5. Assign the imported Audio project. Explicitly configure the verified built-bank source, assign the intended single FMOD listener, select the bootstrap object and bind it. Binding uses Undo and does not save the scene. Review and save your intended scene changes yourself.
6. Prepare optional bank groups before playback, or let a music/ambience/dialogue controller acquire them. A generic emitter defaults to silent on enable; enable **Play On Enable** deliberately for a persistent loop. Owner disable/destroy releases its nonpersistent sounds.

**Configure built banks** changes only the intended FMOD source/loading fields, refuses unsaved FMOD settings, saves that settings asset and invokes the vendor bank refresh. It does not replace a Build Profile or save scenes. Use it deliberately if the project also has existing FMOD content.

## Runtime use

Resolve `IForgeAudioPlayback` and `IForgeAudioPreferences` through God for optional integration. Use `AudioService` for Audio-specific owners, handles, banks and category controllers. All service operations run on the Unity main thread. `TryPlay` never loads a missing bank. A returned accepted result is not evidence of audibility.

See [API and examples](Documentation~/RuntimeAPI.md) for bank leases, exact parameter labels, player storage, callback timing, nested pause leases and optional UI/scene integration. Runtime does not modify source definitions. Player preferences use the per-player God envelope; unknown payload fields and the freshly read enabled flag are preserved.

The ordinary Quantum Console commands use the existing God invocation policy. Developer commands inspect readiness, sounds, banks and active resources; Player commands change volume, mute and reset player overrides. Diagnostics remains optional and has no mandatory assembly dependency.

## Authoring and bank-only consumption

The fixed PowerShell/Studio scripts, schema and native blank project are in [Tools~/AudioAuthoring](Tools~/AudioAuthoring/README.md). Supported recipes are Interface One Shot, Positional One Shot, Attached Loop, Ambience Bed, Music Cue and Dialogue Line. Randomised no-repeat authoring is explicitly rejected until validated; it is never silently approximated.

The export action writes verified banks, their manifest and a Unity content package to an unused `External/Audio/Exports/...` directory. It does not redistribute FMOD, licensed tools or source recordings. A teammate imports the Unity content package, places the exported folder under `External/Audio`, selects its `Build/Desktop` folder and configures the binding. Studio is needed to author/rebuild, not to consume a verified bundle. The isolated acceptance player consumes built banks without an FMOD Studio project; recordings and Studio are not shipped in the player.

Read the consuming project's exact Geurts documentation entry and selected techniques before changing this package. Publishing code, the immutable release and the authoritative catalogue are separate ordered operations.

## Optional FMOD Object Pooling

Audio 0.5.0 contains the former Object Pooling FMOD component. In the Audio window, the FMOD OBJECT POOLING setup checks for Object Pooling 0.4.0 or newer. Enable it explicitly; the project-owned flag applies on the next Audio start. Audio remains independent when Object Pooling is missing, disabled or removed.

Open the intended pooled prefab, add its FMOD completion component through setup, assign its event and prepare its banks. Select the component in the pool definition's Completion Sources and enable Return On Completion. The setup supports Undo and leaves scene/prefab saving explicit. Looping events need lifetime or explicit return.

The component retains its original script GUID and Geurts.GameForge.ObjectPooling.FMOD namespace; Unity MovedFrom identifies the old assembly. Remove com.geurts.gameforge.objectpooling.fmod as part of the package update to prevent duplicate component identities. The new GetCompletion API returns FORGE_POOL_COMPLETION_STATE from God. Existing pool-local IPoolLifecycle and IPoolCompletionSource implementations remain supported.
