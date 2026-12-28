# KED 작업 공간 인수인계 — 진입과 편집기 전환

## 출발점

사용자가 처음 제기한 문제는 런처에서 작업 공간을 열면 Player와 작은 도구 모음이 따로 나타나 어디서 작업을 시작하는지 알기 어렵다는 것이다. 게임과 작업 공간을 함께 시작하는 편리함은 유지한다. A안으로 두 창의 관계를 먼저 확인하고, B안에서 Workbench를 제작 작업의 중심으로 만든다.

- W01 완료. ked-workbench dev의 eb235f1에서 ‘이 대사 고치기’와 ‘현재 장면’을 제거하고 단축키 설정을 이관했다. 기존 대사 추적과 표시 방식은 그대로 둔다.
- 비교 기준은 C:\Users\river\Documents\GitHub\ked-workbench\artifacts\W01Preview\KedLauncher.exe 및 테스트 사본 ‘W01 여름 주파수’다. 타이틀과 첫 대사 수신까지 확인했다. 이 프리뷰에는 Story Tools 실행 파일이 없다. 버튼 표시만으로 설치 여부를 판단하지 않는다.
- 다음 작업은 **W04**다. 번호는 이전 논의와 대조할 수 있도록 유지한다. 아래 배치와 복귀 방식은 검증할 제안이다. 사용자가 단계별로 직접 플레이하고 피드백할 수 있게 프리뷰를 분리한다.
- L11의 런처 크기와 위치를 유지한다. 소재 폴더와 템플릿 게임 UI는 이번 범위에서 제외한다. 새 브랜치 생성, 푸시, 릴리스는 진행하지 않는다.

## 다른 제작 도구에서 확인한 점

공식 자료를 비교했다. 다른 제품을 직접 실행해 측정한 결과는 아니다.

