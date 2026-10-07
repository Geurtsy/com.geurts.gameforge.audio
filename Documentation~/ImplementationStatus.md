# Audio 0.8.1 implementation status

Core Audio owns shared playback handles, explicit preparation, generation-safe controls, limits, owner/scene cleanup, Music/Ambience transitions, ordered Dialogue, interface cues, preferences and optional Settings/pooling cooperation. New configurations use Unity AudioClips. God 0.33.1 is the sole required Geurts brick; Odin Inspector and Quantum Console remain separately licensed external requirements. FMOD source/vendor requirements belong to Audio's optional integration.

This scoped release adopts God's shared read-only authoring rules, boxed collapsible content, inactive workflow severity, retained defaults drafts, explicit stale-safe saves, naming suggestions and owned cache lifetime. Native asset creation is explicit, rejects conflicting identities and preserves existing GUIDs/IDs. Scene binding requires the actual loaded ordinary bootstrap before backend/host acquisition. First-party hosts release with their binding/service/bootstrap. God's embedded Audio view retains package-action suppression after rebuilding; the standalone workspace preserves explicit import/install workflows.

[Authoring validation](AuthoringValidation.md) records exact source, native Editor/Play, God embedding and Windows Mono Low/IL2CPP High probes. Automated operations do not certify listening, rendered layouts, physical input or output-device disconnection. Full normal/narrow, floating/docked, light/dark, scale, long-message, focus/scroll and affected-state appearance remains unverified.

The audited FMOD Unity 2.03.14 RuntimeManager uses DontDestroyOnLoad without a supported disabling option found in installed source. This remains a vendor compatibility gap; earlier native evidence cannot certify vendor lifetime compliance. No vendor patch, silent backend switch, automatic scene/asset rewrite or new unfinished capability is included. The gap requires a compatible vendor/integration release with supported ordinary-scene ownership; no full FMOD lifetime certification is claimed.

Source and immutable releases/catalogue updates publish in owning repositories. Users install manually; live manifests, lockfiles, installed packages and project documentation remain untouched. Historical evidence remains in [the 0.6 validation](Validation.md), [the 0.3 implementation record](History/ImplementationStatus-0.3.0.md) and [the 0.2.2 record](History/ImplementationStatus-0.2.2.md).

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.audio",
  "packageVersion": "0.9.0",
  "dependencies": {
    "com.unity.nuget.newtonsoft-json": "3.2.2",
    "com.geurts.gameforge.god": "0.35.0",
    "com.unity.modules.uielements": "1.0.0",
    "com.unity.modules.physics": "1.0.0",
    "com.unity.modules.audio": "1.0.0"
  }
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
