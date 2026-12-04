# Changelog

## 0.9.24 — 2026-12-04

- Skip owner-liveness checks for persistent voices during playback maintenance.

## 0.9.23 — 2026-12-04

- Skip enablement checks for ambience zones with no contacts and a settled count.

## 0.9.22 — 2026-12-04

- Verify committed Unity metadata in the existing Windows release job.

## 0.9.21 — 2026-12-04

- Cache the owned Unity source transform and skip unchanged attachment-position writes.
- Keep the runtime brick version aligned with its package manifest through the release gate.

## 0.9.20 — 2026-12-04

- Reuse listener readiness across built-in spatial voices within a maintenance pass and refresh it after a completion callback.
- Skip native AudioSource validity checks when its pause state is unchanged.

## 0.9.19 — 2026-12-03

- Include inactive scene listeners in the Unity backend's inventory so enabling an authored listener updates spatial readiness.
- Reuse the built-in clip preparation's stateless disposable when no native resource was acquired.

## [0.9.18] - 2026-12-03

- Compare preserved Audio fixture assets with their private original bytes.
- Bind install and migration polling to a marked Editor session and check at most four times per second while active.

## 0.9.17 — 2026-12-03

- Refresh only the affected built-in voice category when its gain changes. Master gain still refreshes every voice.

## 0.9.16 — 2026-12-03

- Skip empty slots during voice admission, maintenance, focus updates and owner cleanup. Preserve lowest-vacancy reuse and ascending completion order.

## 0.9.15 — 2026-12-03

- Skip empty voice-table scans during maintenance and focus transitions. Keep ambience selection and its current focus gain available during silence.

## 0.9.14 â€” 2026-12-03

- Bind scene preference controls on God registry lifecycle events instead of checking each frame. The minimum God release is 0.49.0.

## 0.9.13

- Reuse the Audio Editor's shared-default path and update status text and control state when the displayed values change.
- Refresh player mix values on the Runtime tab and show current values immediately on selection.

## 0.9.12

- Remove GPU pixel readback and PNG output from the offscreen Audio authoring test while retaining panel geometry, service and scene assertions.

## 0.9.11

- Check exactly one active built-in AudioListener directly, without creating an enumerator during spatial playback checks.
- Preserve live enablement checks, scene inventory updates and existing voice admission. Complete missing XML summaries in the core Audio package.

## 0.9.10

- Resolve the candidate from exact Git source and record Unity 6000.6.10f1 Editor, Windows x64 Mono and default-diagnostic compiler evidence.
- Preserve built-in audio admission, reusable validation storage and generation-safe handle cleanup.

## 0.9.9 — 2026-11-29

- Reuse the empty result for valid sound definitions and stop scanning managed voices once a playback limit is reached.
- Preserve ordered authoring findings, backend selection and generation-scoped playback ownership.
- Complete Runtime XML summaries and document the voice admission controls. Qualify the release in Unity 6000.6.10f1.

## 0.9.8 — 2026-11-12

- Refresh workflow tab summaries after actual navigation or finding changes instead of rebuilding them on each live-status poll.
- Preserve settings, authored values, consent and existing public APIs. Validate with focused nonvisual checks.
- Release evidence retains exact tested Git/package identity without using legacy content digests as an acceptance gate.

## [0.9.7] - 2026-11-11

- Ship Unity-generated `AGENTS.md.meta` so installed Git packages import their AI instructions without immutable-folder errors.
- Reject missing or invalid instruction metadata during release validation. Runtime behavior and existing asset GUIDs are retained.

## 0.9.6 - 2026-11-09

- Fix Unity6.6 compiler compatibility in the owning source while preserving serialized defaults, explicit import consent and public behavior.

## 0.9.5 - 2026-10-23

- Add concise task-based reading routes and preserve current installation, consent and compatibility boundaries.
## 0.9.4 — 2026-10-13

- Reserve a readable Audio form row at small panel sizes and allow the independent action area to shrink and scroll within its remaining height.
- Preserve existing authoring controls, explicit actions, drafts and optional playback integrations.

## 0.9.3 — 2026-10-11

- Protect asset/meta Windows limits and shared authoring eligibility; supply local Audio Help.
- Complete missing public API contracts, serialized field guidance and safe internal naming conventions.


## 0.9.2

- Route current installation selection through the Commandments catalogue; retain dependency minimums.
- Add practical integration setup, lifecycle, failures and cleanup with release-matched source/validation.


## 0.9.1 - 2026-10-10

