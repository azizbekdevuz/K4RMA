# K4RMA

![K4RMA apprentice logo](docs/screenshots/k4rma-logo.png)

[한국어](README.md) · [English](README.en.md)

**What you give up comes back.** K4RMA is a single-player 2D boss rush. A disciple trains with their master, then faces the guardian in four encounters. After each of the first three victories, choose Sword Wave, Rising Slash, or Guard at the gate. The choice transforms the disciple’s technique and gives the guardian a new pattern. The order of the three choices creates six routes.

[Play in your browser](https://trainium.shop/k4rma/play/) · [Latest release v1.0.2](https://github.com/azizbekdevuz/K4RMA/releases/tag/v1.0.2) · [Meet the team](https://trainium.shop/k4rma/team/)

![K4RMA opening artwork with the apprentice logo over the moonlit dojo](website/assets/splash.webp)

## Playing

Use a laptop or desktop with a keyboard. Once the opening screen finishes loading, press any key. Press Enter on the title screen to begin training with the master.

On Windows x64, extract the whole ZIP and run `K4RMA.exe`. The macOS 12+ app includes Intel and Apple Silicon binaries. Team Developer ID signing, Apple notarization and native Mac testing are pending. Gatekeeper may restrict launch.

| Default key | Action |
| --- | --- |
| A / D or ← / → | Move left / right |
| W / S or ↑ / ↓ | Aim up / down. Press W at the gate to open the selection screen |
| Space | Jump or advance dialogue |
| J | Basic attack |
| L | Sword Wave, then Pierce after personalization |
| Left Shift | Rising Slash |
| K | Guard, then Counter after personalization |
| 1 / 2 / 3, Enter | Select Sword Wave / Rising Slash / Guard, then confirm |
| Esc / O | Pause / open settings from the title or pause screen |
| Hold F | Skip an eligible cinematic |

Movement and combat bindings can be changed in Settings. Follow the on-screen dialogue during training.

After the fourth guardian, the results screen shows your playtime, per-fight times, and technique order. [Watch the 33-second combat trailer](https://trainium.shop/k4rma/assets/combat.mp4)

## Running from source

1. Install **Unity 6000.6.2f1** through Unity Hub and open the repository root as a project.
2. When Unity finishes importing packages and artwork, open `Assets/Scenes/KarmaPrototype.unity` and press Play.
3. To practice a specific encounter, open the Unity **K4RMA** menu, select a guardian, and choose a pattern. The three groups are 검기형 (Sword Wave), 상승베기형 (Rising Slash), and 방어형 (Guard).

## Building

Install Unity Build Support for the target platform. Run the Unity CLI from the repository root. The Web build also requires Python 3 with Pillow and fontTools, and FFmpeg. Make `python` available on Windows, `python3` on macOS or Linux, and `ffmpeg` on all platforms.

```sh
unity build . --target StandaloneWindows64 --execute-method KarmaPrototype.EditorTools.KarmaDesktopBuild.Public --output Builds/Windows/K4RMA.exe
unity build . --target StandaloneOSX --execute-method KarmaPrototype.EditorTools.KarmaDesktopBuild.Public --output Builds/macOS/K4RMA.app
unity build . --target WebGL --execute-method KarmaPrototype.KarmaWebBuild.Run --output Builds/Web
python tools/web/package.py Builds/Web output/web-release
```

For the Windows or macOS presentation build, use `KarmaDesktopBuild.Presentation` as the method on the same class and select a separate output folder. During combat, P takes the current guardian through its defeat and into the next sequence.

## Team and documentation

| Contributor | Work |
| --- | --- |
| 김정민 | Team lead, player, personalization and inheritance systems, story |
| 곽현성 | Sword Wave guardian |
| 김민재 | Guard guardian |
| Azizbek Arzikulov | Rising Slash guardian, transition sound effects, web release |

[Source tree](docs/STRUCTURE.MD) · [Development and release rules](docs/RULES.en.md) · [Contributing](docs/collaboration/CONTRIBUTING.en.md) · [Terms of use](docs/legal/LICENSE.en.md) · [Third-party notices](docs/legal/THIRD_PARTY_NOTICES.en.md)
