# 제3자 자료 및 에셋 출처 고지

[한국어](THIRD_PARTY_NOTICES.md) | [English](THIRD_PARTY_NOTICES.en.md)

> **상태: 감사 진행 전 / 미완료.** 저장소의 모든 자료를 검사하거나 출처와 라이선스를 확정한 문서가 아닙니다. 미기재 항목을 자체 제작 또는 자유 이용 가능 자료라고 해석하면 안 됩니다.

## 확인된 의존성 (기술 구성만 확인)

| 구성요소 | 저장소에서 확인된 버전/위치 | 권리 및 고지 처리 |
| --- | --- | --- |
| Unity Editor | `6000.6.2f1` (README 명시) | Unity 사용 약관 확인. 에디터 자체를 이 저장소 라이선스로 재허락하지 않음 |
| Unity Input System | `com.unity.inputsystem` `1.20.1` | 해당 Unity 패키지에 적용되는 조건 확인 |
| Universal Render Pipeline | `com.unity.render-pipelines.universal` `17.6.0` | 해당 Unity 패키지에 적용되는 조건 확인 |
| 2D Sprite | `com.unity.2d.sprite` `1.0.0` | 해당 Unity 패키지에 적용되는 조건 확인 |
| Unity built-in modules | `Packages/manifest.json` | Unity 제공 조건 확인 |

이 표는 `Packages/manifest.json`과 README의 **기술적 기재만** 확인한 것입니다. 개별 패키지의 라이선스 의무까지 완료 검토했다는 의미가 아닙니다.

## 감사 대상 / 등록부

| 파일·경로 | 원저작자 또는 제공처 | 취득 URL/증빙 | 적용 라이선스/약관 | 공개 저장소 원본 배포 허용? | 빌드 포함 허용? | 상태 |
| --- | --- | --- | --- | --- | --- | --- |
| `Assets/Arts/**` | 미확인 | 미확인 | 미확인 | 미확인 | 미확인 | **검증 필요** |
| 프로젝트 내 폰트/오디오/외부 코드 | 실제 파일별 확인 필요 | 미확인 | 미확인 | 미확인 | 미확인 | **검증 필요** |
| AI 생성·보조 제작 자료 | 실제 제작자·도구별 확인 필요 | 작업 기록 필요 | 도구별 약관 확인 | 미확인 | 미확인 | **검증 필요** |
| `Assets/Audio/Progression/{Wave,Rise,Guard}_{Copy,Falter,Omen}.wav` (9개) | Azizbek이 ElevenLabs Sound Effects로 생성해 제공 | 2026-12-01 원본 WAV 수령 후 도입부·음량·페이드 편집 | 생성 계정에 적용되는 ElevenLabs 이용약관 | 미확인 | 미확인 | 생성 출처 기록 |
| `Assets/Arts/Resources/UI/K4RMAStartup.png` | 팀이 OpenAI ImageGen으로 생성 | 2026-11-29 K4RMA 시작 화면용 달밤 수련장 이미지 생성 | 생성 계정에 적용되는 OpenAI 이용약관 | 미확인 | 미확인 | 생성 출처 기록 |

## 자료 추가 시 필수 절차

1. 파일/디렉터리와 제작자·제공처·원본 URL, 구매·다운로드·생성 근거를 기록합니다.
2. 라이선스 원문 및 버전, 저작자 표시, 수정 표시, 재배포, 상업 이용, 소스 공개 여부를 확인합니다.
3. **공개 Git 저장소에 원본이 존재해도 되는지**와 **게임 빌드에 포함 가능한지**를 각각 판단합니다. 두 권한은 다를 수 있습니다.
4. 원본 라이선스 문서 및 저작권 고지가 필요하면 해당 파일을 적합한 위치에 보관·링크합니다. 이 문서는 원문 고지를 대체하지 않습니다.
5. 증명할 수 없다면 포함·배포하지 않고 팀 승인을 요청합니다. 불명확한 항목은 공개 전에 격리하거나 제거합니다.

특히 Unity Asset Store의 에셋은 게임에 포함하는 것과 원본 파일을 공개 저장소에 배포하는 것이 동일한 권한이 아닙니다.

**관련 문서:** [LICENSE.md](LICENSE.md) · [GOVERNANCE.md](../collaboration/GOVERNANCE.md)
