# Audio 0.7.0 scoped authoring and lifetime validation

Core source candidate **c8622e75bb9a5b5cb6f3c89eff093e541ee0fc46** was acquired through native immutable Git UPM in a marked isolated project. The baseline is Commandments **0.44.7 / 15944beae7a04f28ebb7772e7396318de98d8675**, God **0.33.0 / 2aef855a42603fdeadfd182d9fe6c024fa355c4f** and optional Pooling **0.6.0 / 3e50267f7e9a879b7ad191b29186cc1352f54091**. Unity6000.6.3f1, licensed Odin4.0.2.4, Quantum Console2.6.7 and test framework1.8.0 were used. FMOD, Settings, UI, Diagnostics and Scene Loading were absent.

## Accepted evidence

| Surface | Result | Actual scope |
| --- | --- | --- |
| Complete native Audio Editor assembly | 24/24, zero failures/skips | All16 existing tests plus8 new authoring/lifetime regressions |
| Native Editor Play | One test, 88/88 operation checks; combined suite25/25, exit0 | Real God/Unity/Pooling service, saved native fixture scene/assets |
| Native God embedding | 11/11, exit0 | Independent hidden Audio owner, actual configuration/navigation events, collapsed/inactive severity/icons, pinned Back/results/save, package suppression after rebuild, retained data and scoped disposal preserving standalone |
| Windows x64 Mono Low | Build0errors13warnings, player88/88, exit0 | Actual Unity backend operation and restart/scene/owned-host cleanup |
| Windows x64 IL2CPP High | Build0errors16warnings, player88/88, exit0 | Same actual operation probe under High stripping |

The eight added regressions cover collection/fail-first parity without mutation, shared Dialogue/interface applicability, collapsed/inactive findings and retained defaults, native multi-owner names/Undo/cache invalidation, reload disposal/late recreation guard, ordinary bootstrap ownership rejection without allocation, explicit native asset creation/conflicting identity/path rejection and embedded package suppression after reconstruction.

The operation probe covers actual clip voices, controls/mixing, pause/completion, stale handles, owner/content-scene cleanup, Music/Ambience/Dialogue, interface/pooling cooperation, invalid backend selection preserving playback, bootstrap ownership while content is active and God disable/re-enable cleanup. Fixture player identities and authored validation content are private. Native scene/asset serialization uses Unity APIs.

Windows builds were made at **3063280556010f10ed21cb392ce9ab4b920c6db7**. God embedding was checked at **b206a7be5bb516a44f92b3a957299a3aa08de916**. Final Runtime/manifest trees and peer pins are identical to the Windows candidate; final Runtime/Editor/Tests/manifest are identical to the embedded candidate. The latter delta changes only the hidden Tools probe's new configuration to disable focus muting, separating category-gain acceptance from physical desktop focus. All final25 native tests and88 operation checks use that final harness. Exact tree equivalence, raw result names, library SHA256 hashes and reports are recorded in [machine-readable evidence](AuthoringValidationEvidence.json).

## Retained corrections and limits

Initial ownership tests attempted an additive Editor scene while the runner's scene was unsaved. The correction uses a separate native preview scene and temporary owned bootstrap without saving the runner's scene. Initial embedded navigation showed a real package-action restoration after configuration reconstruction; the owner now retains God's actual HideAndDontSave context on every reconstruction, suppressing both integration installation and vendor import while standalone actions remain intact.

Immediate validation-process exit after closing native windows left age1/lifetime4 text-job allocations. Diagnostic stacks identify native TextGeneration/ICU work. The corrected fixture allows eight updates and half a second after closure; all11 checks and exit0 passed without those raw warnings. No production/vendor allocator patch was made. Prior logs remain retained.

A repeated suite initially found Audio disabled because the preceding operation probe deliberately tests God disable. Native Setup restores intended fixture state before reruns. Another hidden Editor run exercised focus muting during a category-gain assertion; the probe now explicitly disables that authored option on its own in-memory configuration. No production condition or assertion was removed. An earlier25/25 result without captured exit is retained but the final acceptance requires the independently captured zero exit.

Full rendered appearance remains **unverified**: normal/narrow sizes, floating/docked, light/dark, normal/high scaling, long messages, scrolling/focus and affected states. Automated Toolkit events and Inspector operations do not certify physical input, listening, desktop focus or real output devices. Interactive desktop testing is not authorized.

FMOD-present optional integration checks and the audited FMOD2.03.14 RuntimeManager DontDestroyOnLoad gap remain separate programme work. This core release does not certify vendor lifetime or the whole framework. Existing source/API/asset identities are preserved; no automatic consumer/scene/asset migration or unfinished feature expansion is included. All changes publish in the owning repository and catalogue; users install manually. Historical [0.3 validation](Validation.md) remains distinct from this evidence.
