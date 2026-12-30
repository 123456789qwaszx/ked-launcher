# KED Launcher

Windows에서 KED 작품을 만들고 관리합니다. **Launcher**는 작품 목록, 템플릿, 소재, 도구 설치와 배포를 담당합니다. **Workbench**는 한 작품의 게임, 소재 패널, 완본을 한 창에서 보여 줍니다.

[사용 안내](docs/GUIDE.md) · [편집과 동기화](docs/STUDIO-SYNC.ko.md) · [Workbench 개발과 배포](docs/WORKBENCH.ko.md)

## 시작하기

1. [Releases](https://github.com/123456789qwaszx/ked-launcher/releases)에서 zip을 받아 쓰기 가능한 새 폴더에 풉니다.
2. `KedLauncher.exe`를 더블클릭해 프로젝트 목록을 엽니다.
3. 「새 프로젝트」 또는 Ctrl+N으로 생성 화면을 열고 템플릿을 고릅니다. 동봉된 템플릿은 프로젝트를 만들 때 자동으로 추가됩니다.
4. 프로젝트 이름과 저장 위치를 확인하고 「프로젝트 만들기」를 누릅니다. 템플릿 기본 자료로 작품이 만들어지고 작업 공간이 열립니다. [템플릿 탐색 정보 작성법](docs/TEMPLATE-CATALOG.md)

## 작품 편집하기

기본 실행과 `--manage`는 프로젝트 목록을 엽니다. `--workspace`로 바로 시작하면 최근 작품이나 [첫 견본](docs/templates/CONTRACT.md#첫-견본-지정)이 열릴 수 있습니다.

| Workbench에서 | 역할과 저장 시점 |
|---|---|
| **스토리** | [Story Director](https://github.com/123456789qwaszx/ked-story-director) 창에서 대사·화자·구조를 편집하고 Ctrl+S로 저장합니다. |
| **연출 편집** | Workbench의 무대와 도프시트, 완본에서 편집합니다. 완본 **직접 편집**에서 `s1.` 또는 **Ctrl+Space**로 명령을 선택합니다. 숫자를 클릭해 [슬라이더로 조절](docs/GUIDE.md#완본에서-명령을-완성하고-숫자-조절하기)하고, 표정과 배경은 클릭해 [썸네일에서 선택](docs/GUIDE.md#완본에서-그림-고르기)합니다. 이징 이름을 클릭해 [곡선을 비교](docs/GUIDE.md#완본에서-이징-곡선-고르기)합니다. BGM·효과음·보이스는 [미리 듣고 선택](docs/GUIDE.md#완본에서-오디오-미리-듣고-고르기)합니다. **F2**로 전체 명령 목록을 엽니다. |
| **소재 목록** | 무대 아래에서 파일을 추가하거나 소재를 우클릭해 교체합니다. [Story Assets](https://github.com/123456789qwaszx/ked-story-assets)의 **출처와 저장본 사용처**에서 저장된 대본과 템플릿, 이모지, 모션의 참조를 확인합니다. 하단 **오디오**에서 WAV를 미리 듣고 **사용처**에서 완본의 해당 줄로 이동합니다. |
| **완본** | 대사와 명령을 함께 확인합니다. **직접 편집** 중에는 연결된 Director가 읽기 전용입니다. 저장한 뒤 **편집 완료**를 눌러 원본을 다시 읽히고 편집권을 돌려줍니다. |
| **편집 무대** | [대사와 앵커를 선택](docs/STUDIO-TIMELINE.ko.md)해 화면을 확인합니다. 아래 왼쪽의 소재를 오른쪽 객체에 배정한 뒤 객체를 무대로 끌어와 연출합니다. |

연결된 Director에서 작성 중인 대사도 완본에 표시됩니다. [저장과 합성](docs/DIRECTOR-COMPOSITION.ko.md)은 Workbench가 담당합니다. 게임에서 확인하려면 입력을 확정하고 저장한 뒤 런처의 **게임 실행**을 누르세요.

## 프로젝트 관리와 배포

프로젝트를 한 번 누르면 오른쪽에 상세 정보가 표시됩니다. 두 번 누르거나 Enter를 누르면 작업 공간을 엽니다. 작품마다 원고는 하나입니다.

- **소재 폴더**에서 동봉된 그림과 소리를 확인합니다. [프로젝트 리소스](docs/GUIDE.md#프로젝트-리소스)에서 PNG와 WAV를 추가하고 사용처와 누락 파일을 점검합니다. 여러 작품에서 쓸 항목은 **보관함에 담기**로 저장하고 **내 자료**에서 꺼냅니다.
- **프로젝트 리소스 → 캐릭터·배경 설정**에서 화자별 인물과 장면별 배경·음악을 선택합니다. [보관함](docs/GUIDE.md#다른-작품에서-자료-가져오기)의 자료로 연출 초안을 만들 수도 있습니다.
- **설치**에서 첫 사용 시 자동 설치, 도구 업데이트와 사용 버전, Workbench 파일 검사, Template Editor 설치를 관리합니다. Director는 런처 폴더의 `tools`에 저장됩니다.

**⋯ → 프로젝트 복제…**는 편집 가능한 작품 사본을 만듭니다. **검사 및 배포…**는 감상용 Windows ZIP을 만듭니다. 설치할 때 `export/KedStart.exe`를 함께 풉니다.

## 개발 빌드와 검증

```bash
dotnet build KedLauncher.sln -c Release
dotnet test KedLauncher.sln -c Release --no-build
```

로컬 릴리스 폴더를 쓰려면 다음 환경 변수를 지정합니다. `KED_LAUNCHER_SOURCE=<폴더>`(`<폴더>/<tool>/v0.1.0/release.json`과 zip. `docs/SPEC.md` §4.3).

Windows x64에서 .NET 10 SDK와 PowerShell 7을 사용합니다. Release 빌드에 포함할 Workbench는 [고정 버전](workbench.lock.json)과 동일한 소스로 준비합니다.

```powershell
./Prepare-Workbench.ps1 -Source ../ked-workbench -Destination ./artifacts/preview/workbench -Pinned
dotnet publish src/Kl.App -c Release -o ./artifacts/preview
```

위 두 명령은 Launcher와 Workbench를 준비합니다. 실제 편집과 배포 검증에는 템플릿, 호환 편집기, 소재 및 내보내기 파일도 필요합니다.

[릴리스 명세 및 설계 이력](docs/SPEC.md) · [이전 계획](docs/PLAN.md) · [제작 과정](docs/PLATFORM.md) · [Player 템플릿](docs/PLAYER-TEMPLATE.md) · [배포용 ZIP 만들기](docs/DISTRIBUTION.md)
