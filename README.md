# ked-launcher

ked의 툴 셋과 플레이어를 한 창에서 **받고 · 갈고 · 실행**하고, **만들고 있는 프로젝트의 이야기를 보이고 트는** 런처다(.NET 10 + Avalonia 12, Windows).

[Studio 오프라인 시험본 제작](docs/SPEC.md#k07-5) · [오프라인 시험본으로 시작하기](docs/GUIDE.md#studio-오프라인-시험본으로-시작하기)

| 툴 | 저장소 | 누가 쓰나 |
|---|---|---|
| Story Director | [ked-story-director](https://github.com/123456789qwaszx/ked-story-director) | 작가 — 대사 · 분기 · 진행 |
| Story Tools | [ked-story-tools](https://github.com/123456789qwaszx/ked-story-tools) | 연출가 — 줄마다의 연출 |
| Player | [ked-presentation-runtime](https://github.com/123456789qwaszx/ked-presentation-runtime) | 모두 — 만든 것을 유니티 없이 본다(`KedPlayer.exe`) |
| Story Assets | [ked-story-assets](https://github.com/123456789qwaszx/ked-story-assets) | 모두 — 인물 · 그림 · 소리를 보고 점검한다(프로젝트 편집 화면의 「에셋 관리」) |

런처는 빌드하지 않는다. 툴 저장소의 CI/CD가 GitHub 릴리스에 올린 zip과 `release.json`을 받아 쓴다.
설치한 도구가 서로 다른 런타임 코어 버전을 요구하면 「도구」에서 차이를 알린다.

## 시작하기

1. [Releases](https://github.com/123456789qwaszx/ked-launcher/releases)에서 zip을 받아 쓸 수 있는 폴더에 푼다(`Program Files`는 아니다).
2. `KedLauncher.exe`를 더블클릭해 프로젝트 목록을 연다.
3. 「새 프로젝트」 또는 Ctrl+N으로 생성 화면을 열고 템플릿을 고른다. 동봉된 템플릿은 프로젝트를 만들 때 자동으로 추가된다.
4. 프로젝트 이름과 저장 위치를 확인하고 「프로젝트 만들기」를 누른다. 템플릿 기본 자료로 작품이 만들어지고 작업 공간이 열린다. [템플릿 탐색 정보 작성법](docs/TEMPLATE-CATALOG.md)

Studio 모듈을 함께 설치한 창에서는 **게임 → 스토리 → 리소스 → 연출 → 배포**를 자유롭게 오간다. 게임 탭은 현재 작업대를 연다. 작품을 바꾸려면 상단 프로젝트 메뉴를 연다. **배포 → 작품 내보내기**에서 파일과 이용 조건을 확인하고 감상용 Windows ZIP을 만든다. 런처를 설치할 때 `export/KedStart.exe`도 함께 푼다.

**[기본 소재](docs/GUIDE.md#기본-소재)**에서 런처에 동봉된 배경과 소리를 먼저 확인하고 필요한 항목을 프로젝트에 추가한다. 배경은 개별 또는 세트로 추가할 수 있다.

**프로젝트 → 프로젝트 리소스**에서 그림과 소리, 사용처와 누락 파일을 확인한다. PNG와 WAV는 끌어 놓거나 **파일 추가…**로 가져온다. 여러 작품에서 쓸 항목은 **보관함에 담기**로 저장하고 **내 자료**에서 다시 꺼낸다. 다른 작품과 패키지, 원고는 [보관함](docs/GUIDE.md#다른-작품에서-자료-가져오기)에서 가져올 수 있다.

[제작 과정](docs/PLATFORM.md) · [Player 템플릿](docs/PLAYER-TEMPLATE.md) · [배포용 ZIP 만들기](docs/DISTRIBUTION.md)

프로젝트를 한 번 누르면 오른쪽에 정보가 표시된다. 두 번 누르거나 Enter를 누르면 작업 공간을 연다. 작품마다 원고는 하나다. 오른쪽 상세에서 게임 화면 설정, 프로젝트 리소스, 검사 및 배포, 템플릿 변경을 연다.

처음 쓰는 편집기는 열 때 설치 여부를 묻는다. **설치** 탭에서 자동 설치를 켜거나 제작 도구를 업데이트한다. 같은 탭에서 Workbench 파일을 검사하고 Template Editor 배포 폴더를 선택해 설치하거나 교체할 수 있다.
설치된 도구는 런처 폴더의 `tools`에 저장된다. 「사용 버전」에서 이전 버전으로 전환할 수 있다. 불필요한 버전은 더보기 메뉴의 「이 버전 삭제…」로 삭제한다.
**프로젝트 리소스 → 캐릭터·배경 설정**에서 화자별 인물과 장면별 배경·음악을 고른다. 보관함에서 에셋을 꺼내고 Story Tools로 연출 초안을 합성할 수 있다.

프로젝트는 뿌리에 `ked-project.json`이 있는 폴더다.

**처음이면 [`docs/GUIDE.md`](docs/GUIDE.md)** — 런처에서 무엇을 누르고, 무엇이 어디에 생기고, 어떻게 보는가.

## 짓기

```bash
dotnet build KedLauncher.sln -c Release
dotnet test KedLauncher.sln -c Release --no-build
```

진짜 릴리스 없이 돌려 보려면 폴더를 릴리스의 자리로 준다 — `KED_LAUNCHER_SOURCE=<폴더>`(`<폴더>/<tool>/v0.1.0/release.json`과 zip. `docs/SPEC.md` §4.3).

## 문서

- [`docs/GUIDE.md`](docs/GUIDE.md) — 처음 쓰는 사람의 안내(런처 · 프로젝트 · 플레이어)
- [`docs/PLAN.md`](docs/PLAN.md) — 무엇을 왜 · 정한 것 · 단계와 지금
- [`docs/SPEC.md`](docs/SPEC.md) — 릴리스의 약속(`release.json`) · 런처의 폴더 · 동작 · 화면 · 시험

### 프로젝트 목록과 작업 공간

기본 실행과 `--manage`는 프로젝트 목록을 엽니다. 작품을 열면 작업 공간 도구 모음이 나타나고, 게임을 실행하면 런처가 최소화됩니다. 도구 모음의 **런처**로 목록을 다시 볼 수 있습니다. **실행 중**인 작품을 다시 열면 기존 창으로 돌아갑니다.

`--workspace`는 외부 Workbench로 직접 시작합니다. 이 경우 마지막 작품이나 [첫 견본](docs/templates/CONTRACT.md#첫-견본-지정)이 자동으로 열릴 수 있습니다. [작업 공간 분리 검토](docs/P06-WORKSPACE.ko.md)

왼쪽 손잡이를 끌어 위치를 바꿉니다. **설정**에서 방향, 단축키, 항상 위에 고정, 작업 공간 배치를 조정합니다.

**스토리**는 프로젝트의 원고를 Director로, **리소스**는 현재 작품을 Assets로, **연출**은 프로젝트의 연출 폴더를 Story Tools로 엽니다. 같은 도구가 실행 중이면 기존 창으로 돌아갑니다. 다른 작품 또는 식별되지 않은 창이 있으면 먼저 그 창을 확인하세요.

### 작업 공간에서 편집하기

**이 대사 고치기**는 게임에서 위치가 수신된 경우에만 사용할 수 있습니다. 이동하기 전에 현재 작품과 원본을 확인합니다. 위치가 확인되지 않으면 **스토리**로 원고를 직접 여세요. 기존 Player 0.6.0 배포본은 현재 대사를 보고하지 않습니다.

Director의 **저장·합성**과 **게임 표시 확인**은 별도 상태입니다. 미리보기 요청에 실패하면 저장 결과를 확인하고 게임을 다시 연결하세요. Studio에서 연 Director가 남아 있을 때 도구 모음을 종료하면 저장 연결을 유지하며 접힙니다. 작업을 저장하고 Director를 닫은 뒤 종료하세요.

**설정 → 단축키**에서 숫자 키 조합을 바꾸거나 해제할 수 있습니다. 기본값은 Ctrl+Shift와 1~7입니다. 순서대로 게임, 이 대사 고치기, 스토리, 리소스, 연출, 런처(직접 실행 시 게임 구성), 설정입니다. 도구 모음과 관리 창에 초점이 있을 때 사용합니다. 문자 입력 칸, 게임과 독립 편집기의 키 입력은 그대로 유지합니다.

프로젝트 행의 **⋯ → 프로젝트 복제…**는 편집 가능한 사본을 만듭니다. 감상용 Windows ZIP은 프로젝트 목록에서 작품을 선택하고 **검사 및 배포…**를 엽니다. 원고가 있으면 배정과 재생 상태를 확인한 뒤 **Windows ZIP 배포…**를 누르세요. [배포 전 확인 사항](docs/DISTRIBUTION.md)을 읽어 주세요.
