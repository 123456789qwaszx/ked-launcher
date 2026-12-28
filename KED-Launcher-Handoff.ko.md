# KED Launcher 인수인계 — 실제 작품 제작으로 사용성 점검하기

> 이전 작업 기록이다. 현재 개발과 검증에는 [편집과 동기화](docs/STUDIO-SYNC.ko.md)와 [Workbench 배포 절차](docs/WORKBENCH.ko.md)를 따른다. 아래 복구 기준과 실행 경로는 작성 당시의 정보다.

2026-12-24 작성 · Windows / PowerShell · 로컬 시험본 0.9.2-preview

> **2026-12-27 정정**  이 문서는 12월 24일 당시의 기록이다. 새 채팅에서는 [12월 27일 인수인계](docs/LAUNCHER-HANDOFF-2026-12-27.ko.md)의 복구 기준과 사용자 결정을 먼저 확인한다. 아래의 실행 경로, 화면 배치와 브랜치 상태는 당시 정보다.

**로컬 커밋**은 저장소의 [작업 규칙](CLAUDE.md)에 따라 단계별로 변경 범위와 테스트 결과를 확인한 뒤 남긴다. 로컬 커밋에 별도 요청을 기다리라는 지시는 철회한다. 원격 푸시, 태그 생성, 릴리스는 사용자의 별도 요청이 있을 때 진행한다.

## 새 채팅에서 시작할 일

사용자는 **런처를 개선하면서 직접 비주얼노벨 한 편을 완성해 보고 싶다.** 첫 실행부터 배포까지 실제로 사용하면서 어디에서 망설이는지, 도구들이 같은 프로젝트를 유지하는지, 편집 결과가 게임에 반영되는지 확인한다.

**첫 점검은 시험본을 평소처럼 실행하고 파란 버튼을 누르는 순간부터 시작한다.** 사용자가 이미 작업 중이면 그 화면부터 이어간다. 미리 모든 조작법을 설명하면 발견하기 어려운 문제가 가려진다. 사용자가 막혔을 때는 당장 필요한 다음 동작을 먼저 알려주고, 왜 화면만 보고 찾기 어려웠는지 함께 기록한다.

12월 24일 당시에는 튜토리얼 콘텐츠 제작도 보류했다.

## 1. 어떤 실행본을 보고 있는지 확인

저장소는 `C:\Users\river\Documents\GitHub\ked-launcher`다. 새 채팅의 작업 디렉터리가 `ked-command-executor`일 수 있다. 아래 명령은 PowerShell에서 실행한다.

### 실제 제작 점검용 통합 시험본

```powershell
Set-Location 'C:\Users\river\Documents\GitHub\ked-launcher'
$studio = Join-Path $PWD.Path 'artifacts\Catalog-Review\KED-Studio-Preview'
& "$studio\KedLauncher.exe"
```

게임 자동 실행 없이 관리 창부터 확인하려면 런처를 종료한 뒤 다음 명령을 사용한다.

```powershell
& "$studio\KedLauncher.exe" --manage
```

| 구성 | 버전 및 용도 |
|---|---|
| Launcher | 0.9.2-preview 로컬 빌드 |
| Classic | 0.7.2, 실제 견본 ‘여름 주파수’와 시작 자료, 게임 실행 파일 포함 |
| Story Director | 0.14.1, 대본과 분기 작성 |
| Story Tools | 0.4.1, 연출 편집과 합성 |
| Story Assets | 0.7.0, 캐릭터와 자료 관리 |
| Cycle | 런처 안에서 진행 방식만 비교 가능. 실제 패키지는 미포함 |

첫 실행을 재현하려면 아래 ZIP을 **새 폴더**에 풀어 실행한다. 기존 시험본의 상태 파일을 지우지 않는다. 작품은 런처와 분리된 전용 폴더에 둔다.

```powershell
Set-Location 'C:\Users\river\Documents\GitHub\ked-launcher'
$zip = '.\artifacts\Catalog-Review\ked-studio-catalog-preview-win-x64.zip'
$fresh = Join-Path $PWD.Path ('artifacts\Catalog-Review\fresh-' + [guid]::NewGuid().ToString('N').Substring(0,8))
Expand-Archive -LiteralPath $zip -DestinationPath $fresh
& "$fresh\KedLauncher.exe"
```

