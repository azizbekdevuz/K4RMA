# Third-Party Notices and Asset Provenance

[한국어](THIRD_PARTY_NOTICES.md) | [English](THIRD_PARTY_NOTICES.en.md)

On December 5, 2026, the team confirmed clearance to distribute the source assets and include them in the Windows, macOS and web builds for this release. The register records the available attribution evidence. Each component retains its original terms.

## Technically verified dependencies

| Component | Version/source in repository | Licensing action |
| --- | --- | --- |
| Unity Editor | `6000.6.2f1` (ProjectSettings/ProjectVersion.txt) | Check Unity terms; the editor is not relicensed here |
| Unity Input System | `com.unity.inputsystem` `1.20.1` | Check the package's applicable terms |
| Universal Render Pipeline | `com.unity.render-pipelines.universal` `17.6.0` | Check the package's applicable terms |
| 2D Sprite | `com.unity.2d.sprite` `1.0.0` | Check the package's applicable terms |
| Unity built-in modules | `Packages/manifest.json` | Check Unity terms |

These versions come from ProjectVersion.txt and `Packages/manifest.json`; no legal-compliance certification of individual packages is implied.

## Asset provenance

| Files/path | Author/provider | Acquisition evidence | License/terms | Attribution record |
| --- | --- | --- | --- | --- |
| `Assets/Arts/**` | Unknown | Unknown | Unknown | Individual sources pending |
| Fonts/audio/external code | Audit each file | Unknown | Unknown | Individual sources pending |
| AI-generated/assisted assets | Audit creators/tools | Work records needed | Check tool terms | Individual sources pending |
| `Assets/Audio/Progression/{Wave,Rise,Guard}_{Copy,Falter,Omen}.wav` (9 files) | Azizbek supplied generations made with ElevenLabs Sound Effects | Original WAVs supplied 2026-12-01; onsets, levels and fades edited for the game | ElevenLabs terms applicable to the generating account | Source recorded |
| `Assets/Arts/Resources/UI/K4RMAStartup.png` | Team-generated with OpenAI ImageGen | Moonlit dojo artwork generated for K4RMA on 2026-11-29 | OpenAI terms applicable to the generating account | Source recorded |

## Website

- **Terminus** by Scott Buckley, edited for the promotional video. [Original track](https://www.scottbuckley.com.au/library/terminus/) · [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)
- [Karma Hangul font notice](../../website/assets/OFL-KarmaHangul.txt) · [Noto Serif KR web font notice](../../website/assets/folio/OFL-folio-serif.txt)
- [GSAP · ScrollTrigger](https://gsap.com/standard-license/)

## Before adding materials

1. Record file path, creator/provider, source URL and acquisition or generation evidence.
2. Verify exact license text/version, attribution, modifications, redistribution, commercial use and public-source rights.
3. **Separately verify permission to publish raw source assets and to embed them in distributed builds.**
4. Preserve required license texts and copyright notices; this summary does not replace them.
5. Quarantine or exclude unverified material until reviewed. Remove unauthorized material before any public release.

Unity Asset Store licenses may permit embedding assets in games while restricting standalone/raw redistribution.

**Related:** [LICENSE.en.md](LICENSE.en.md) · [GOVERNANCE.en.md](../collaboration/GOVERNANCE.en.md)
