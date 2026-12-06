# K4RMA

![K4RMA 제자 로고](docs/screenshots/k4rma-logo.png)

[한국어](README.md) · [English](README.en.md)

**잃어버린 능력이 다음 적의 힘이 된다.** K4RMA는 스승의 가르침을 받은 제자가 수호자와 네 차례 맞서는 싱글플레이 2D 보스러시입니다. 첫 수호자를 쓰러뜨린 뒤 관문에서 검기·상승베기·방어 중 하나를 고유화합니다. 제자의 기술은 변하고, 다음 수호자는 선택한 기술을 계승합니다. 세 기술을 선택하는 순서에 따라 여섯 경로가 생깁니다.

[브라우저에서 플레이](https://trainium.shop/k4rma/play/) · [최신 릴리스 v1.0.1](https://github.com/azizbekdevuz/K4RMA/releases/tag/v1.0.1) · [제작진](https://trainium.shop/k4rma/team/)

![K4RMA 시작 화면에 쓰인 달빛 도장과 제자 로고](website/assets/splash.webp)

## 플레이

키보드가 연결된 노트북이나 데스크톱에서 실행하세요. 시작 화면에서 로딩이 끝나면 아무 키나 누르고, 제목 화면에서 Enter를 누르면 스승과 함께하는 수련이 시작됩니다.

Windows x64용 ZIP은 모두 압축을 풀고 `K4RMA.exe`를 실행하세요. macOS 12 이상용 앱에는 Intel과 Apple Silicon 실행 파일이 함께 들어 있습니다. 팀 Developer ID 서명·Apple 공증과 실제 Mac 실행 검증은 보류 중이므로 Gatekeeper가 실행을 제한할 수 있습니다.

| 기본 키 | 동작 |
| --- | --- |
| A / D 또는 ← / → | 좌우 이동 |
| W / S 또는 ↑ / ↓ | 방향 입력. 관문 앞에서는 W로 선택 화면 열기 |
| Space | 점프 · 대화 진행 |
| J | 기본 공격 |
| L | 검기 · 고유화 후 찌르기 |
| 왼쪽 Shift | 상승베기 |
| K | 방어 · 고유화 후 반격 |
| 1 / 2 / 3, Enter | 검기 / 상승베기 / 방어 선택 후 확정 |
| Esc / O | 일시정지 / 제목·일시정지 화면에서 설정 |
| F 길게 누르기 | 건너뛸 수 있는 연출 넘기기 |

설정에서 이동과 전투 키를 바꿀 수 있습니다. 수련 중에는 화면에 표시되는 대사를 따라 진행하세요.

네 번째 수호자를 쓰러뜨리면 플레이타임, 차전별 전투 시간과 고유화 순서를 확인할 수 있습니다. [33초 전투 영상](https://trainium.shop/k4rma/assets/combat.mp4)

## 소스에서 실행

1. Unity Hub에서 **Unity 6000.6.2f1**을 설치하고 저장소 루트를 프로젝트로 엽니다.
2. 패키지와 아트 임포트가 끝나면 `Assets/Scenes/KarmaPrototype.unity`를 열고 Play를 누릅니다.
3. 특정 수호자를 연습하려면 Unity의 **K4RMA** 메뉴에서 검기형·상승베기형·방어형과 원하는 패턴을 선택합니다.

## 빌드

대상 플랫폼의 Unity Build Support 모듈을 설치하고 저장소 루트에서 Unity CLI를 실행합니다. 웹 빌드에는 Python 3, Pillow, fontTools, FFmpeg가 필요합니다. Windows에서는 `python`, macOS와 Linux에서는 `python3`, 모든 플랫폼에서는 `ffmpeg`가 실행 경로에 있어야 합니다.

```sh
unity build . --target StandaloneWindows64 --execute-method KarmaPrototype.EditorTools.KarmaDesktopBuild.Public --output Builds/Windows/K4RMA.exe
unity build . --target StandaloneOSX --execute-method KarmaPrototype.EditorTools.KarmaDesktopBuild.Public --output Builds/macOS/K4RMA.app
unity build . --target WebGL --execute-method KarmaPrototype.KarmaWebBuild.Run --output Builds/Web
python tools/web/package.py Builds/Web output/web-release
```

발표용 Windows·macOS 빌드는 메서드 이름을 `KarmaDesktopBuild.Presentation`으로 바꾸고 별도 출력 폴더를 사용합니다. 발표용으로 빌드하면 전투 중 P를 눌러 현재 수호자의 쓰러짐과 다음 연출을 시연할 수 있습니다.

## 제작과 문서

| 담당자 | 작업 |
| --- | --- |
| 김정민 | 팀 리드, 플레이어, 고유화와 계승, 이야기 |
| 곽현성 | 검기형 수호자 |
| 김민재 | 방어형 수호자 |
| Azizbek Arzikulov | 상승베기형 수호자, 전환 효과음, 웹 릴리스 |

[파일 구조](docs/STRUCTURE.MD) · [개발 규칙](docs/RULES.MD) · [기여 안내](docs/collaboration/CONTRIBUTING.md) · [사용 조건](docs/legal/LICENSE.md) · [제3자 고지](docs/legal/THIRD_PARTY_NOTICES.md)
