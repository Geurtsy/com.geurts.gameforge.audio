# Geurts Game Forge Audio

**Version:** 0.1.0 · **Package:** com.geurts.gameforge.audio · **Unity:** 6.3 LTS (6000.3)

## Starter package

This brick will provide shared audio support for music, sound effects and ambience, with reusable playback and configuration entry points. Future work will let games choose their own audio content and behavior, while keeping settings and other brick integrations optional.

This release provides an informational Editor menu, a standalone UPM package and God lifecycle registration. **The planned functionality is not implemented yet.** A Running lifecycle status in God means registration is active; it does not indicate that a gameplay service exists. There are no gameplay APIs, authored settings, automatic scene changes, console commands or background tasks in this release.

## Install and update

Install **Geurts Game Forge God 0.14.2 or later** first from its published source. Import licensed **Odin Inspector** and **Quantum Console** separately through their supported distributions. This package references their actual installed assemblies and does not redistribute their assets. God is the only required Geurts brick; all peer-brick integrations remain optional.

After this release is published and catalogued, open **Tools > Geurts Game Forge > Game Forge God**, refresh the catalogue and install this brick. To update an installed copy, check for updates and use God's explicit Update action. A catalogue refresh alone does not update installed packages. For a development checkout, use Unity Package Manager's **Install package from disk** and select this repository's root package.json. Private repository access requires an authenticated Git client.

Open **Tools > Geurts Game Forge > Audio** or its entry in God's **Installed Brick Menus**. The menu is available while the installed brick is disabled. **Open Game Forge God** opens existing package management; **Open repository** opens this package's GitHub page. Opening the menu never installs anything or edits scenes, settings or game data.

## Source and extension points

- Runtime/AudioBrick.cs declares the identity, version and empty God lifecycle. Future runtime services belong here, with resources acquired during Start and released during Stop.
- Editor/AudioWindow.cs is the primary UI Toolkit menu, registered with BrickEditorMenu and styled by God's shared ForgeEditorTheme.
- Tests/Editor/AudioStarterTests.cs verifies package metadata, discovery/preservation, dependency waiting, restart safety and read-only menu behavior.
- Runtime/link.xml preserves the discovered brick type for stripped builds.

Read the consuming project's active Geurts documentation entry and manifest before extending this package. Use God's per-brick settings and optional capability contracts when real features are designed; do not add mandatory peer-brick dependencies or treat these planned features as supported APIs.

## Validation

See [Validation](Documentation~/Validation.md) for the repeatable checks and the distinction between static review, Unity tests and rendered UI evidence. Independently publish each new version with matching package.json, runtime version and changelog, then pin its published immutable commit in the authoritative catalogue.
