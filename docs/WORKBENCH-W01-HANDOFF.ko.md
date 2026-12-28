# KED 작업 공간 개선 인수인계 — A안에서 B안까지

2026-12-28 · 다음 작업 저장소 `C:\Users\river\Documents\GitHub\ked-workbench`

## 새 채팅에서 먼저 할 일

**W01부터 구현하고 런처로 진입할 수 있는 로컬 프리뷰를 만든다.** 사용자는 프리뷰에서 직접 플레이하며 한 단계씩 피드백한다. 첫 결과물은 버튼 두 개와 그 전용 동작을 정리한 작업 공간이다. W02 이후의 변경은 W01과 구분해 검증한다. A안 사용감을 확인한 뒤 B안으로 진행한다.

- 현재 불편은 작업 공간을 열자 Player와 Workbench가 연이어 나타나 어느 창에서 무엇을 시작해야 할지 불명확하다는 점이다. 사용자가 말한 ‘현재 화면’은 코드의 ‘현재 장면’ 버튼을 가리킨다.
- A안은 기존 작은 도구 모음을 간소화하고 게임에서 보고 있는 대사와 편집을 연결한다. B안은 Workbench가 게임과 편집기 창의 배치 및 전환을 맡아 하나의 작업 공간처럼 보이게 한다. 독립 프로세스는 유지한다.
- 런처의 ‘게임 실행’은 단독 플레이 용도다. ‘작업 공간 열기’에서는 기존 게임 자동 실행 설정을 존중한다. 런처를 강제로 최소화하거나 사용자 창 크기를 바꾸지 않는다.
- 이번 작업에서 소재 폴더, 런처 화면, 템플릿의 게임 UI는 그대로 둔다. 새 브랜치 생성, 푸시, 릴리스는 진행하지 않는다.

## 출발 상태

| 위치 | 확인한 상태 |
| --- | --- |
| `ked-workbench` | dev, `dc2cca8`. 작업 전 `git status --short --branch`와 `git rev-parse --short HEAD`로 다시 확인한다. |
| `..\ked-launcher` | dev, `8afb8ca` 기준 로컬 변경 포함. L10 소재 폴더와 L11 런처 변경을 보존한다. L11은 모든 폭에서 좁은 UI를 사용하고 작업 공간 진입 시 런처 강제 최소화를 제거했다. |
| `..\ked-launcher\artifacts\L11Preview\KedLauncher.exe` | 비교 기준. 이전 ProjectResourcesPreview보다 이 빌드를 우선한다. 원본 파일과 사용자 프로젝트를 덮어쓰지 않는다. |
| `..\ked-launcher\workbench.lock.json` | Workbench `dc2cca8` 기준. 버전 0.1.1, 세션 프로토콜 2. |

런처의 `src/Kl.App/MainWindow.External.cs`에서 세션을 만들어 `--session`으로 Workbench를 시작한다. `WorkbenchPackage.cs`에서 패키지 호환성과 해시를 검사한다. Workbench 실행 파일만 바꿔 끼우면 검증에 실패할 수 있다. 로컬 실험에서는 기존 버전과 프로토콜을 유지하고 패키지 전체를 다시 발행한다.

## A안 — 게임을 보면서 바로 편집하기

### W01 · 중복 명령 제거

