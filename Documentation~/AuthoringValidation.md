# Audio0.8.1 / optional FMOD0.2.1 preservation and authoring validation

Commandments0.44.12 / 17f6cfe2611fec1301856b0fa054fb60bf1e70f5 remained the frozen normative baseline. Candidateeb0dec619cba39fd9d45ed34f105a8af4e380332 was acquired through native immutable Git UPM with God0.33.1b420 and optional Pooling0.6_3e502. Unity6000.6.3f1, Odin4.0.2.4, Quantum Console2.6.7 and separately licensed FMOD2.03.14/banks were private. Live consumers and open Unity state were preserved; users install manually.

A final native preservation check demonstrated an additional gap after the immutable0.8/0.2 releases: a foreign asset file existed but had no AssetDatabase GUID, and the old ownership guard admitted it. The patch rejects foreign .asset or orphan .meta files before writes even before import. Existing registered GUID/state checks, owned-removed guidance and stale/conflict/Undo admission retain their order and behavior. No runtime algorithm, interface, event identity, serialized asset or vendor source changed; root version metadata and the coordinated installer target are updated separately.

| Surface | Accepted patch result | Scope |
| --- | --- | --- |
| Complete root/nested Editor assemblies | 51/51, no failures/skips, exit0 | All previous tests plus actual GUID-empty file/orphan-meta rejection with byte-identical sentinels |
| Native attached standalone/God embedding | 27/27, exit0 | Retained forms/drafts/expansion, real field/action events, explicit review/create/cancel, closed/inactive correction, unchecked native scope, pinned controls and owner disposal |
| Real Editor backend / native controller operations | 174/174 and40/40, exit0 | Actual Unity→FMOD→Unity, owned resources/pooling/cleanup/restart and native parameters/Music/Ambience/Dialogue/snapshot/1,000cycles |
| Windows x64 Mono Low / IL2CPP High | Each backend174 and controller40, exit0; zero build errors | Fresh correctly versioned0.8.1 outputs and private identities; no0.8 player result relabelled |
| FMOD absent | Editor25/25 and88 operations; bothWindows88, exit0 | Actual Unity backend without vendor/integration, optional Pooling present and Settings disabled; UI/Diagnostics/Scene Loading absent |
| Public native Unity legacy import | Patch continuation exit0 | Unchanged admission, original six persistent GUIDs, four legacy paths without typed duplicates and bounded new bank stem |

The source-owned JSON retains exact revisions, raw report paths, XML, exit codes, stripping/configuration and native binary/report hashes. The final frozen FMOD source, root immutable installer target and actual fresh installer/graph readback are checked before publication. Registered source/asset identities, new bounded typed suggestions and existing custom destinations remain supported. The broader retained source-rule/panel/metadata contract and its original rejected attempts remain in the [Audio0.8 record](History/AuthoringValidation-0.8.0.md); those old results are not counted as new patch checks.

The earlier public importer created six typed outputs and checked prepare/cancel/repeat/stale/Undo using explicitly synthetic ownership metadata derived from real native fixture banks. Its transient reference comparison after AssetDatabase.MoveAsset reload failed, while persistent original GUID/Unchanged continuation passed. The fresh patch continuation rechecks those existing identities through the public importer. This does not certify native FMOD Studio Apply/Build or bank regeneration.

The audited supported SDK2.03.14 RuntimeManager still creates a persistent object through DontDestroyOnLoad when playing. No supported disabling option was found in that SDK. Technical requires reporting this unavoidable vendor compatibility gap and the compatible integration/release requirement; no licensed vendor patch or full FMOD lifetime compliance is claimed. NOSOUND/NOSOUND_NRT success does not remove this gap.

Full rendered normal/narrow/floating/docked/skin/scale/long-message/focus/scroll, physical input, audible mixing/output-device loss/reconnect/physical focus, and external Studio Apply/Build/full job cancellation remain unverified. Source, scripted native events and simulated focus checks do not certify those scopes. All validated final source publishes through owning main/immutable releases/catalogue; no live consumer installation is performed.