### 소스 수정 후 개발용 실행

```powershell
Set-Location 'C:\Users\river\Documents\GitHub\ked-launcher'
git status -sb
git log -1 --oneline
dotnet run --project src/Kl.App
# 관리 창부터 확인할 때
dotnet run --project src/Kl.App -- --manage
```

- GitHub 정식 배포본은 **0.9.1**이다. 사용자가 다운로드한 단독 ZIP에는 템플릿과 편집기가 없다. ‘게임 가져오기’가 파란 버튼으로 보이면 우선 실행 파일 경로와 버전을 확인한다.
- 개발 빌드, 통합 시험본, 정식 ZIP은 실행 폴더별로 설치 상태와 최근 프로젝트 기록을 관리한다. 소스를 수정해도 기존 시험본 EXE는 자동 갱신되지 않는다. 변경 후 통합 시험이 필요하면 새 폴더에 다시 패키징한다.
- 시험본과 테스트 로그는 Git에 포함되지 않는 로컬 `artifacts` 아래에 있다. 다른 PC나 새 체크아웃에는 없을 수 있다.

## 2. 합의한 제품 방향

- 전문 제작 도구처럼 간결하게 유지한다. 프로젝트 표지 갤러리, 커다란 견본 카드, 홍보 문구, 불필요한 중첩 창은 피한다. **프로젝트·템플릿 탭과 프로젝트별 버전 관리**는 사용자가 선호한다.
- 보관함은 자료 가져오기에 통합했고, 도구 관리는 설정에 두었다. 워크스페이스는 기존 레이아웃을 유지하고 현재 프로젝트·이야기·활성 상태의 표시만 가볍게 다듬는다.
- 런처에서 연 편집기는 같은 프로젝트와 이야기를 기준으로 동작해야 한다. Director를 독립적인 글쓰기·노트 도구로 쓰거나 서로 다른 작품을 별도로 여는 사용 방식도 유지한다.
- **KED 사용법을 가르치는 튜토리얼**, **템플릿의 진행 방식을 확인하는 체험**, **실제 작품을 만드는 시작 자료**를 분리한다. 향후 튜토리얼은 Light.vn처럼 기능별 목차를 가진 하나의 비주얼노벨로 구상했다. 지금은 제작하지 않으며 빈 버튼도 노출하지 않는다.
- Cycle 본체 개발, 공용 UIPresentationFlow, 외부 UI 편집기, LT04 이후 감사 작업은 현재 우선순위 밖이다. 기존 작품이나 과거 버전 호환 작업으로 범위를 넓히지 않는다.

## 3. 이번 로컬 변경 사항

12월 24일 작성 시점의 기준은 `dev` 브랜치의 `d311f6f`였다. 당시 `origin/dev`와 같은 커밋이었으며 그 뒤 작업은 작업 트리에 남아 있었다. 현재 상태는 `git log -1`, `git status --short`, `git diff`로 다시 확인한다. 기존 변경을 초기화하거나 새로 체크아웃하지 않는다.

1. 일반적인 빈 시작 상태의 파란 버튼을 **새 프로젝트**로 바꿨다. Ctrl+N, 프로젝트 화면, 템플릿 탭에서 같은 목록으로 진입한다. 기존 프로젝트 복구와 별도 지정된 오프라인 견본 시작 경로는 남아 있다.
2. 목록에는 이름·용도·태그만 표시한다. 같은 템플릿의 여러 버전은 한 줄로 묶고 상세에서 선택한다. 기존 프로젝트의 고정 버전은 별도의 버전 관리에서만 변경한다.
3. **체험하기**는 런처 안에서 동작하는 짧은 예시다. Classic은 선택에 따른 갈래, Cycle은 사흘간의 일정과 다음 회차를 비교한다. 실제 Player 실행 및 동기화는 설치 후 **견본 실행** 또는 새 프로젝트에서 검증한다.
4. **이 템플릿으로 만들기…**에서 이름과 저장 위치를 정한다. **만들고 편집하기**는 시작 자료를 복사하고 새 프로젝트의 대화창 설정을 연다. **견본 사본 만들기**는 견본을 복사한다. 화면 편집 연습은 체험 화면으로 옮겼다.
5. 외부 템플릿의 소개와 태그를 `ked-template.json`의 `catalog`로 읽도록 확장했다. [명세와 제약](docs/TEMPLATE-CATALOG.md)을 참고한다.

