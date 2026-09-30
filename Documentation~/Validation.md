# Audio 0.5.0 validation

**Record version:** 1.2.0 · **Date:** 1 October 2026

The Audio-owned FMOD pooling migration was validated with Unity 6000.6.3f1, FMOD Unity/native 2.03.14 and externally licensed Odin Inspector/Quantum Console. The marked background project resolved God 0.24.0 `c379785cc90797eb52c638d45f9cc8041644ef5b`, Object Pooling 0.4.0 `7114c0725e6361ef7e8c6dc0519167dc8f512bfc` and Audio 0.5.0 `a67c0caae9ea4c69655a7a64611c8ac10c3f1bcd` from Git. Subsequent release edits are documentation only.

- The combined Editor/Play suite passed **98 tests, zero failures/skips**, covering neutral and legacy participants, setup settings preservation and Undo, legacy prefab script identity, Audio contracts, native Settings VCA behavior and existing God layout regressions.
- The real FMOD probe passed **121 checks** in both an Editor Play session and a Windows x64 IL2CPP player with High stripping. It exercises a child completion component, finite particles waiting for paused FMOD, resume/natural completion, stale leases, 100 reuse cycles, forced return, Audio shutdown and preservation of unrelated event instances.
- The IL2CPP build succeeded with zero errors and 601 build warnings. The muted player exited successfully. This is ownership/playback-state evidence, without a listening or physical device claim.
- An atomic `Client.AddAndRemove` migration from the former three releases plus standalone FMOD integration to the new Git candidates passed, including exact Git/version readback, removed integration identity, unchanged open scene state and unchanged brick settings.

Raw evidence is retained in the integration workspace at `.local/AudioPooling/Evidence`: `FinalTests.xml`, `FinalEditorProbe.txt`, `FinalIL2CPPProbe.txt`, `BuildIL2CPP.txt` and `Migration.json`, with their logs. Reproduction utilities are in `Tools~/Validation`. An initial no-graphics window test was rerun with background graphics; an initial player failure exposed disabled fixture defaults and was corrected by explicit marked-fixture enablement and a fresh fixture product identity.

Desktop input, rendered Audio setup acceptance, listening and physical device-loss tests were excluded as requested. The optional setup is disabled by default and does not install or enable Object Pooling automatically. Audio/God assemblies do not reference Object Pooling; God retains the neutral contracts and remains the only mandatory Geurts peer.

## Historical Audio 0.3.0 validation

**Record version:** 1.1.0 · **Date:** 30 September 2026

Validation uses an isolated Windows Unity project. The live consuming project remains on its previous Git release. No native desktop input, window activation, live scene saves, Build Profile changes or live FMOD authoring changes are part of this release work.

## Environment and sources

- Unity 6000.3.24f1 (4e7b9b5b6244), Windows64.
- FMOD Unity/native 2.03.14, externally installed Odin 4.0.2.4 and Quantum Console 2.6.7; Newtonsoft 3.2.2 and Test Framework 1.6.0.
- God 0.20.0 immutable Git ac5136fcf617fc69e43972a64132a537452ace9a. Audio candidate sources resolve from its actual GitHub repository; no local folder or embedded brick sources are installed.
- The read-only authority is the exact project-local documentation 0.29.0 entry, manifest and selected ForgeDevelopment techniques.
- Native fixture content is the existing owned synthetic 440 Hz recording and eight Studio-built banks. No vendor recordings or licensed dependencies are redistributed.

## Automated evidence

The integration checkout retains evidence below `.local/AudioImplementation/UnityFixture/Evidence`: `Audio030-EditorRelease.xml`, `AudioImport.txt`, `Windows-Mono2x/{configuration,build,player}.txt` and `Windows-IL2CPP/{configuration,build,player}.txt`, with associated Unity/player logs. Reproduction entry points are versioned in `Tools~/Validation`.

| Check | Verified result |
|---|---|
| Final Editor and native FMOD adapter suite | 21 passed, zero failed/skipped, 92ac69fa10cd92165a8e4394df4a22f54974725c. Includes actual VCA read/apply/restore/cancellation, invalidated native handles, optional peer startup orders, dormant standalone persistence, six JSON comparison regressions and unshown Editor ownership feedback with unchanged scenes. |
| Native Unity content import | All eight copied recipes pass stable GUID/idempotence, cancelled-draft, changed-field rejection, Undo and prefab reference/override checks; open scene setup preserved. 17 recorded results. Source fc63bc08e6fcb7912a56a86d7b75dd6974fbc631. |
| Windows64 Mono / Medium stripping | Build succeeded with zero errors/warnings. Silent bank-only player passed 37 lifecycle/category/ownership assertions on f6fcb80381ce7ca0053d4e0aea79273c05d4e0ee with no FMOD Studio project in the player. |
| Windows64 IL2CPP / Medium stripping | Build succeeded with zero errors/warnings. Silent player passed 39 assertions, including focus attenuation/restoration with unchanged category VCA gain; process exited 0. Source fc63bc08e6fcb7912a56a86d7b75dd6974fbc631. |
| Cross-brick Settings/UI/FMOD integration | Independent combined fixture passed 5 checks on f6fcb80: real sliders stage/cancel/apply, native VCA base gain, persistence authority, both startup orders and READY-after-initialization preserving a pending draft. |

The player covers eight bank interests, real 2D/3D playback, natural completion, exact owner cleanup, pause leases, capacities, stale generations, scene unload, cancelled preparation, Music/Ambience transitions, ordered Dialogue and ducking ownership, repeated binding, service stop and retained-reference denial. One thousand wrapper create/start/stop cycles leave zero native and managed instances. The measured loops took 18 ms on Mono and 14 ms on IL2CPP; their allocation-counter readings are not treated as proof of zero allocations or a cross-machine performance guarantee.

The import run exposed and fixed a real source defect: Studio writes integral numeric values as `1` where a source recipe used `1.0`. The importer now compares numeric JSON values equivalently while preserving type checks for booleans/strings and exact array order, members and actual value drift.

## Boundaries

These are background behavioral checks. They do not certify rendered Editor layouts across skins/scales, physical pointer/keyboard behavior, listening quality, real device removal/reconnection, arbitrary authored advanced FMOD graphs, or a ten-minute production performance target. The user explicitly selected background-only checks. Existing native toolchain/file-signal/stress evidence is retained in the historical 0.2.2 record; it is not substituted for current Unity wrapper evidence.

The release record retains the exact tested revisions. Changes after the player revision are limited to the Audio Editor ownership feedback, its unshown element-tree regression and documentation; the shipped runtime is identical. Historical preview status is preserved in History/Validation-0.2.2.md.
