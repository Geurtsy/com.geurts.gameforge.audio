# Background Audio acceptance

These acceptance harnesses run only in a disposable Unity 6000.6.3f1 Windows validation project containing a .geurts-audio-validation-fixture marker. Import the separately licensed FMOD Unity 2.03.14, Odin 4.0.2.4 and Quantum Console 2.6.7 dependencies. Resolve God 0.33.1, Audio 0.8.0 and Audio FMOD 0.2.0 candidates from immutable Git commits in Packages/manifest.json; never copy or embed the package source.

Copy AudioPlayerProbe.cs and the Editor scripts into Assets/AudioValidation and Assets/AudioValidation/Editor. Supply the owned synthetic eight-bank fixture under External/ValidationBanks. The build methods configure the isolated FMOD settings through Unity APIs, select Windows64 Mono or IL2CPP with Mono Low / IL2CPP High stripping, and create only their disposable fixture scene. No live project or open scene is read or modified.

Run Unity batchmode with executeMethod AudioValidationBuild.BuildMono or AudioValidationBuild.BuildIl2Cpp. Launch the resulting player with -batchmode -nographics and set GEURTS_AUDIO_PLAYER_EVIDENCE to an absolute evidence file. NOSOUND output keeps checks in the background. Both the process exit status and the report must succeed.

Run EditMode categories AudioHeadless and AudioNative with GEURTS_AUDIO_TEST_BANKS naming the owned fixture bank directory. The native Settings test creates its own NOSOUND_NRT FMOD system and exercises actual native read/apply/restore/cancel/invalidated-handle behavior. It does not certify listening or output-device handling.

For import validation, copy the complete owned native fixture tree to External/Audio excluding the previous project-specific geurts-audio-unity-ownership.json. AudioImportValidation.Run uses real AssetDatabase and Undo APIs to verify preparation/cancellation, stable GUIDs, repeat imports and conflict rejection. It exits with failure on an incomplete or foreign fixture. No Studio authoring or bank regeneration is performed by this import probe.

## Optional pooling and backend switching

Use the core Audio 0.8.0 `Tools~/Validation` fixture instead of the historical native-only pooling harness. It explicitly binds the selected backend and exercises shared completion on both backends, the retained native FMOD completion on real pool leases, pause/natural return, 100 native reuse cycles, switching with active native playback and preservation of another owner's bank/playback interests. Native pooling is enabled only in the marked fixture. Keep the retired standalone FMOD pooling package removed.

For current authoring acceptance, select the complete root Audio and nested FMOD Editor assemblies. Keep metadata-only native scope unchecked. Exercise standalone/God embedding with attached Toolkit events, retained controls/drafts after parent rebuild, closed/inactive correction feedback, explicit recipe review/Create and cancel. Use actual public Prepare/Apply/AssetDatabase/Undo for typed new outputs and legacy GUID preservation. Synthetic ownership records derived from existing native banks verify Unity import, not FMOD Studio Apply or bank regeneration. Retain failed harness attempts and distinguish persistent GUID identity from transient object instances after native asset moves. Current source-owned evidence is in the Audio root Documentation~/AuthoringValidation.md.