### 아직 해결하지 않은 점

- **Classic 0.7.2의 새 프로젝트에도 예시 대본이 포함된다.** 깨끗한 빈 작품으로 시작하는 흐름은 아직 검증·구현할 과제다. 기존 시작 자료를 임의로 삭제하지 않는다.
- 미설치 상태에서도 내장 체험은 가능하지만 실제 제작에는 설치 패키지가 필요하다. 일반 배포본에서 공식 템플릿을 쉽게 받는 경로와 자동 설치 경험은 추가 검토가 필요하다. 통합본에서만 시험하면 이 문제가 가려진다.
- 템플릿 체험은 진행 방식의 예시이며 설치된 버전별 실제 동작을 보증하지 않는다. 외부 템플릿의 새 실행 규칙이나 배포 자료 수집까지 자동으로 지원하는 것은 아니다.
- 견본 자료에는 이용 조건을 직접 확인해야 하는 항목이 있다. 개인 시험용 묶음으로 준비했으며, 실제 작품 공개 전 원고·이미지·소리 등 사용 자료를 점검한다.

## 4. 실사용 점검 순서

아래는 다음 작업자가 참고할 관찰 항목이다. 사용자가 하려는 작업 순서를 우선한다.

| 단계 | 직접 해 볼 일 | 특히 확인할 점 |
|---|---|---|
| 첫 실행 | 통합본과 설치가 없는 개발 빌드에서 각각 시작 | 무엇을 누를지 명확한가. 새 프로젝트와 기존 폴더 열기를 구별하는가 |
| 탐색 | 목록에서 Classic을 선택하고 체험한 뒤 Cycle과 비교 | 그림 없이 두 방식의 차이를 이해하는가. Esc로 돌아올 때 선택이 보존되는가 |
| 채택 | Classic의 견본을 실행하고 닫은 뒤 새 프로젝트 생성 | 체험, 견본 실행, 견본 사본, 새 프로젝트의 차이가 명확한가. 생성 직후 대화창 설정으로 가는 것이 자연스러운가 |
| 첫 집필 | 같은 작업 공간에서 스토리를 열어 대사 한 줄 변경 | 사용자가 원고 파일을 직접 찾지 않아도 되는가. Ctrl+S 저장·합성 후 F6으로 그 줄부터 재생되는가 |
| 연출·리소스 | 같은 이야기에서 배경이나 인물을 바꾸고 다시 재생 | 게임·모션 경로를 요구하는 고급 창으로 빠지지 않는가. 저장한 연출이 유지되는가 |
| 줄 동기화 | 편집기를 저장한 뒤 게임 창을 활성화하고 여러 줄 진행 | 런처에서 연 두 편집기가 같은 줄을 따라가는가. 입력 중인 원고를 덮지 않는가 |
| 종료·재개 | Story Tools 속성 창을 열고 숨긴 뒤 본창 X로 종료하고 다시 실행 | 자신이 연 프로세스가 남는가. 최근 작품, 이야기, 버전이 유지되는가 |
| 완성·배포 | 짧은 분기와 결말을 만든 후 게임 ZIP을 내보내고 별도 폴더에서 실행 | 수정한 대사, 연출, 자료, 분기와 결말이 최종 게임에도 반영되는가 |

### 이전 사용자 제보를 재검증할 때

- **testProject 줄 동기화**는 런처 0.8.2에서 제보됐다. 스크린샷의 연출 연결 경로는 `C:\Users\river\Downloads\stories\MainStory`였다. 다른 작품에도 같은 이야기 이름이 있었으므로 이름만으로 동일 작품이라고 판단하지 않는다. 프로젝트 루트, 이야기, 실행 경로와 현재 대사 ID를 대조한다.
- 먼저 **설정 → 플레이어의 현재 줄 따라가기**, 같은 런처에서 편집기를 열었는지, 미저장 입력과 포커스, 저장·합성 결과를 확인한다. 활성 창이나 입력 중인 창이 이동을 건너뛰는 것은 의도된 보호 동작이다.
- **Story Tools가 X를 눌러도 남는 문제**는 0.4.1에서 숨은 속성 창의 수명 처리를 수정했다. 재현할 때는 새로 연 프로세스의 PID와 경로를 기록한다. 기존 사용자 프로세스를 일괄 종료하지 않는다.
- 원본 작품과 사용자의 작업 기록을 보존한다. 재현을 위한 쓰기 실험은 별도 프로젝트나 사본에서 진행한다.