Describe AudioEmitter and SoundLibrary responsibilities at their public declarations, and complete affected method parameters and results. Authored identities and playback behavior are preserved.

## 0.9.0 - 2026-10-07

- Add versioned AI capability declarations and a documentation/source-evidence release gate.
- Add structured supported owner operations and read-only inspection, retaining existing APIs, lifecycle and required reviews.


## 0.8.3 - 2026-10-05

- Fix Audio panel overlap: preserve header height, scroll the integration introduction, reserve tab icon space and use native HelpBox wrapping. Bound the independent action area so optional FMOD actions cannot compress the form or header. Preserve authoring findings, explicit actions, drafts, backend assignments and lifetime ownership.

## 0.8.2

- New optional FMOD0.2.2 recipe/import destinations use exactly three Naming segments. Role, variant and bounded hash remain within Description; previously published0.2/0.2.1 and original generated paths remain preservation aliases. Existing recipe paths, asset/event GUIDs and authored values are retained without automatic migration.
- Explicit new creation rejects occupied published sound destinations and orphan metadata. Native source52/52 and actual attached authoring27/27 pass; actual importer verifies new structure and original/published GUID preservation. Fresh Windows and coordinated immutable installer acceptance is recorded in the current scoped authoring evidence before publication.
- God0.33.1 remains the minimum. Supported SDK2.03.14 vendor lifetime, full rendered/physical/listening/devices and external Studio Apply/Build scopes remain explicitly unverified. Users install manually.
## 0.8.1

- Reject foreign unimported Unity .asset files and orphan .meta files before writes, even when AssetDatabase has not assigned a GUID. Preserve original owned-removed guidance, registered asset identity, stale/conflict/Undo admission and normal import behavior.
- Add a native GUID-empty regression that verifies both foreign payloads remain byte-identical. Retain the demonstrated0.8/0.2 discovery and immutable historical releases; rerun exact patch Editor, no-code/installer and WindowsMonoLow/IL2CPPHigh scopes before publication.

## 0.8.0

- Retain an optional FMOD authoring owner and its unsaved controls/drafts across root reconstruction through an additive feedback/operation contract. Preserve legacy optional-panel interfaces and explicit backend selection.
- Aggregate actual cached FMOD source findings into closed sections/inactive Setup with written severity/icons; keep unchecked native scope distinct. Place explicit preparation/apply/cancel/stop/results outside collapsed content and release only the owner lifetime.
- Coordinate optional FMOD0.2 with God0.33.1, bounded typed new output names, stale-safe import and preservation of legacy paths/GUIDs/events. Publish its exact immutable installer pin after source validation; no automatic consumer update.
- Record complete native50/50, standalone/embedded27/27, Editor and bothWindows backend174/nativeController40 checks, and FMOD-absent25/25 plus88 checks on Editor/bothWindows; MonoLow andIL2CPPHigh. Preserve raw rejected harness attempts and historical0.7 evidence.
- Retain the unavoidable supported FMOD2.03.14 vendor DontDestroyOnLoad compatibility gap. Full rendered/input/listening/device and external Studio Apply/Build acceptance remains unverified; no full FMOD lifetime claim or licensed source patch.

## 0.7.0

- Adopt God0.33.0 cached shared source findings, boxed collapsible Odin/Toolkit authoring and Setup/Defaults/Runtime tabs with visible inactive severity and distinct icons. Retain unsaved defaults across rebuilds, explicit reload/stale-save rejection, reachable Save controls and pinned action/navigation results.
- Share collected sound/project/Unity/dialogue predicates with existing runtime fail-first APIs; preserve serialized fields, authored IDs, asset GUIDs and playback interfaces. Native readiness, custom event wiring and physical listening remain separate evidence scopes.
- Reject content-scene Audio binding before backend/host acquisition; create runtime resources in the ordinary retained bootstrap and clean partial failures. Explicit authoring binding uses the same ownership rule; no scene or asset migration runs automatically.
- Apply Naming to new asset suggestions and internal runtime objects. Expose the window's explicit source-creation route through Editor APIs with safe new project paths and preservation of existing identities. Update marked native fixtures for current ownership, restart cleanup and Windows MonoLow/IL2CPPHigh checks.
- Preserve God's embedded owner context across configuration rebuilds so package actions remain suppressed; standalone import/install actions remain explicit. Refresh current backend API/implementation/validation guidance and retain historical FMOD-specific records.
- Record exact scoped evidence and retained attempts in AuthoringValidation. Full rendered Editor and physical input/audio/device acceptance remains unverified; FMOD vendor lifetime limitations remain separate.

