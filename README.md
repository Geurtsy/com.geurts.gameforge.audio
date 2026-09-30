# Geurts Game Forge Audio

**Version:** 0.2.2 unreleased preview · **Unity:** 6000.3 LTS · **Package:** `com.geurts.gameforge.audio`

FMOD playback ownership, explicit bank preparation, reusable sound definitions, player mixing, music/ambience transitions, dialogue queues and authoring tools. God registration and Audio readiness are separate states. Opening the Audio window or selecting an asset is silent; runtime native work begins only after an explicit bootstrap binding.

This implementation is retained as an **incomplete preview on main** until the remaining Unity and player gates pass. The native FMOD toolchain and file output have been exercised. This is not a complete-release or audible-quality claim. See [Validation](Documentation~/Validation.md) and [Implementation status](Documentation~/ImplementationStatus.md).

## Dependencies and installation

Use God **0.18.0**, FMOD Studio/Unity **2.03.14**, Unity **6000.3**, licensed Odin Inspector and Quantum Console. The validated installations are Unity 6000.3.24f1, Odin 4.0.2.4 and Quantum Console 2.6.7. FMOD's real assemblies are `FMODUnity` and `FMODUnityEditor`. Licensed dependencies and native FMOD libraries are supplied separately. God has no FMOD or Audio reference; it is the sole required Geurts peer.

For this preview pair, install the isolated God and Audio checkouts from disk. God 0.18.0 and Audio 0.2.2 are merged to main without release tags or catalogue updates; a catalogue entry for older God releases does not provide the new Audio contracts. The existing `UNITY_TEST_GeurtsGameForge` project is linked to these local sources; its unrelated package sources remain separate. Newtonsoft JSON 3.2.2 is an explicit dependency for preserving unknown preference fields and validating authoring records.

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

The export action writes verified banks, their manifest and a Unity content package to an unused `External/Audio/Exports/...` directory. It does not redistribute FMOD, licensed tools or source recordings. A teammate imports the Unity content package, places the exported folder under `External/Audio`, selects its `Build/Desktop` folder and configures the binding. Studio is needed to author/rebuild, not to consume a verified bundle. A clean bank-only teammate installation is still an outstanding validation gate.

Read the consuming project's exact Geurts documentation entry and selected techniques before changing this package. Publishing God, Audio and catalogue pins is a separate ordered operation; no catalogue was updated for this local preview.
