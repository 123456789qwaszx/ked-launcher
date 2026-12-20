# ked-launcher

ked의 툴 셋과 플레이어를 한 창에서 **받고 · 갈고 · 실행**하고, **만들고 있는 프로젝트의 이야기를 보이고 트는** 런처다(.NET 10 + Avalonia 12, Windows).

[Studio 오프라인 시험본 제작](docs/SPEC.md#k07-5) · [견본 사본으로 시작하기](docs/GUIDE.md#studio-오프라인-시험본으로-시작하기)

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
2. `KedLauncher.exe`를 연다.
3. 왼쪽 「도구」에서 Player와 필요한 편집기를 설치한다.
4. 「프로젝트」에서 「견본 열기」 → 프로젝트 편집 화면의 「미리보기」. 새 작품은 「새 프로젝트」 → 「첫 이야기 만들기」 → 이름 확인 → 「만들고 편집하기」. Story Director가 없으면 「설치 후 열기」를 누른다. 기존 작품은 「폴더 추가」로 연다.

Studio 모듈을 함께 설치한 창에서는 **게임 → 스토리 → 리소스 → 연출 → 배포**를 자유롭게 오간다. 게임 탭은 현재 작업대를 연다. 작품을 바꾸려면 상단 프로젝트 메뉴를 연다. **배포 → 작품 내보내기**에서 파일과 이용 조건을 확인하고 감상용 Windows ZIP을 만든다. 런처를 설치할 때 `export/KedStart.exe`도 함께 푼다.

**보관함 → 파일 가져오기**에서 PNG 그림, WAV 소리와 Story Director 원고를 가져온다. 이미 보관한 자료는 **패키지 열기…**에서 `.kedpack`을 고른다. [이전 자료와 출처 유지](docs/GUIDE.md#이전-자료와-출처-유지)를 참고한다.

[제작 과정](docs/PLATFORM.md) · [Player 템플릿](docs/PLAYER-TEMPLATE.md) · [배포용 ZIP 만들기](docs/DISTRIBUTION.md)

켜면 마지막 프로젝트 편집 화면과 선택한 이야기가 다시 보인다. 목록에서 다른 이야기를 재생해도 작업 대상은 그대로다.
설치된 도구는 런처 폴더의 `tools`에 저장된다. 「사용 버전」에서 이전 버전으로 전환할 수 있다. 불필요한 버전은 더보기 메뉴의 「이 버전 삭제…」로 삭제한다.
프로젝트 편집 화면의 **캐릭터·배경 설정**에서 화자별 인물과 장면별 배경·음악을 고른다. 보관함에서 에셋을 꺼내고 Story Tools로 연출 초안을 합성할 수 있다.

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

### 게임 우선 시작

`KedLauncher --workspace`는 선택한 작품의 타이틀과 작은 도구 모음을 엽니다. 최초 Studio 묶음에서는 작업용 견본 사본을 사용합니다. **게임으로**는 이미 연 게임 창으로 돌아갑니다. 대상 창을 확인하지 못하면 Alt+Tab으로 전환하세요. **관리**에서 작품과 Player를 확인할 수 있습니다. **•••**에서 다음 실행 방식을 정합니다. 명령줄의 `--manage`와 `--classic`은 각각 관리와 기존 화면으로 시작합니다. 설정을 바꾸기 전에는 기존 시작 방식을 유지합니다.

KED 손잡이를 끌어 이동하고 **•••**에서 방향·고정 범위·자동 접기를 바꿉니다. 접힌 도구 모음은 펼치기, 작업 표시줄 또는 재실행으로 찾습니다. 독점 전체 화면에서는 Alt+Tab을 사용하세요. **종료**는 도우미만 닫습니다. **함께 종료**는 Windows에서 Studio가 시작한 창에 정상 종료를 요청합니다. 저장 확인 창이나 응답하지 않는 프로그램은 강제로 닫지 않습니다.

**스토리**는 선택한 이야기의 원고를 Director로, **리소스**는 현재 작품을 Assets로, **연출**은 선택한 이야기 폴더를 Story Tools로 엽니다. 같은 도구가 실행 중이면 기존 창으로 돌아갑니다. 다른 작품 또는 식별되지 않은 창이 있으면 먼저 그 창을 확인하세요.

### 작업 공간에서 편집하기

**이 대사 고치기**는 게임에서 위치가 수신된 경우에만 사용할 수 있습니다. 이동하기 전에 현재 작품과 원본을 확인합니다. 위치가 확인되지 않으면 **스토리**로 원고를 직접 여세요. 기존 Player 0.6.0 배포본은 현재 대사를 보고하지 않습니다.

Director의 **저장·합성**과 **게임 표시 확인**은 별도 상태입니다. 미리보기 요청에 실패하면 저장 결과를 확인하고 게임을 다시 연결하세요. Studio에서 연 Director가 남아 있을 때 도구 모음을 종료하면 저장 연결을 유지하며 접힙니다. 작업을 저장하고 Director를 닫은 뒤 종료하세요.

**••• → 도구 모음 단축키**에서 숫자 키 조합을 바꾸거나 해제할 수 있습니다. 기본값은 Ctrl+Shift와 1~8입니다. 순서대로 게임, 이 대사 고치기, 스토리, 리소스, 연출, 관리, 배치, 접기와 펼치기입니다. 도구 모음과 관리 창에 초점이 있을 때 사용합니다. 문자 입력 칸, 게임과 독립 편집기의 키 입력은 그대로 유지합니다.

작업대에서 **내 작품으로 저장**은 편집 가능한 사본을 만듭니다. **작품 내보내기**는 선택한 이야기 한 편과 Player를 ZIP으로 묶습니다. [배포 전 확인 사항](docs/DISTRIBUTION.md)을 읽어 주세요.
