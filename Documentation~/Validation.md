# Audio 0.8.3 panel layout correction

**Record version:** 1.5.0 · **Date:** 5 October 2026

Authority: the explicitly selected consumer documentation 0.36.4 entry, manifest and techniques. The fixed header cannot shrink, the longer introduction scrolls with Setup, tab icons reserve text space, and native HelpBoxes wrap one label. A separate action scroll area is bounded to 35 percent of the panel so optional FMOD controls cannot collapse the form. Existing backend assignments, drafts and operation ownership remain unchanged. No live consumer update or desktop control was performed.

Unity 6000.6.3f1 isolated Git-installed candidates: core `58cf39714df0434980d0899dbf13d65803f58111`, God `24c332edcba6b26c191469724a20386d94f1e151`, optional FMOD 0.2.2 `61c3201e593dd6be5020211fbda5e1154bce74ad`. The absent fixture contains neither FMOD vendor nor integration. The present fixture uses licensed SDK 2.03.14. All eight direct compiler units passed; actual Unity imports and focused Editor suites passed **14/14 without FMOD and 14/14 with FMOD**, zero failures/skips, process exits 0. Later release changes are validation documentation and captures only.

The attached offscreen layout regression exercises 719×412, 440×440, 1000×760 and 320×360 panels, verifies non-overlapping header/tabs/form/actions and native callout label/icon bounds, and preserves service voices and scene dirty state. GPU captures contain rendered text and icons. Representative FMOD-present captures: [screenshot size](AudioPanel-719x412.png), [wide](AudioPanel-1000x760.png), [narrow](AudioPanel-320x360.png). To reproduce, run `AudioAuthoringTests.OffscreenPanelKeepsHeaderCalloutsTabsAndActionsSeparate` in a graphics-capable batch Editor fixture; optionally set `GEURTS_AUDIO_LAYOUT_EVIDENCE` to its capture directory. Local XML, logs and all eight captures are retained under `.local/AudioBackends/ValidationUnity/Evidence` and `ValidationFmod/Evidence`.

These are offscreen UI Toolkit runtime-panel renders using an embedded fixture font; they do not certify native Editor object fields, docking, light/dark skins, DPI, hover/focus, pointer input, listening or physical devices. Native host visual acceptance remains pending. Runtime algorithms and the optional package are unchanged; historical player evidence below is not relabelled as a new player run.

Historical Audio0.6 / FMOD0.1 evidence follows unchanged. For Audio0.8.1 / FMOD0.2.1 authoring acceptance see [AuthoringValidation](AuthoringValidation.md); none of these older results are relabelled as current checks.

# Audio 0.6.0 / optional FMOD 0.1.0 validation

**Record version:** 1.4.0 · **Date:** 1 October 2026

The task authority was the explicitly selected consumer documentation 0.34.2 entry/manifest/techniques. Implementation and publication use separate owning Git repositories. Concurrent God 0.26.2 and documentation 0.36.3 changes were retained; the generic FMOD policy was preserved. No live consumer files, unsaved Unity scenes, vendor sources or authored audio content were changed by this task.

Unity 6000.6.3f1 Windows fixtures imported locally licensed Odin 4.0.2.4 and Quantum Console 2.6.7. The absent fixture omitted both FMOD vendor and integration; the present fixture explicitly imported FMOD for Unity/native 2.03.14 and eight owned synthetic banks. Every Geurts package resolved from an immutable remote Git URL, with no embedded or file-based candidates.

## Current automated evidence

- Final FMOD-absent Editor/Play suite: **27 passed, zero failures/skips**. Final present suite: **51 passed, zero failures/skips**. Core dependency isolation, explicit default/selection, shared and legacy pooling, moved script identity/Undo, native Settings VCA transactions, real hidden-panel Settings/UI staging/cancel/apply/reload, and existing Git package-policy checks passed.
- Unity Windows Mono and IL2CPP / Medium stripping players each passed **84 operation checks**, exit 0. Real clip voices, master/category gain reaching owned AudioSources, mute, owned pause, natural completion, stale handles, music/ambience/dialogue, scene/owner cleanup, shared pooling and shutdown were observed. Both builds succeeded with zero errors.
- FMOD-present Windows Mono and IL2CPP / Medium stripping players each passed **170 operation checks**, exit 0. Unity remained selected initially without initializing RuntimeManager. Explicit Unity→FMOD→Unity switching retained separate assignments, released the previous owner's playback before replacement, and cleaned native banks. Shared/native pooling, 100 legacy reuse cycles and another owner's explicit bank/playback interests survived replacement correctly. Both builds succeeded with zero errors.
- The separate native controller probe passed in Editor Play: real eight-bank preparation, 2D/3D metadata, owned pause/category leases, focus attenuation with unchanged VCA base gain, capacities, stale generations, cancelled preparation, music/ambience transitions, ordered dialogue/snapshot ducking, repeated binding/shutdown and 1000 create/start/stop cycles leaving zero native and managed voices.
- Fresh old-to-new **God BeginTogether migration** passed nine checks, exit 0. Every original authored asset/settings byte, library/bank/project/listener reference, native event GUID, pooled script identity and legacy FMOD selection was retained.
- Fresh **Audio InstallFmod** acceptance passed four checks, exit 0. The real Audio action used the existing God queue, installed the optional package at exact immutable revision/version, imported its runtime assembly, and retained Unity selection/configuration/library bytes. Vendor import remained explicit and separately licensed.
- All eight God/Audio core/optional runtime, Editor and test assemblies passed direct Unity compiler checks. Actual Unity imports and stripped player operation provide the additional installation/engine evidence.

