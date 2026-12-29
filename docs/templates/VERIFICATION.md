# 게임 템플릿 구현 및 검증 기록

## LT03 · 첫 실행과 관리창

2026-12-23 Windows x64에서 Launcher 0.9.1 로컬 빌드와 Classic 0.7.2 「여름 주파수」를 확인했다. 단독본과 첫 실행 시험용 동봉본은 `artifacts/LT03/`에 두었다. 동봉본에는 [첫 견본 설정](CONTRACT.md#첫-견본-지정)과 Classic 설치본을 넣었다. 편집 도구와 사용자 상태 파일은 포함하지 않았다. 공개 릴리스나 오프라인 도구 조립기는 변경하지 않았다.

| 시험 ZIP | SHA-256 |
|---|---|
| `ked-launcher-v0.9.1-LT03-win-x64.zip` | `7725ed595516441da2f2d675ae7e1a6851c3be4c8890ae0597c1f3014d209ba3` |
| `ked-launcher-LT03-classic-0.7.2-win-x64.zip` | `1233f94e0897885513e9a77e364a05fc6c756701b64bb6958f7fba45b7fe779b` |

- `dotnet test KedLauncher.sln -c Release -m:1` 기본 구성에서 Core 404건과 App 77건이 통과했다. Avalonia 헤드리스 화면에서 빈 설치, 정상 설치 한 개와 여러 개, 공용 Player 공존, 손상된 설치만 있는 경우와 정상본이 섞인 경우, 최근 작품 누락, 상태 파일 손상, 작품 선택과 복구, `--manage`를 확인했다. ZIP 가져오기와 목록 갱신에서 Player가 시작되지 않았다.
- 시험 ZIP 2개의 모든 항목을 원본과 대조했다. Classic을 새로 설치한 폴더와 동봉 ZIP을 새로 푼 폴더에서 각각 Kl.Core 시험 프로그램으로 시작 대상을 판정하고 실제 Unity Player를 배치 모드로 실행했다. `summer_frequency`에 `studioHome`을 요청했고 200ms 간격으로 홈 응답을 10회 확인했다. 이 동안 대사가 시작되지 않았다. 종료 후 임시 사본이 정리됐고 최근 작품은 비어 있었다. 재실행 판정은 `ChooseSample`이었다.
- 화면 검사는 Avalonia 헤드리스 렌더링으로 진행했다. 배포된 실행 파일을 직접 더블클릭해 Unity 창과 함께 보는 검수는 포함하지 않았다. 체험에서 편집 사본으로 전환하는 도구 모음 동작과 임시 작품 표시명은 LT04에 남겨 두었다.

## LT01·LT02 · Classic 0.7.2 여름 주파수

2026-12-23 Windows x64 로컬 검수. Launcher `6afdc95`, Classic `a4e6d5c`, 공용 런타임 `c800117d`에 이번 작업본 변경을 적용했다. Launcher 0.9.1은 이 조합을 검수한 로컬 빌드 번호다. 정식 릴리스는 게시하지 않았다.

| 대상 | SHA-256 |
|---|---|
| 설치 ZIP 내부 `ked-template.json` 원문 | `826828dbff918c9e964d018e0c7369297e80ea48d30233786dee38da9039acf1` |
| `ked-template-classic-v0.7.2-win-x64.zip` | `68147b19c3f18d438ec0da2d40103df450311ba241a2cb25a6e9fcd36405cd10` |
| `ked-launcher-v0.9.1-win-x64.zip` | `62f5d7bcdd06f75f16c1bfa5ae06bf58de6523f3a89692f57f1b033a044b6a0b` |

변경 전 조립기의 소스 검사 결과는 0.7.1 모래 시장이었다. 합성 대본 밖의 자료를 추가한 작은 Classic 시험 작품은 기본·추가 모드 모두 누락으로 실패했다. 수정 후 두 모드에서 감상·엔딩 설정, 로고, 타이틀 음악, 대본에 없는 배경·곡, 하위 폴더의 곡 표지까지 확인했다. 표지와 곡을 검토 후 교체하면 재검사를 요구한다. 선택 자료의 잘못된 참조는 설치와 게임 시작을 허용하고 배포에서 파일과 키를 알린다.

Unity 6000.3.16f1에서 격리한 작업 사본으로 배포용과 검수용 Player를 각각 빌드했다. 소스 검사와 설치 명세가 모두 `summer_frequency`를 지정한다. 두 폴더 각각의 game 6개, assets 9개와 stories 7개가 저장소 원본과 일치했다. 설치 ZIP을 다시 풀고 다음 동작을 확인했다.

- 배포용 Player에서 Studio 홈, 배포 홈, 직접 이야기 시작과 충돌하는 배포 요청 거절, 구형 타이틀과 이야기 진입을 확인했다. `sf01_004`의 배경은 `booth_listen`, BGM은 `shore`다. 누적 서술 다음 줄 `sf01_005`에서 대화창 적용·거절·복원과 본문 교체를 확인했다.
- 검수용 Player에서 타이틀·저장·불러오기·대화창 두 화면비·분기·엔딩·앨범·후일담을 포함해 18장을 캡처했다. 006 → 007~009 또는 010~012 → 013~017 두 경로를 모두 확인했다. 별도 모래 시장 사본으로 마루, 신뢰도, 조건과 카메라 변화를 확인했다.
- 현재 작업본과 과거 `219d4a1`에서 각각 TCP 시험 보고 10건을 확인했다. 실제 설치 ZIP의 설치·배포 검사는 최신 작업본의 TemplateCheck에서 수행했다. Launcher Core 390건, App 66건, Classic PlayerRuntime 141건이 통과했다.
- 공용 조립기 테스트 4건도 통과했다. 별도 회귀 검사에서는 실행 파일을 시험용 데이터로 대체하고 실제 Cycle 견본을 사용했다. 견본과 Starter에서 기본·추가 모드 모두 11개 에피소드, 36줄과 원본 일치 26개를 확인했다.

| TemplateCheck | 기본 수집 | 추가 수집 |
|---|---|---|
| 견본 사본 | 15/15 일치 | 15/15 일치 |
| Starter 사본 | 15/15 일치 | 15/15 일치 |

각 ZIP의 `start.json`에서 edition을 읽고 `Content/<edition>/`의 파일마다 설치 명세에 기록된 해당 원본의 SHA-256을 대조했다. 필수 경로 15개는 이 견본의 독립된 시험 목록이다. 이용 조건을 직접 확인하라는 경고는 유지된다. 실제 Player 로그에는 감상·장 종료 패널의 기존 글자 연결 경고가 있다. 별도 PC에서 감상자용 ZIP을 실행하는 검수와 런처의 체험 사본 이름 변경은 이후 단계에 남아 있다.

## GE06과 GE07 · Classic 0.7.1

Launcher `b110bb6`에서 시작해 Classic `982816b`과 공통 런타임 `0cd582e`의 dev 소스를 대조했다. Cycle `1998fb6`은 장면을 보고하며 대화 편집은 지원하지 않는다.

- Classic의 PlayerRuntime 84건과 LauncherInterop의 실제 TCP 보고 10건을 확인했다. 같은 줄에서의 장면 갱신, 4096바이트를 넘는 보고와 PNG 거절을 포함한다.
- Avalonia 창에서 Classic 견본 작품을 만들고 여백 104와 본문 36으로 편집했다. Linux 시험 프로세스에 Player의 실행 인수 판독기, 설정 판독기, Studio 송신기를 연결했다. 화면 표시 시점과 장면 데이터는 시험 입력을 사용했다. 홈 대기, 보호 미리보기, 거절된 그림 교체, 재실행, 사본과 별도 작품의 독립성을 확인했다. ZIP을 다른 경로에 풀고 Linux용 KedStart로 같은 설정 지문과 편집 연결 없는 distributionHome을 확인했다.
- GE07 실물 수락은 보류한다. Unity Windows 설치 ZIP과 별도 ked-template.sha256이 필요하다. Windows에서 실제 대화창의 적용·원복, 16:9와 21:9 화면, 기존 슬롯 보존, 제작 도구 없는 PC의 배포본을 확인한다. 시험 프로세스는 공급하지 않는다.

## GE00~GE04 · Launcher

원격 dev b7ca472와 미병합 릴리스 워크플로를 확인하고 로컬 L09를 이어서 구현했다. 두 게임과 공통 런타임의 기준은 [Player 인계](PLAYER-GE03.ko.md)에 기록했다. 템플릿 저장소와 기존 작품은 수정하지 않았다.

- 실제 관리 창과 편집 페이지를 Avalonia Headless와 Skia로 1280×800, 1008×620에 렌더링했다. Classic의 견본, 대화창과 이름표를 별도 시험 폴더에서 세대 1 명세로 묶었다. 관리 창에서 진입하고 수정·저장·복귀·재진입을 확인했다. Unity 캡처는 남아 있다.
- R11은 설치 명세 검사, 여백 드래그와 취소, 숫자 검증, PNG 교체, 본문만 복원, 실행 취소와 다시 실행, 저장, 작품 복제와 배포 ZIP의 참조 검사까지 확인했다. 공통 예시의 손상된 그림은 거절했다. 실제 Windows Player의 적용과 원복은 GE05 공급 뒤에 확인한다.
- 기존 표시 채널에서 TCP 대역을 사용해 장면 순서, 스탯과 조건, 다른 PID와 설정 지문, 거절 후 재시작과 배포 보류를 검사했다. 연출 도구의 새 프로세스 인수를 확인했다. 열린 도구의 locate는 별도 지원이 필요하다.

### 오프라인 조립

게시 폴더에 단일 파일로 빌드한 KedLauncher.exe, tools.json, export/KedStart.exe, BasicMaterials 및 런처와 함께 고정한 workbench 폴더를 준비한다. 공급 폴더의 ked-story-director 아래에는 내장 합성 지원 버전(0.14.2 이상)의 release.json과 Windows ZIP을 둔다. Director 배포자가 제공한 release.json의 SHA-256을 별도로 전달한다. 공급 폴더 루트에는 ked-story-assets/src/Sa.App/Fonts/Pretendard-LICENSE.txt를 복사한다. 생성기는 Workbench 버전과 파일 지문, Director 메타데이터와 ZIP, 글꼴 고지를 검사한다.

~~~text
dotnet run -c Release --project tests/TemplateCheck -- --offline 게시폴더 공급폴더 새파일.zip Director메타데이터지문 Classic.zip Classic지문 Cycle.zip Cycle지문
~~~

마지막 네 인수를 생략하면 게임 템플릿을 설치하지 않는다. 포함할 때는 각 템플릿의 ked-template.sha256에 적힌 값을 쓴다. 오프라인 묶음에는 Workbench와 Director가 들어가며 별도 연출 및 리소스 편집기를 설치하지 않는다. `studio/offline` 표시가 있는 설치본은 네트워크 업데이트를 조회하지 않는다. `KED_LAUNCHER_SOURCE`로 지정한 로컬 공급 폴더가 우선한다.

## L09

Launcher `dev`의 `b7ca472`에서 시작했다. 미병합 `release/studio-v0.8.2`의 릴리스 워크플로는 가져오지 않았다. Classic `395a1cab`, Cycle `a1812c56`, 공통 런타임 `a8688373`의 dev 소스를 대조했다. 아래 L01~L08의 공급 대기 및 기능 표기는 당시 기준이다.

- .NET 10 Release 기본 구성에서 Core 365건과 App 64건, 별도 `-p:K05Modules=true` 구성에서 App 81건을 통과했다. 두 App 구성에는 같은 시험이 포함된다.
- 실제 Avalonia 화면을 헤드리스로 렌더링했다. 표지 없는 두 게임 목록과 420폭 생성·복구, 400×440 버전 관리, 한글·공백 경로, Esc 및 초점 복귀, 설치 지문 불일치, 손상된 선택, 두 번 실행 방지를 확인했다. 상하 배치는 단일 작업 영역의 크기·배율별 계산 및 복원 시험으로 확인했다.
- 공통 런타임의 포장 스크립트에 시험용 Player 파일을 넣어 ZIP을 만들었다. 실행 파일 형식 검사는 이 대역 생성 과정에서만 생략했다. Launcher 설치기의 명세 원문 지문 및 개별 파일 검사는 그대로 적용했다. 새 Windows x64 KedStart로 TemplateCheck를 실행하여 두 제품의 `Starter/`와 `sample-project/` 각각을 복제하고 배포 ZIP을 만들었다.

| 0.7.0 견본 | 이야기 | 에피소드 | 대사 | 재생 자료 |
|---|---|---:|---:|---:|
| Classic 모래 시장 | `dune_bazaar` | 8 | 92 | 153 |
| Cycle 사흘의 책갈피 | `cycle` | 11 | 36 | 26 |

추가 연동 시험에서는 임시 .NET 프로그램에 공통 런타임의 `TemplateLaunch`, `PlayerRequestFile`, `StudioDisplay`를 직접 연결했다. 두 작품에서 Launcher가 작성한 시작 인수와 요청 파일을 읽고 로컬 TCP로 표시 응답을 교환했다. 홈, 창 복귀, 줄 미리보기, 화면 문구 교체의 `edit+1`, 시간 이동, 인물 표시를 확인했다. 이동한 배포본의 `distributionHome` 인수와 Studio 실행의 저장 경로 계산 결과도 대조했다. 두 게임의 현행 명세에는 `story`와 `line` 직행이 없다.

**남은 실기** — 프로세스, 잠금, 화면 표시와 본문 적용을 시험 대역으로 구동했다. Windows Unity 화면, 실제 창 전환과 한글 입력, 원고 저장·합성 후 재표시, 저장 슬롯 복원, Cycle 정산, 별도 PC 오프라인 실행은 R06~R10·R12에서 확인한다. 이번 연동 시험에서 템플릿 저장소의 수정이 필요한 문제는 재현되지 않았다.

## L01~L08 당시 기준

Launcher의 로컬 설치·작품 생성·실행 요청·편집 응답·ZIP 내보내기는 시험 패키지로 검증했다. Classic과 Cycle의 새 Windows 빌드가 아직 없어 실제 게임 화면, 저장 보존과 오프라인 플레이 수락은 보류한다. [공통 규격](CONTRACT.md)은 Launcher에서 구현한 제안이다. [Player 인수인계](PLAYER-HANDOFF.md)에 제작 요청과 수락 절차를 모았다.

## 기준과 변경 위치

| 저장소 | 확인한 브랜치와 커밋 |
|---|---|
| ked-launcher | dev 72d9cdb(v0.8.2)에서 시작했다. 8b63d55 조사·규격, 3aecc4e 판독·설치·작품, e9cbcfc 실행·배포, 999dd43 공통 판독·통합 검증 순이다. |
| ked-template-classic, ked-template-cycle, ked-presentation-runtime | feat/t04-02b-4d-save-controls의 0b5553c, 9365973, 2c156a3 |
| UIPresentationFlow | feat/t04-02b-1-novel-ui 273aa92 |
| ked-progression-runtime, ked-command-executor | dev 6157c86, 6093130 |
| ked-story-director, ked-story-tools, ked-story-assets | dev a89193f, 3e91cfa, 0659655 |

단계별 주요 파일은 아래와 같다. 전체 변경 목록은 Launcher에서 `git diff --name-status 72d9cdb HEAD`로 확인한다. 다른 저장소의 추적 파일과 사용자 설치본은 변경하지 않았다.

- L01~L03은 [Launcher 흐름](L01-launcher-current.md), [공급 상태 대조표](L02-player-matrix.md), 공통 규격, 인수인계와 [정상·거절 예시](../../tests/fixtures/templates/README.md)에 담았다. PLAN, GUIDE, SPEC, PLAYER-TEMPLATE, DISTRIBUTION에도 반영했다.
- L04~L06은 Kl.Core의 TemplatePackage, TemplateBinding, TemplateStore, LauncherSession.Templates, LauncherSession.ProjectCopy와 PlayerTemplate에서 처리한다. 상품 ID와 판, 명세 원문 지문을 고정한다. 견본 체험은 임시 사본을 연다. 작품을 복제하면 작품과 대상 ID를 새로 만든다.
- L07은 Kl.Core의 ProjectPlayback, PlayerLink, ReadingChannel, ToolRunner, LauncherSession.Reading과 Kl.App의 MainWindow.Templates, Projects, Players, Game, Reading, Workbench 및 CompanionWindow.Projects에 연결했다. 지원하지 않는 요청을 중단한다. 실행 요청, 표시 확인, 원고 저장은 별도 결과다.
- L08은 LauncherSession.Distribution, GameStart와 Kl.Start.csproj에 반영했다. 새 배포는 대상 홈을 열고 구형 시작 파일은 기존 실행 인수를 유지한다. 재배포해도 작품과 대상 ID는 같다.
- 시험은 TemplateContractTests, TemplateIntegrationTests, TemplateWindowTests에 추가했다. tests/TemplateCheck는 별도 검사 도구다.

## 실행 방법

Windows x64 시험 빌드의 세 파일을 빈 폴더에 함께 푼다. KedLauncher.exe와 tools.json은 루트에, KedStart.exe는 export 아래에 둔다. 시작 프로그램은 작품 내보내기에 사용한다. 시험 빌드에는 게임과 별도 편집 모듈이 없다.

1. KedLauncher.exe를 실행해 **게임 구성 → 게임 템플릿**을 연다. 작품이 열려 있으면 프로젝트 목록으로 돌아간다. 관리 창을 직접 열 때는 `KedLauncher.exe --manage`를 사용한다.
2. 신뢰하는 로컬 패키지를 **폴더 가져오기** 또는 **ZIP 가져오기**로 설치한다. 직접 가져온 파일은 공급자 신원을 인증하지 않는다. 동봉·카탈로그 공급자는 같은 InstallTemplate에 별도로 얻은 expectedFingerprint를 전달해야 한다. 온라인 공급과 동봉본은 아직 제공하지 않는다.
3. **견본 플레이**를 확인한 뒤 **이 템플릿으로 만들기**에서 **새 작품 만들기** 또는 **견본 사본 만들기**를 누른다. **만든 뒤 게임 열기**를 켜면 Studio 홈을 요청한다. 편집본을 **작품 내보내기**에서 검사하고 ZIP을 만든다. 다른 게임 규칙을 원하면 별도 작품을 만든다.
4. 실제 패키지가 오면 [인수인계의 명령](PLAYER-HANDOFF.md)으로 명세 지문을 대조하고 두 사본의 배포를 검사한다. 예시 파일의 EXE 바이트는 단위 시험용이다.

## 자동 시험과 게시

Linux x64, .NET SDK 10.0.405에서 실행했다. Windows x64 파일은 교차 빌드했다. 표의 부분 집합과 다른 구성은 기본 솔루션 합계에 더하지 않는다.

| 대상 | 통과 | 실패 | 건너뜀 |
|---|---:|---:|---:|
| 변경 전 솔루션 | 391 | 0 | 0 |
| 최종 솔루션 Core 359 + App 61 | 420 | 0 | 0 |
| 지시서의 기존 Core 필터 | 119 | 0 | 0 |
| 이름에 Template이 있는 Core 시험 | 32 | 0 | 0 |
| App 단독 | 61 | 0 | 0 |
| App K05Modules 별도 구성, 시험 공개 키 사용 | 78 | 0 | 0 |
| Avalonia 템플릿 창 캡처 | 2 | 0 | 0 |
| Classic PlayerRuntime | 50 | 0 | 0 |
| Classic SaveLifecycle | 20 | 0 | 0 |

복원과 Release 빌드가 성공했다. 빌드 경고와 오류는 각각 0건이다. 두 게시 명령은 산출물 경로만 예시로 바꿨다. K05Modules 구성에는 별도 공개 키가 필요하다. 아래 기본 게시에는 포함하지 않는다.

```powershell
dotnet restore KedLauncher.sln
dotnet build KedLauncher.sln --configuration Release --no-restore
dotnet test KedLauncher.sln -c Release --no-build
dotnet test tests/Kl.Core.Tests -c Release --no-build --filter "FullyQualifiedName~PlayerTemplateTests|FullyQualifiedName~ProjectPlaybackTests|FullyQualifiedName~ProjectSessionTests|FullyQualifiedName~DistributionTests|FullyQualifiedName~ToolInstallerTests"
dotnet test tests/Kl.Core.Tests -c Release --no-restore --filter FullyQualifiedName~Template
dotnet test tests/Kl.App.Tests -c Release
dotnet test tests/Kl.App.Tests -c Release -p:K05Modules=true
dotnet publish src/Kl.App/Kl.App.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
dotnet publish src/Kl.Start/Kl.Start.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:PublishTrimmed=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish/export
```

Classic 루트에서 `dotnet test tests/PlayerRuntime -c Release`와 `dotnet run --project tests/SaveLifecycle -c Release`를 실행했다. Cycle 루트에서 `dotnet run --project tests/CycleSmoke -c Release`를 실행했다. 37개 경로가 모두 일치했다. 함께 12개, 혼자 25개다. 파일 복원·슬롯·보상 1회·쓰기 실패 후 재시도도 통과했다. 실제 UI와 선택 입력은 대역을 사용했다.

### 실데이터와 대역의 경계

- TemplateCheck는 Classic 실제 견본에 시험 Player를 붙인 폴더를 읽었다. 별도 Starter가 없어 견본을 복제했다. 사본당 8에피소드, 92줄, 재생 자료 153개다. 이용 조건 검토 경고가 남는다.
- Cycle은 실제 일정 9행과 그래프 8개에 시험 원고·Yarn 및 시험 Player를 붙인 ZIP을 읽었다. 사본당 11줄, 재생 자료 17개다. 원고와 이용 조건 검토 경고가 남는다. 두 패키지 모두 견본과 시작 작품의 ZIP 생성까지 확인했다.
- 별도 임시 시험에서 Linux용 KedStart를 게시하고 두 작품 ZIP을 새 경로에 풀어 각각 두 번 실행했다. 자식 대역 프로세스 4회 모두 distributionHome, 동일 작품·대상 ID, 전역 등록 생략과 편집 포트 부재를 확인했다. Windows 실행 횟수와 Unity 실기 횟수는 각각 0회다.
- KL_RENDER_DIR를 지정하고 App 시험의 TemplatesFromConfigurationImportAndOpenAnIndependentCopy를 실행해 420px Cycle, 640px Classic 창과 도구 모음을 캡처했다. 단일 모니터 상하 배치와 공간 부족 거절은 CompanionLayoutTests의 VerticalWorkspaceFitsGameAboveEditorAndRoundTrips, VerticalWorkspaceRefusesToOverlapWhenScreenIsTooSmall로 확인했다. Windows 게임·편집기 두 창을 실제로 배치한 캡처는 실행 환경과 빌드가 없어 미실시다.

## 수락 항목별 결과

R01~R05는 Launcher 범위에서 통과했다. R06~R10과 R12의 실기 6개는 미실시다. R11의 최신 진행은 위 GE00~GE04 기록을 따른다. 자동 시험의 건너뜀 수와 분리한다.

| ID | 확인한 내용 | 남은 확인 |
|---|---|---|
| R01 | 기본판·고정판·수동 외부 연결 및 기존 인수 회귀 통과 | 기존 배포 파일의 동작은 바뀌지 않는다. |
| R02 | 같은 이름과 바이트의 EXE를 가진 두 패키지에서 서로 다른 설치 경로와 게임 데이터를 선택했다. | 실물의 홈과 PID 대조는 R06에서 확인한다. |
| R03 | 누락·손상·중복·링크·이탈·지문 불일치 및 고정판 누락을 거절했다. | 손상 시 원래 판을 다시 가져온다. |
| R04 | 취소, 공간 부족 주입, 중단 잔여물 복구, 실행 중 제거 거절과 병렬 업데이트를 확인했다. | 실제 설치본 사용 시험은 별도다. |
| R05 | A 수정 후 B와 원본을 유지했다. 다른 이름으로 저장한 사본에도 새 ID를 부여했다. | 없음 |
| R06 | 실제 루프백 TCP에서 대역의 PID·잠금·요청·리비전을 대조했다. 대역 편집 도구로 같은 줄의 저장·합성·표시 요청과 ZIP 반영을 확인했다. | Unity 화면과 독립 도구 연결은 미확인이다. |
| R07 | 보호된 요청별 인수와 미지원 시 실행 금지를 확인했다. | Player의 회차·슬롯·해금·읽음·일정·스탯 전후 비교가 필요하다. |
| R08 | V01 회귀를 먼저 작성했다. 두 게임 모두 초기 내보내기에서 실패했고 수정 후 /2 홈에 --story가 없음을 확인했다. /1은 유지했다. | 홈 15초 대기, 설정, 새 게임 취소, 이어하기와 슬롯 복구가 필요하다. |
| R09 | V02에서 재배포 edition 변경과 영구 ID 유지, 별도 작품 분리를 확인했다. | Classic 경로 기반 저장에서의 이동·이행과 Player 복원은 미확인이다. |
| R10 | CycleSmoke에서 진행 중 복귀와 완료 정산 1회를 확인했다. | Unity에서 두 시점에 종료 후 복귀를 확인한다. |
| R11 | GE04에서 대화 편집과 설정·PNG 배포 경계를 검사했다. | Unity 실제 표시·원복·울트라와이드 검증은 남아 있다. |
| R12 | Windows x64 Launcher와 KedStart를 게시했다. Linux 대역 실행 4회가 통과했다. | 제작 도구 없는 Windows PC에서 두 게임의 오프라인 분기·엔딩·재개가 필요하다. |

## 첫 통합을 막는 사항과 다음 순서

1. **L07**에서 두 게임의 실제 Windows 패키지, manifest 원문 지문, 견본·Starter와 표시 v2 응답을 받는다. 클릭 직후 실행 요청만 있고 home 보고가 오지 않으면 화면 확인에 실패한 것이다.
2. **L07 독립 도구**는 코드 조사에서 공용 player.txt 사용을 확인했다. A를 전역 등록하고 B로 고정한 작품의 게임을 닫은 뒤 독립 도구 자체 재생을 누른다. A가 실행되면 실패다. 해당 도구가 Studio로 위임하거나 중단하도록 [재현 절차](PLAYER-HANDOFF.md)를 전달한다. 다른 저장소는 수정하지 않았다.
3. **L08 V01·V02**에서 홈 진입, 저장 이행과 재실행을 실물로 확인한다. --story를 받으면 새 회차를 열 수 있는 기존 Classic과 경로 기반 저장은 구형 Player의 한계로 남는다. 이후 **L09 게임 구성 UX**로 진행한다.