1. `src/Kwb.App/CompanionWindow.cs`에서 ‘이 대사 고치기’와 ‘현재 장면’ 생성, `_locate` 필드, 관련 `BindShortcut`을 제거한다. 남는 공간과 구분선을 정리한다. 게임 열기 또는 게임으로, 스토리, 리소스, 연출, 런처, 설정, 닫기 동작은 유지한다. 설치된 도구에 따라 버튼을 표시하는 기존 조건을 지킨다.
2. `CompanionWindow.Commands.cs`의 `Locate`, `_locating`, `Refresh`의 버튼 상태 처리와 `CompanionWindow.Scene.cs`의 `ShowScene` 팝업 및 전용 동작을 추적한다. 전용 코드와 불필요해진 도움말을 삭제한다. 게임 위치 수신, 편집기 연동, 저장 보호, 오래된 응답 판정은 유지한다. `src/Kwb.Core/SceneInspection.cs`의 `LocateStage` 등 공유 기능은 호출처를 확인한 뒤 판단한다.
3. `CompanionWindow.Keys.cs`의 `toolbar-keys.json`은 위치 기반이다. 기존 7칸의 순서는 게임, 대사 고치기, 스토리, 리소스, 연출, 런처, 설정이다. 8칸 구버전은 기존처럼 앞 7칸을 취한 뒤 두 번째 칸만 제외한다. 새 6칸 기본값은 `[1, 3, 4, 5, 6, 7]`로 두고 Ctrl+Shift+2를 비운다. 사용자 지정 키와 미지정 값도 보존한다. 길이 검사, 중복 검사, 등록, 설정 화면과 읽기·쓰기 테스트를 함께 수정한다.
4. `tests/Kwb.Tests/CompanionTests.cs`의 기존 비활성 버튼 검사를 두 명령이 화면과 단축키 목록에 존재하지 않는 검사로 바꾼다. 관련 테스트와 안내 문구는 저장소 전체에서 검색한다. 기존 테스트가 검증하던 다른 상태는 유지한다.

**완료 기준**은 게임 미실행, 타이틀, 대사 진행 중 모두 두 명령이 없고 남은 버튼 및 기존 사용자 단축키가 제 역할을 하는 것이다. 이 단계에서는 창 배치와 자동 이동 정책을 바꾸지 않는다.

### W02 · 스토리와 연출에서 현재 대사 열기

- `CompanionWindow.Commands.cs`의 `OpenEditor`에서 기존 창 활성화와 새 편집기의 연결 완료 경로를 모두 확인한다. `CompanionWindow.cs`의 주기적 동기화와 `src/Kwb.Core/EditorTools.cs`의 `FollowPlayerLine`을 함께 읽는다. 이미 열린 도구의 추적만으로는 게임이 같은 줄에 멈춘 채 새 편집기를 열었을 때 최초 선택을 보장하기 어렵다.
- 따라가기가 켜져 있고 현재 세션에 유효한 대사가 있으면 연결 준비 후 해당 편집기에서 그 줄을 한 번 선택한다. 같은 줄에서 재진입하거나 연결 중 대사가 바뀌는 경우도 검사한다. 기존 요청 ID와 리비전 검사를 재사용하고 뒤늦은 응답으로 선택을 되돌리지 않는다.
- 게임이 꺼졌거나 타이틀, 유효한 줄 없음, 따라가기 해제 상태에서도 편집기는 정상적으로 연다. 입력 중이거나 저장되지 않은 작업이 있으면 자동 이동으로 덮어쓰지 않는다. 편집기를 열기 위해 게임을 되감거나 재시작하지 않는다. 리소스에는 대사 위치를 강제하지 않는다.

### W03 · 프로젝트와 상태 표시 정리

`CompanionWindow.Projects.cs`에서 프로젝트 이름을 우선 표시한다. 템플릿 ID, 버전, 경로는 툴팁이나 설정에서 확인하도록 한다. `CompanionWindow.Display.cs`와 `CompanionWindow.Control.cs`에서 일반 상태 표시와 항상 위 동작을 점검한다. 연결 실패, 저장 실패, 복구가 필요한 상황은 사용자가 알아볼 수 있게 남긴다.

**A안 확인 지점**은 런처에서 프로젝트를 열고, 게임 대사를 한 줄 진행한 뒤, 스토리 또는 연출을 한 번 눌러 해당 줄을 편집할 수 있는지다. 사용자가 실제 플레이로 확인할 수 있게 실행 경로와 미검증 항목을 전달한다.

## B안 — Workbench가 창 배치와 전환을 담당