Final suites used core `ba9f9701265ec19e006494f00671ae3810cd9291`, optional integration `bc74fdfef370d59a318cb64e8397635fa721b6da`, God `e24ecba170d0d502458ab05db03754a3b968c763`, Settings `a3ac6bc3b3b5489568ab56ac1adbcef348b2edb8`, Pooling `748a938f9f80056b7fb0f0f026ba2519316450e5` and UI `f8c8c19878eef8a7bb6afcc7be5c29985b082884`. Player production sources used core/optional `15fcfd421f27ddbc0f0fb99ec53daa8baaacf92a` and God `6a8a56a49fa080024ceaaecfef3d2d5936fa0b29`; subsequent production runtime contents are identical. Later changes correct the optional Editor authoring tool root, pin the install action and add validation/documentation only. Final helper alias correction was compiled and exercised in the fresh installer fixture.

Evidence is retained under `.local/AudioBackends/ValidationUnity/Evidence`, `ValidationFmod/Evidence`, `ValidationMigration3/Evidence` and `ValidationInstall/Evidence`, including XML, process exits, build summaries, JSON ownership reports and logs. Reproduction is in core `Tools~/Validation`; native controller/import tools remain under the optional package's `Tools~/Validation`. Initial failed fixture/environment checks remain separate and are superseded only by explicit successful reruns.

## Boundaries and migration

No desktop-control, listening, rendered setup/interaction or physical device-loss/reconnect acceptance was performed. Hidden graphics-capable batch panels prove event dispatch and persistence behavior, not visual quality or physical input. Third-party obsolete API/shader warnings remain in licensed imports/build logs; no vendor patch was made. Mono/IL2CPP warning counts are recorded in each build summary.

Unity clips cannot supply FMOD banks/events/parameters/snapshots or authored native fades. FMOD uses separate assignments and validated 2.03.14 content. Its vendor RuntimeManager internally uses DontDestroyOnLoad without a supported disabling option in the inspected source; this remains a vendor/bootstrap compatibility limitation. First-party Audio runtime objects are explicit bootstrap children.

Audio 0.5.0 users must explicitly coordinate core 0.6.0 and optional integration 0.1.0 through God 0.27.0 with their existing vendor retained. Native types move assemblies while retaining script GUIDs and namespaces; custom asmdefs must add Audio.FMOD references, and native-return callers may need explicit casts to the legacy subclasses. The main README gives the exact API and selection migration. No asset conversion or silent consumer update is performed.

## Historical Audio 0.5.0 validation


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

## Audio 0.6.3 / optional FMOD 0.1.2 UI follow-up

Task authority: explicitly selected consumer documentation 0.36.4. Current Commandments rename and source releases were preserved. Reuses God theme unchanged; no runtime behavior or vendor asset changes. Separate integration foldouts, numbered information callouts, green section headings/actions and collapsible shared controls. Opening and expanding setup remains silent and preserves authored selections.

Unity 6000.6.3f1 automated checks: all eight compiler units passed; FMOD-absent focused Editor suite **5/5 passed** and FMOD-present suite **10/10 passed**, zero failures or skips. Git-installed core candidate `24ba3645f6bdf070bf666666e99bff2ac1c2e7ca`, optional package `9c2ecc05df8472896f5b637516593983a7f593bb`, God `0aade4123361066dec8b0438af453354963462a0`. Checks cover independent integration navigation, explicit Unity/FMOD selections retained across rebuilds, shared theme and callouts, silent scene/settings/content preservation, legacy ownership feedback and native authoring payload discovery. Actual rendered layout is not inspected; this release carries that acceptance limitation. Rendered visual review, light/dark skins, high DPI, hover/focus and listening/device checks are not established by source or tree checks. No desktop control or live consumer update is performed.