### 발견 사항 기록 양식

```text
하려던 작업 / 사용자가 예상한 결과
실행본 경로와 버전 / 템플릿 버전 / 프로젝트와 이야기
누른 버튼과 재현 순서 / 실제 화면 또는 메시지
멈칫한 지점 / 직접 찾아야 했던 정보 / 우회한 동작
판단 근거 / 수정 범위 / 같은 순서로 다시 확인한 결과
```

한 번에 가장 큰 불편 한 가지를 재현하고 수정 전후를 비교한다. 설정 문제로 판명된 경우에도 사용자가 설정을 찾기 어려웠다면 별도 사용성 문제로 남긴다.

## 5. 코드와 검증 자료

| 담당 영역 | 우선 확인할 파일 |
|---|---|
| 시작 상태와 파란 버튼 | [Startup.cs](src/Kl.Core/Startup.cs), `src/Kl.App/CompanionWindow.cs` (당시 경로), [MainWindow.Projects.cs](src/Kl.App/MainWindow.Projects.cs) |
| 목록과 상세, 체험 | [MainWindow.Catalog.cs](src/Kl.App/MainWindow.Catalog.cs), `src/Kl.App/MainWindow.TemplateTrial.cs` (당시 경로) |
| 설치·새 작품·버전 관리 | [MainWindow.Templates.cs](src/Kl.App/MainWindow.Templates.cs), [LauncherSession.Templates.cs](src/Kl.Core/LauncherSession.Templates.cs) |
| 템플릿 명세와 검증 | [TemplateCatalog.cs](src/Kl.Core/TemplateCatalog.cs), [TemplatePackage.cs](src/Kl.Core/TemplatePackage.cs), [TemplateBinding.cs](src/Kl.Core/TemplateBinding.cs), [TemplateStore.cs](src/Kl.Core/TemplateStore.cs) |
| 편집기 연동 | `src/Kl.Core/WorkspaceTools.cs` (당시 경로), [StorySync.cs](src/Kl.Core/StorySync.cs), 인접 저장소 `ked-story-director`, `ked-story-tools` |
| 새 테스트와 사용법 | [CatalogTests.cs](tests/Kl.App.Tests/CatalogTests.cs), [TemplateCatalogTests.cs](tests/Kl.Core.Tests/TemplateCatalogTests.cs), [GUIDE.md](docs/GUIDE.md) |

저장소 루트에서 .NET 10으로 실행한다.

```powershell
dotnet build KedLauncher.sln -c Release -m:1 -p:UseSharedCompilation=false
dotnet build src/Kl.Start -c Release -m:1
dotnet test KedLauncher.sln -c Release --no-build -m:1
git diff --check
```

직전 Windows 검증에서 Core 424개와 App 85개가 통과했다. 샌드박스에서는 명명된 파이프 관련 검사 2개가 실패했으나 Windows 환경의 전체 재실행에서 509개 모두 통과했다. 이전 실패 로그와 최종 결과를 혼동하지 않는다.

- [최종 테스트 로그](artifacts/Catalog-Review/checked.log) · [Classic 내보내기 검사](artifacts/Catalog-Review/TemplateCheck.log)
- [목록 화면](artifacts/Catalog-Review/shots/catalog.png) · [상세 화면](artifacts/Catalog-Review/shots/catalog-detail.png) · [좁은 창 체험 화면](artifacts/Catalog-Review/shots/catalog-trial.png)
- 통합 ZIP을 별도 폴더에 풀어 같은 프로젝트의 세 편집기 대상 경로를 확인했다. Director 편집 로직으로 바꾼 한 줄을 Story Tools로 합성하고, 내보낸 게임 ZIP에서 대사와 기존 연출 명령, 대사 ID가 함께 유지되는지 검사했다.

**남은 핵심은 사용자가 직접 창을 오가며 한 편을 만드는 과정이다.** 자동 검사 결과만으로 첫 사용의 편의성이나 최종 게임 플레이까지 확인했다고 판단하지 않는다.
