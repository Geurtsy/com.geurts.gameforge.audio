# Audio 0.2.2 validation

**Record version:** 1.0.2 · **Date:** 30 September 2026 · **Release status:** incomplete preview on main, no release tag

The user selected the existing `UNITY_TEST_GeurtsGameForge` project with isolated Audio/God sources and explicitly excluded tests requiring control of the PC. No desktop input, forced focus, scene saving or application shutdown was used after that restriction. Interactive tests are skipped by request; automated Unity tests remain distinct from native CLI checks.

## Recorded environment

| Dependency | Version / evidence |
| --- | --- |
| Unity | 6000.3.24f1, revision 4e7b9b5b6244, Windows |
| FMOD Studio and Unity/native | 2.03.14; Studio CLI build 164239; wrapper/native `0x00020314` |
| Audio / God | Preview 0.2.2 / 0.18.0 |
| Odin / Quantum Console | 4.0.2.4 / 2.6.7, externally installed |
| Newtonsoft JSON | Unity package 3.2.2 |
| Documentation authority | Project-local 0.24.2, selected files matched commit 918a6768179ca284e3940706378d3e0357b4d612 |
| Player backend / stripping | Not executed or changed for this update |

## Executed evidence

Evidence is in the integration repository's `.local/AudioImplementation/` directory. It is development evidence, not a runtime report feature.

| Check | Result | Scope |
| --- | --- | --- |
| `CompilePackages.ps1` | Passed | Rerun on 30 September: God Runtime, Audio Runtime, Audio Editor and Audio Editor Tests compile against the existing project's resolved Unity/vendor references. Outputs go to `CompileEvidence`; this does not prove the open Editor imported the current code. |
| Native blank template / Studio scripting / Desktop builds | Passed | Actual Studio CLI, native object creation, recording import, save and bank build. No handwritten FMOD metadata. |
| `BuildCategoryFixtures.ps1` and mix build | Passed | All six supported templates across eight synthetic events, the dialogue duck snapshot and eight banks; repeated Apply retained event identities. |
| `TestAuthoring.ps1` | 12 checks passed | Unknown fields, boolean gain, unsupported template, missing recording, unsafe path, script-like input, repeated Validate/Apply/Verify, native metadata hash preservation, unowned report collision and pre-start cancellation. |
| `RunNativeBankCheck.ps1` | Passed | Real 2.03.14 native library, eight banks, six VCAs, eight events, dialogue ducking/restoration, natural one-shot completion, sustained 3D loop, immediate stop, authored 100 ms release, zero remaining instances. |
| Native stress | Passed | 10,000 native create/start/stop/release cycles; zero instances after every 1,000-cycle batch. Native allocated bytes were constant at 1,847,198 in the latest run. This is not a Unity wrapper performance measurement. |
| `CheckWaveSignal.ps1` | Passed | Nonzero 48 kHz stereo PCM output rendered to a file. No output device or listening-quality claim. Exact peak/RMS are in `NativeSignalCheck.json`. |
| Existing scene/build-list file hashes | Preserved on 29 September | The implementation run recorded BigBang, DevPlayground and EditorBuildSettings matching the pre-link baseline. In-memory scene preservation is not inferred from file hashes. |

The 30 September merge check still matches the original BigBang and EditorBuildSettings hashes. DevPlayground has subsequent changes outside this merge and was left intact. No scene or Build Profile file was edited during the merge.

The fixture recording is an owned, synthesized quiet 440 Hz signal, SHA-256 `ae4bbdd796652f4a3a791fb098a984e31835c59e6311ed8314b06ce82250e520`. It proves pipeline structure and signal presence; it is not finished music, voice or ambience.

## Queued and not run

Unity refreshed source metadata and compiled Audio Runtime/Editor on 30 September. Its test compiler then reported a missing Newtonsoft reference. The explicit test-assembly reference is fixed in 0.2.2, and all four offline source compilations passed again after integrating God main through ead4b32. The open Editor has not yet confirmed the latest fix. Unity asset imports are queued under `Library/GeurtsAudioAuthoring/ImportQueue`; successful native builds are not called Unity imports. Edit Mode tests are requested through `Library/GeurtsAudioValidation/request.txt`. They run after the Editor naturally imports the test assembly, without desktop input or entering Play Mode. The requested category is `AudioHeadless`. Read the eventual `summary.txt` and `results.xml`; absence is not a pass.

Current automated tests cover package identity/dependencies, lifecycle without native startup, source validation, rejected default results, God backend isolation, preference ranges, true zero, unknown-field preservation, latest enabled state, reset semantics and malformed-data preservation. They compile, but **the current tests have not executed** in this project. The native-window test is explicitly marked interactive and excluded from this request.

Still Not Run: Audio wrapper runtime ownership/cancellation/reentrancy matrix; Unity import GUID/Undo/prefab behavior; reload combinations; actual player mix and category transitions; real optional peer absence/integration; God-only installation without FMOD; clean bank-only consumer; Windows Mono and IL2CPP builds/stripping; wrapper allocation and 10-minute timing targets. Native metadata/event tests do not substitute for these gates.

Skipped by user request: native window/inspector manipulation, screenshots, keyboard/mouse interaction, listening, manual listener motion and focus-switch tests.

## Repeating checks

Use the existing resolved project for compiler inputs and run the evidence helpers from its integration repository. Native helpers operate their own short-lived FMOD system with file-only output. Do not start a second Unity process against the same open project or close the user's Editor to force these tests.

For a later unattended Unity run, use the Unity Test Framework with `testPlatform=EditMode`, assembly `Geurts.GameForge.Audio.Editor.Tests` and category `AudioHeadless`, after the project is available for that run. UI tests require a separate explicit interactive run. Preserve current scene/settings state first.

Historical starter evidence is retained in [Validation 0.1.0](History/Validation-0.1.0.md). Its starter-only passes do not validate this functional update.