| 도구 | 확인한 사용 흐름 | KED에 적용할 판단 |
| --- | --- | --- |
| [TyranoBuilder](https://tyranobuilder.com/tutorials/create-a-scene) | 편집기에서 미리보기를 누르면 게임 창이 열린다. | 별도 Player를 유지해도 편집으로 돌아오는 위치가 분명해야 한다. |
| [Light.vn](https://www.lightvn.net/) | 미리보기와 스크립트를 좌우로 함께 보여준다. | 게임과 편집기를 동시에 볼 수 있는지 실제 화면 크기로 판단한다. |
| [Naninovel Story Editor](https://naninovel.com/guide/editor) | 선택한 항목을 인스펙터에서 편집하며 레이아웃을 선택하거나 저장할 수 있다. | 도구를 바꿔도 선택하는 곳과 작업하는 곳을 유지하고 사용자 배치를 우선한다. |
| [WebGAL Terre](https://docs.openwebgal.com/en/getting-started.html) | 편집기에서 실시간 미리보기와 리소스 관리를 제공한다. | 리소스도 스토리와 같은 전환 흐름에서 검증한다. |

## 현재 구현을 따라가며 확인한 차이

1. 런처의 src/Kl.App/MainWindow.Projects.cs에서 게임 실행은 활성 세션이 없으면 직접 실행하고, 같은 프로젝트의 세션이 있으면 Game 요청을 보낸다. 작업 공간 열기는 MainWindow.Workspace.cs와 MainWindow.External.cs를 거쳐 별도 Workbench를 시작한다.
2. src/Kl.Core/LauncherSession.Workbench.cs의 DescribeWorkbench는 실행 가능한 Player가 있으면 OpenHome을 켠다. 편집기 직접 진입과 별도 미리보기는 StartExternal에서 끈다. 일반 진입 경로에 별도 자동 실행 토글이 연결된 근거는 찾지 못했다.
3. ked-workbench의 src/Kwb.App/CompanionWindow.cs에서 Opened가 게임 실행을 요청한 뒤 PositionBar(true)를 호출한다. CompanionWindow.Display.cs는 도구 모음이 있는 화면의 작업 영역 상단 가운데를 기준으로 삼는다. Player의 실제 창 위치를 기준으로 삼지 않는다.
4. CompanionWindow.Presets.cs에서 시작 프리셋은 게임 창이 준비되면 편집기와 포커스까지 복원할 수 있다. 반면 같은 프로젝트로 돌아올 때는 App.axaml.cs의 Activate가 CompanionWindow.Control.cs의 ReturnToGame을 호출한다. 대화상자가 없고 게임이 실행 중이면 게임을 앞으로 가져온다.
5. CompanionWindow.Commands.cs의 OpenEditor는 기존 창에 focus, 새 창에 hello를 보낸다. CompanionWindow.Layout.cs의 ArrangeTools는 설정에서 배치 적용을 눌러야 호출된다. 두 경로를 단순히 연달아 호출하면 준비 확인이 중복된다.
6. src/Kwb.Core/WindowPlan.cs의 Stacked와 Arrange는 편집기 중 스토리와 연출만 받는다. 리소스는 저장 배치와 초기화에 참여하지만 기본 계산에 그대로 넘기면 예외가 난다. 기존 창 재사용, 화면별 배치, 프리셋 기능은 활용한다.

## A안 · W04 — 처음 열 때 게임과 도구 모음을 함께 찾을 수 있게 하기

**첫 프리뷰에서 바꾸는 것은 기본 진입 배치다.** 게임과 편집기 크기, 편집기 실행 방식은 유지한다.

- 먼저 W01에서 시작 프리셋이 없는 경우와 있는 경우를 구분한다. 클릭, 도구 모음 첫 표시, Player 일반 창 준비, 최종 위치와 활성 창을 기록한다. 코드의 호출 순서만으로 실제 노출 순서를 단정하지 않는다.
- 기본 진입에서는 Player의 실제 작업 영역을 확인하고 도구 모음을 게임 위쪽 바깥에 맞춘다. 공간이 없으면 아래나 옆의 빈 곳을 확인한다. 어느 쪽도 맞지 않으면 현재 작업 영역 안에서 접근 가능한 위치를 유지한다. 게임 내용이나 타이틀 조작을 가리는지는 실물로 확인한다.
- 기존 시작 프리셋과 사용자의 직접 이동을 우선한다. Player가 늦게 준비되어도 사용자가 이미 옮긴 바를 되돌리거나 포커스를 빼앗지 않는다. 주기적으로 창을 재배치하지 않는다.
- 게임이 없거나 실행에 실패해도 도구 모음과 편집기 진입이 가능해야 한다. 편집기 직접 진입 시 게임을 새로 띄우지 않는다. 최대화·최소화·대화상자 등 WorkspaceWindows.Read가 읽지 못하는 창은 강제로 바꾸지 않는다.
- 비교 순서 — 일반 진입 → 타이틀에서 게임 조작 → 도구 선택 → 게임만 닫기 → 다시 열기. 두 창을 찾으려고 직접 옮긴 횟수, 예기치 않은 포커스 이동, 가림 여부를 기록한다. 게임이 늦게 뜰 때와 프리셋 복원도 별도로 확인한다.

**판단 지점** 두 창의 관계가 분명해졌는지 W01과 W04를 비교한다. 도구 모음만 가까이 두어도 편집기를 열 때 다시 창을 정리해야 한다면 B안에서 그 동작을 해결한다.

## B안 · Workbench에서 미리보기와 편집을 관리하기

### W05 — 스토리 하나로 첫 작업 흐름 검증

- Workbench의 도구 선택 위치를 고정하고, 스토리를 누르면 게임을 유지한 채 편집기를 정해진 영역에 보여준다. 선택하기 전에는 빈 편집 영역을 만들지 않는다. 먼저 독립 창으로 검증한다.
- 게임과 편집기가 모두 준비됐을 때만 기본 배치를 한 번 적용한다. OpenEditor와 ArrangeTools에서 실행·연결 확인을 공유한다. 시작 프리셋 또는 수동 배치가 있으면 우선한다.
- 스토리 최소 크기는 1000×640이다. 현행 위아래 계산에는 게임 높이 180과 간격 8을 더해 최소 828의 작업 높이가 필요하다. 좌우에는 너비 1000+12+800이 필요하다. 각 값은 배율 적용 전이며 작업 표시줄과 도구 모음 공간도 확인한다.
- 예를 들어 1920×1040 작업 영역의 125% 배율에서 위아래 계산은 게임에 230px만 남긴다. 숫자상 통과해도 게임 글자가 읽히는지 비교한다. 1280×720, 100%에서는 두 배치 모두 부족하므로 창 크기를 강제하지 않고 전환을 제공한다.
- 통과 기준은 스토리 선택 → 입력 → 게임 확인 → 스토리 복귀 과정에서 수동 창 정리가 필요 없고 입력과 게임 진행이 유지되는 것이다.

### W06 — 리소스·연출 전환과 재진입

- 리소스 배치 계산과 테스트를 먼저 추가한다. 연출은 설치 및 준비 화면과 실제 편집 가능 상태를 구분한다. 새 편집기가 준비되기 전에 기존 창을 숨기지 않는다.
- 스토리 → 리소스 → 연출 → 스토리 순서와 빠른 연속 클릭을 시험한다. 늦은 연결 응답이 마지막 선택을 바꾸지 않도록 한다. 기존 편집기 프로세스와 미저장 입력을 유지한다.
- 같은 프로젝트의 ‘작업 공간으로’는 열린 대화상자를 우선하고, 그다음 마지막 작업 창으로 복귀하는 방식을 시험한다. ‘게임으로’는 게임을 명시적으로 선택할 때 사용한다. 종료된 창이나 다른 프로젝트에는 복귀하지 않는다.

### W07 — 배치 복원과 예외 검증

- 기존 위아래·좌우·두 화면·저장 배치·초기화를 회귀 검증한다. 서로 다른 배율, 모니터 분리, 화면 밖 위치, 수동 이동 후 전환을 확인한다.
- 창 이동 요청이 일부만 성공하면 성공한 창과 실패한 창을 구분한다. 반복해서 사용자 창을 강제로 이동하지 않는다.

### W08 — 제작 과정 전체 확인

- 사본에서 런처 진입 → 게임 진행 → 편집기 전환 → 저장 및 반영 → 게임만 종료·재실행 → 작업 공간 종료 → 같은 프로젝트 재진입을 검증한다.
- 저장 중 종료, 미저장 상태, 설치 취소, 다른 프로젝트 전환도 확인한다. 자동 테스트와 실제 Player·편집기별 결과를 구분한다. 미설치 도구는 검증 완료로 기록하지 않는다.
- 독립 창 방식으로 해결되지 않은 가림, 포커스, 최소화·복원 문제를 기록한다. 프로세스 통합이나 Unity 창 내장은 이 결과를 본 뒤 별도로 판단한다.

## 로컬 검증과 프리뷰 제작

`ked-workbench` 루트의 PowerShell에서 실행한다. 기존 출력이 있으면 새 폴더 이름을 사용한다. 아래 절차는 원본 런처에서 실행에 필요한 파일을 복사하고 새 폴더에서만 Workbench를 교체한다.

~~~powershell
$ErrorActionPreference = 'Stop'
git status --short --branch
dotnet build KedWorkbench.sln -c Release -m:1
if ($LASTEXITCODE -ne 0) { throw '빌드 실패' }
dotnet test tests/Kwb.Tests -c Release --no-build -m:1
if ($LASTEXITCODE -ne 0) { throw '테스트 실패' }

$src = (Resolve-Path '..\ked-launcher\artifacts\L11Preview').Path
$dst = Join-Path $PWD.Path 'artifacts\W04Preview'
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
- 실행 진입점은 `C:\Users\river\Documents\GitHub\ked-workbench\artifacts\W04Preview\KedLauncher.exe`다. 테스트용 프로젝트 사본을 등록해 ‘작업 공간 열기’로 확인한다. 원본 `state.json`에는 실제 프로젝트 경로가 있으므로 그대로 가져오지 않는다.
- 이전 런처 L11 헤드리스 테스트 결과는 109개 통과, 1개 건너뜀이었다. Workbench 검증은 별도로 기록한다. 이전 환경에서 파이프 접근 거부 및 연결 시간 초과가 있었으므로 빌드 성공, 자동 테스트, 실제 Player 연결, 편집기별 확인 결과를 구분한다. Story Tools가 설치되지 않았다면 연출 연동은 미검증으로 기록한다.
- 최종 보고에는 변경된 조작, 실행 파일 절대 경로, 짧은 재현 순서, 실패 또는 미확인 항목을 포함한다.