## 0.6.3 - 2026-10-01

- Improve Audio workspace readability with separate Unity/FMOD integration sections, numbered information callouts, shared theme green accents and collapsible controls. Preserve explicit setup actions, playback selection and authored assets.

## 0.6.2 - 2026-10-01

- Align current package guide version and supported immutable installation example with the coordinated Commandments release. No behavior, API or Unity GUID changes.

## [0.6.1] - 2026-10-01

- Adopt Commandments guidance names and canonical links; preserve package/API identities, Unity metadata GUIDs and existing consumer content.

## 0.6.0 - 2026-10-01

- Split shared Unity-default playback from the optional Audio-owned FMOD 0.1.0 package; retain legacy FMOD script identities and selection. Add explicit backend setup, listener/assignment retention, bootstrap-scoped ownership and shared pooling completion.

## 0.5.0

- Own FMOD pooled completion inside Audio and add explicit optional Object Pooling setup, without a peer package or assembly dependency.
- Preserve the existing component GUID and namespace; move its assembly to Audio with MovedFrom metadata. Its completion API now returns the God-owned FORGE_POOL_COMPLETION_STATE.
- Release owned pooled FMOD playback on Audio shutdown, provider withdrawal, return, disable and destruction; reject stale generations.
- Require God 0.23.0; optional Object Pooling cooperation requires 0.4.0.

## 0.4.0

- Target Unity 6000.6.3f1, use SceneHandle directly for scene-owned voices, and remove deprecated object search and identity APIs.
- Require God 0.22.0 as the Unity 6000.6.3f1-compatible shared brick.

## 0.3.0

- Fix Unity import rejecting Studio-normalized numeric JSON (1 versus 1.0), while preserving actual recipe-drift rejection.
- Add optional transactional Settings provider for six native FMOD category VCA gains, with real backend readback, checked Apply/Restore and cancellation.
- Keep standalone Audio preference files dormant while Settings owns the mix; provider arrival and withdrawal never rewrite native gains or saved files.
- Move focus attenuation to Audio-owned instance envelopes so it cannot compete with Settings VCA ownership.
- Disable the standalone Player Mix editor controls and explain where to apply sound settings while the Settings System owns the mix.
- Require God 0.20.0 neutral Settings contracts.
- Extend native-backed and isolated Windows acceptance coverage.

## 0.2.2 - Unreleased

- Reference Newtonsoft JSON explicitly from the Editor test assembly so Unity can compile the preference contract tests.
- Require God 0.18.0 to retain newer main changes alongside the neutral Audio contracts.
- Merge the implementation as an incomplete preview at the user's request; player and runtime acceptance gates remain open.

## 0.2.1 - Unreleased

- Fix Unity's duplicate test-runner assembly references by retaining the TestAssemblies designation and removing its redundant explicit UnityEditor.TestRunner and UnityEngine.TestRunner entries.
- Keep this local Audio implementation an incomplete, unpublished preview.

## 0.2.0 - Unreleased

- Implement FMOD-owned playback, explicit bank leases, generation-safe handles, content validation and bootstrap/emitter authoring.
- Require God 0.18.0 neutral Audio contracts and FMOD Unity 2.03.14.
- Add player preference persistence, independent mute/volume, nested pause leases, focus fading, bounded Music/Ambience controllers and ordered Dialogue queues with optional authored snapshot ducking.
- Add themed inspectors, an Audio workspace, silent metadata validation, isolated explicit preview, editable recipe drafts, targeted setup, stable-GUID Unity imports and bank-only bundle export.
- Add six native Studio authoring templates with a 100 ms release envelope, source/target ownership checks, complete build hashes, a native-created blank project and a JSON schema. Randomised no-repeat authoring remains explicitly unsupported.
- Add classified Quantum Console commands and optional God health/inspection registrations.
- Record real FMOD CLI/file-output checks separately from pending Unity tests, unrun player/performance checks and user-excluded desktop interaction. This update remains an incomplete preview and has not been published.

## 0.1.0 — 2026-09-29

- Establish the standalone Audio starter package.
- Add a read-only primary Editor menu explaining the planned work and current release scope.
- Reuse God's shared dark and green theme, installed-brick menu routing and existing package manager.
- Add God-only lifecycle registration with no runtime gameplay behavior or project mutations.
- Add focused package contract, lifecycle and menu-preservation Editor tests.
