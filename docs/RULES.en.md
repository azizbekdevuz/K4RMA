# K4RMA development and release rules

[한국어](RULES.MD) · [Source tree](STRUCTURE.MD)

## Scope and ownership

Review the request, branch, `git status --short` and the existing diff before editing. Keep other contributors’ work intact. Each guardian owns its code under `Assets/Runtime/{SwordWave,RisingSlash,Guard}` and its artwork under the matching `Assets/Arts` directory. Get approval for changes to shared code, assets, packages, scenes, tools or documents by identifying the affected paths, purpose and guardians. Existing explicit approval covers implementation, verification and cleanup within that scope.

Keep decisions, movement, patterns, tuning, poses, effects and editor practice commands with their guardian. Register behaviors through `[BossKind]`. The common combat host uses the virtual contracts on the boss behavior. Preserve serialized attack IDs. Boss-local extension ranges are 1000–1999 for Sword Wave, 2000–2999 for Rising Slash and 3000–3999 for Guard. Make tuning changes in the corresponding `Assets/Data/Resources/Karma*BossProfile.asset`. Restart Play Mode to load a fresh runtime copy.

## Code, data and input

`Core` owns independent rules and geometry. `Game` owns configuration, input and the lifetime of the player, encounters and world. `Combat` hosts shared contracts. Presentation reads game state. Keep guardian-specific branches inside the guardian. Clean up coroutines, pools and caches on interruption, disable and re-entry. Preserve serialized field names, GUIDs, public resource keys and existing input preferences. Validate a saved `K4RMA.InputBindings.v1` map before replacing active bindings. Preserve the original saved value when it cannot be read.

## Artwork, motion and effects

Store art, audio, runtime code, data and scenes in their existing top-level asset directories. Group source images by character or guardian form. Use the matching `Assets/Arts/Reference/<form>_Idle.png` as the input reference for generated character art. Check the existing rig, motion keys, state transitions, damage windows, atlas, pivot, PPU, sorting and render settings before changing artwork. Keep sprites, their logical names and their serialized indices aligned. Preserve GUIDs and sprite IDs when moving assets.

Use lossless transparent sources. Run `python tools/optimize-images.py --duplicates-only` before consolidating images. Compare pixels, color profiles, alpha, resolution, pivots, slices, importer settings and runtime usage. Keep each guardian's distinct armor, weapon, silhouettes and palette. Author poses from anticipation through contact and recovery, then inspect the in-between frames, loops, direction changes and transitions. Pack sheets in their existing cell order. Keep a frame with a problem out of the final art until it has been corrected.

Character art and sprite effects play at 12 frames per second. Preserve elapsed action times, attack windows, fixed physics step and movement paths. Use per-frame PPU from the motion catalog and keep character poses distinct from effects. Align telegraphs, impacts, parries, projectiles, inheritance and cleanup with the actual state and collision. Reuse effects where practical. Verify affected motions, variants, interruptions, performance and memory in Unity. Keep representative footage for art changes that require visual verification.

## Collaboration, documentation and cleanup

Coordinate scene, shared asset and setting edits with their owners. Resolve merge conflicts by inspecting each change. Keep policy here and the tracked tree in `STRUCTURE.MD`. Add documentation and reusable tools only for an agreed need. Update Korean first and keep the English translation in sync.

Check code, scene and prefab references, GUIDs, string lookups, shaders, Resources and build tools before deleting assets. Remove retired tracked files with their metadata and remove empty asset folders with their folder metadata. Git history retains earlier revisions. Run `git diff --check`, inspect the final status and check references, links and serialized assets. Keep build products, Unity caches, credentials, local settings and temporary QA material out of Git.

## Verification and release

Use the version in `ProjectSettings/ProjectVersion.txt`. For an ordinary change, exercise the affected behavior. Use a full regression run when requested. For this release, exercise existing key bindings, training, all three guardians, inheritance, retry, ending, pause, the presentation shortcut and the corresponding public build. Record the actual OS, browser, result and any outstanding native coverage. Verify the three practice groups in the Unity editor.

1. Before refactoring, build and launch Windows from a clean checkout. For the release candidate, build the public and presentation Windows and macOS players from the same game source and create a public WebGL player. Keep presentation downloads with the team. The root README contains the Unity build entry points.
2. Use `python tools/package-desktop.py windows public Builds/Windows <destination>` for Windows and `python tools/package-desktop.py macos public Builds/macOS/K4RMA.app <destination>` for macOS. The packager verifies that Unity built the requested edition and target from the current clean Git commit. Choose a fresh destination outside the player directory. Set the variant to `presentation` for the team builds. Extract and launch the archives on the target systems that are available. Compute SHA-256 for the published files. Record signing, notarization and native testing status in the release notes.
3. Run `python tools/web/package.py Builds/Web <fresh-destination>`. Serve the generated site and content-addressed payload with the production paths and encoding headers. Check a new browser profile from the Play click through the startup prompt and the controllable training room. Record network speed and device. Check mobile gating, encounter downloads, HTTP errors, teaser playback and both download links.
4. Merge the reviewed candidate into `main`. Verify the merged tree and the revision used for the artifacts. Create an annotated tag at the tested main commit. Publish the stable release and public archives with checksums, verified platforms, known limitations and the comparison with the previous release. Keep prerelease tags intact.
5. Upload the packaged `site/` and `game-builds/` together into a fresh directory under `/home/ubuntu/k4rma-incoming/`. On the VPS, run the root-owned installation of `activate.py <site-version> --upload <upload-directory-name>`. Check the public HTTPS manifest, compressed WASM MIME/encoding, first play, downloads and video. To recover, run `activate.py <previous-site-version> --rollback` and repeat the HTTPS checks. Retain the previous working installation through verification.
