# Background Audio acceptance

These acceptance harnesses run only in a disposable Unity 6000.6.3f1 Windows validation project containing a .geurts-audio-validation-fixture marker. Import the separately licensed FMOD Unity 2.03.14, Odin 4.0.2.4 and Quantum Console 2.6.7 dependencies. Resolve God 0.27.0, Audio 0.6.0 and Audio FMOD 0.1.0 candidates from immutable Git commits in Packages/manifest.json; never copy or embed the package source.

Copy AudioPlayerProbe.cs and the Editor scripts into Assets/AudioValidation and Assets/AudioValidation/Editor. Supply the owned synthetic eight-bank fixture under External/ValidationBanks. The build methods configure the isolated FMOD settings through Unity APIs, select Windows64 Mono or IL2CPP with Medium stripping, and create only their disposable fixture scene. No live project or open scene is read or modified.

Run Unity batchmode with executeMethod AudioValidationBuild.BuildMono or AudioValidationBuild.BuildIl2Cpp. Launch the resulting player with -batchmode -nographics and set GEURTS_AUDIO_PLAYER_EVIDENCE to an absolute evidence file. NOSOUND output keeps checks in the background. Both the process exit status and the report must succeed.

Run EditMode categories AudioHeadless and AudioNative with GEURTS_AUDIO_TEST_BANKS naming the owned fixture bank directory. The native Settings test creates its own NOSOUND_NRT FMOD system and exercises actual native read/apply/restore/cancel/invalidated-handle behavior. It does not certify listening or output-device handling.

For import validation, copy the complete owned native fixture tree to External/Audio excluding the previous project-specific geurts-audio-unity-ownership.json. AudioImportValidation.Run uses real AssetDatabase and Undo APIs to verify preparation/cancellation, stable GUIDs, repeat imports and conflict rejection. It exits with failure on an incomplete or foreign fixture. No Studio authoring or bank regeneration is performed by this import probe.

## Optional FMOD pooling

Resolve Object Pooling 0.4.0 from Git and remove the former standalone FMOD integration package in the same manifest operation. Copy `Pooling/FmodPoolingProbe.cs` and the runtime/editor/test harnesses from Object Pooling's `Tools~/Validation` into the marked disposable project, with separate Editor and Editor/Tests assembly folders. Reference Audio, God, Object Pooling and FMODUnity in the appropriate harness assemblies, and Audio.Editor and Audio.FMOD.Editor and Audio.FMOD.Editor for setup. Create `OBJECT_POOLING_VALIDATION_ONLY.txt`; supply the owned eight synthetic banks under `Assets/StreamingAssets/PoolingFmodBanks`. Run `FmodPoolingSetup.Setup` explicitly, then the Edit Mode `FmodPoolingPlayTests` test. The probe uses a child FMOD component, real paused playback and 100 reuse cycles, and checks that Audio shutdown releases owned playback while preserving unrelated instances. It mutes the fixture master bus and reports observations, without a listening claim.

