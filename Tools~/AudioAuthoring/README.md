# Audio authoring protocol 1.0.0

Requires Windows, a permitted **PowerShell 7+** executable and FMOD Studio **2.03.14** for native authoring. Execution policy is respected; the tool does not bypass it or install a global script. Unity 6000.6.3f1 with FMOD Unity 2.03.14 is needed for Unity import/playback. No commercial dependency is redistributed.

`Templates/BlankProject` was created and saved through native Studio 2.03.14. It contains only the first-party blank `.fspro` and its native Metadata. It has no recordings, user preferences, unsaved recovery files or compiled libraries. Copy it only to an unused owned `External/Audio/...` directory, or call `AudioSetup.CreateStudioProject` from the Editor.

The [JSON schema](audio-recipe.schema.json) describes supported data. The runner adds cross-field, finite-value, containment/reparse-point, source-file and ownership checks that JSON Schema alone cannot express. Source recordings must be supplied under `External/Audio`; Unity content belongs under `Assets/_Project/Data/Audio`.

Example invocation, after assigning actual installed/local paths:

```powershell
& $PowerShell7 -NoProfile -NonInteractive -File $AudioRunner `
  -Operation Validate -ProjectRoot $UnityProject `
  -RecipePath $Recipe -ReportPath $Report `
  -StudioExecutable $FmodStudioCommandLine
```

Operations are Inspect, Validate, Apply, Build, Import and Verify. Use `ExpectedPlanHash` when submitting a previously reviewed recipe. Changed recipe/source hashes reject instead of applying a stale plan. Inspect/Validate do not save native content. Apply updates only unchanged tool-owned fields at the same GUIDs. Identical repeats return Unchanged. Native source save/build can leave partial work on failure; there is no fictional rollback guarantee.

All dynamic values are JSON data or process argument-list entries. `StudioAuthoring.js` is fixed code. No caller expression is evaluated. An exclusive per-project lock prevents concurrent runner mutations. Apply/Build refuse while a native Studio GUI process is open; no unrelated process is closed. Close the selected Studio editing session yourself before automation.

The process deadline defaults to 180 seconds per native phase (`TimeoutSeconds` accepts 1..600). An optional `CancellationPath` must be under the selected project's `Library/GeurtsAudioAuthoring`; creating that marker requests cancellation. Timeout/cancellation stops only this job's command-line process tree, records failure/cancellation, and warns that native save/build may be partial. It never closes a user's Studio GUI or Unity Editor. Window closure stops monitoring, not the job; the report remains on disk.

Supported template version 1.0.0:

| Template | Mode |
| --- | --- |
| InterfaceOneShot | 2D one-shot |
| PositionalOneShot | 3D one-shot |
| AttachedLoop | 3D controlled loop |
| AmbienceBed | 2D controlled loop |
| MusicCue | 2D controlled loop |
| DialogueLine | 2D one-shot |

Each uses one supplied recording, a 100 ms authored release, explicit category VCA routing and durable native identities. Spatial templates use inverse-tapered attenuation, explicit distances and no Doppler. The common mix includes the five category VCAs under an owned Master VCA, plus the authored dialogue duck snapshot in GeurtsMix. Randomised no-repeat authoring is an explicit unsupported error. Advanced manually authored events remain usable through Sound Definitions; the simple recipe does not silently rewrite advanced graphs.

`geurts-audio-ownership.json` records event/instrument/asset/bank/envelope identities, exact owned field state, recipe/source hashes and mix snapshot ownership. Missing/replaced objects, changed owned values and unowned collisions reject. Unrelated content is not adopted. Template migration does not delete/recreate an event.

Build uses Studio's real default `Build/Desktop` output. It marks `AudioContentManifest.json` unusable before starting, then records schema 1, build ID, Studio version, platform, all bank filenames/sizes/SHA-256 values, complete event provenance and mix snapshot identity. Missing, stale or extra banks reject. Verify checks the selected recipe and every bank hash. Native readiness/playback remain separate checks.

Import queues a local JSON job for the already open selected Unity project. Its result is **Queued**, never UnityImported until Unity's own API completes the import. `AudioContentImport.Prepare/Apply` are the same operations used by the window and queued runner. No desktop input is sent, no Play Mode is entered and no scene is saved. Unity owns asset/meta creation. Reports are under `Library/GeurtsAudioAuthoring`; the package has no remote execution endpoint or runtime dependency on Codex.

For a bank-only teammate, `AudioSetup.ExportConsumerBundle` writes the complete banks/manifest and selected Unity content to a new export directory. Install licensed runtime dependencies separately. No Studio source project/executable is required for metadata inspection, preview or runtime consumption of that complete bundle.
