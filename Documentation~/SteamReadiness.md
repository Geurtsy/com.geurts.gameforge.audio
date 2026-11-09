# Steam preparation 0.9.6

Small Audio panels retain a readable form row, independently scrolling actions and early tab wrapping. Authoring controls, drafts and optional playback integrations retain their existing contracts.

This release is prepared for Steam development on Windows x64. God remains the shared foundation; the Steam provider and concrete peer integrations retain optional lifetimes. BigBang, Angels and the passive compatibility adapter remain Editor-only.

The minimum Unity Editor is 6000.6.3f1. Source-bound results record 26 successful owning Editor/recipe checks with 0 conditional skips at the minimum, and 26 scoped successful checks on 6000.6.5f1. Every claimed Windows backend is built with High stripping and run in a fresh process: 75 lifecycle checks, 10 write-phase checks and 3 independent cold-read checks pass for each backend on each Editor. These are actual local headless player executions, not rendered overlay or hardware acceptance.

The [current validation record](AIUsabilityValidation.json) identifies exact tested source fingerprints, literal examples, licensed vendor preservation, accepted artifacts and superseded attempts. Documentation-only publication commits preserve the tested C# fingerprint. The shared Editor suite uses complete dependency fixtures; consumer projects retain their own configuration and explicit adoption boundary.

No game AppID or partner account is available for this delivery. Real native/overlay, published service, cloud/depot and clean-machine checks remain pending. Local native activation stays off. Full physical input, skin/DPI and playback/device matrices and untested future Editors remain unverified.

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageVersion": "0.9.6",
  "dependencies": {
    "com.unity.nuget.newtonsoft-json": "3.2.2",
    "com.geurts.gameforge.god": "0.38.3",
    "com.unity.modules.uielements": "1.0.0",
    "com.unity.modules.physics": "1.0.0",
    "com.unity.modules.audio": "1.0.0"
  },
  "packageId": "com.geurts.gameforge.audio"
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