| 순서 | 구현 목표 | 확인할 동작 |
| --- | --- | --- |
| W04 | 작업 공간 진입 순서와 초기 위치 안정화 | Player가 늦게 떠도 도구 모음이 튀거나 포커스를 반복해서 가져가지 않는다. 자동 실행 해제 시에도 작업을 시작할 수 있다. |
| W05 | 편집기 선택 시 기본 배치 적용 | 단일 모니터에서 게임은 위, 선택한 편집기는 아래에 둔다. 사용자가 편집기를 고르기 전에 빈 편집 영역을 강제하지 않는다. |
| W06 | 열린 편집기 재사용 | 스토리 → 리소스 → 연출 → 스토리 전환 시 중복 실행과 강제 종료를 피하고 미저장 내용과 선택을 보존한다. |
| W07 | 수동 배치와 다중 모니터 지원 | 사용자가 옮긴 위치를 주기적으로 덮어쓰지 않는다. 배치 초기화, 모니터 분리, 서로 다른 DPI에서 화면 밖으로 나간 창을 확인한다. |
| W08 | 실제 세션 전체 검증 | 진입, 편집, 저장 반영, 게임만 닫기와 다시 열기, 작업 공간 종료, 런처 재진입을 검증한다. 종료 시 미저장 작업을 보호한다. |

먼저 `src/Kwb.App`의 `App.axaml.cs`, `CompanionWindow.Layout.cs`의 `Plan`, `ArrangeTools`, `EnsureTool`, `CompanionWindow.Settings.cs`, `CompanionWindow.Presets.cs`, `WorkspaceWindows.cs` 및 Core의 `WindowPlan`을 확인한다. 기존 창 배치와 설정을 재사용한다. W09에서 필요성을 다시 평가하기 전까지 Unity 창 강제 임베딩, 프로세스 통합, 편집기 전면 재작성은 보류한다.

## 로컬 검증과 프리뷰 제작

`ked-workbench` 루트의 PowerShell에서 실행한다. 기존 출력이 있으면 새 폴더 이름을 사용한다. 아래 절차는 원본 런처에서 실행에 필요한 파일을 복사하고 새 폴더에서만 Workbench를 교체한다.

~~~powershell
$ErrorActionPreference = 'Stop'
git status --short --branch
dotnet build KedWorkbench.sln -c Release
if ($LASTEXITCODE -ne 0) { throw '빌드 실패' }
dotnet test tests/Kwb.Tests -c Release
if ($LASTEXITCODE -ne 0) { throw '테스트 실패' }

$src = (Resolve-Path '..\ked-launcher\artifacts\L11Preview').Path
$dst = Join-Path $PWD.Path 'artifacts\W01Preview'
if (Test-Path -LiteralPath $dst) { throw '기존 프리뷰 보존을 위해 새 폴더 이름을 지정하세요.' }
New-Item -ItemType Directory -Path $dst | Out-Null
Get-ChildItem -LiteralPath $src -Force |
    Where-Object { $_.Name -notin @('workbench','state.json','logs','cache','sessions') -and
                   $_.Name -notmatch '\.(lock|tmp)$' } |
    ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $dst -Recurse }
.\Publish-Workbench.ps1 -Destination "$dst\workbench" -NoZip
if ($LASTEXITCODE -ne 0) { throw 'Workbench 발행 실패' }
Get-Content "$dst\workbench\workbench.json"
Get-FileHash "$dst\workbench\KedWorkbench.exe" -Algorithm SHA256
Get-Item "$dst\KedLauncher.exe"
~~~

- 매니페스트의 버전, 프로토콜과 실행 파일 SHA256을 대소문자 구분 없이 대조한다. 원본에 포함된 도구와 템플릿이 새 폴더에도 있는지 확인한다. 런처 창 제목에는 기존 L11Preview 표기가 남을 수 있다.
- 실행 진입점은 `C:\Users\river\Documents\GitHub\ked-workbench\artifacts\W01Preview\KedLauncher.exe`다. 테스트용 프로젝트 사본을 등록해 ‘작업 공간 열기’로 확인한다. 원본 `state.json`에는 실제 프로젝트 경로가 있으므로 그대로 가져오지 않는다.
- 이전 런처 L11 헤드리스 테스트 결과는 109개 통과, 1개 건너뜀이었다. Workbench 검증은 별도로 기록한다. 이전 환경에서 파이프 접근 거부 및 연결 시간 초과가 있었으므로 빌드 성공, 자동 테스트, 실제 Player 연결, 편집기별 확인 결과를 구분한다. Story Tools가 설치되지 않았다면 연출 연동은 미검증으로 기록한다.
- 최종 보고에는 변경된 조작, 실행 파일 절대 경로, 짧은 재현 순서, 실패 또는 미확인 항목을 포함한다.
