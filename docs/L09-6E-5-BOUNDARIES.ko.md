# L09-6E-5 이전 작업 화면과 실험 기능 조사

2026-12-26 · ked-launcher dev `266b7a3` · ked-workbench dev `e5e4510` (workbench.lock.json과 일치, 0.1.1)

코드와 테스트의 호출 경로를 대조했다. 아래의 담당과 순서는 제안이다. 이번 조사에서는 제품 코드, 빌드 설정, 다른 저장소를 변경하지 않았다. 실제 창 조작과 K05 선택 빌드는 실행하지 않았다.

## 결론

프로젝트 목록에서 관리 작업을 끝내고, 작품을 열면 외부 Workbench가 편집과 재생을 맡도록 한다. 내부 `Screen.Workbench`를 없애기 전에 **사본 저장, 최초 원고 생성, 배정, 검사 결과에서 수정 화면으로 이동**하는 경로를 확보해야 한다. `--classic`만 없애면 이 화면은 계속 남는다.

## 1. 현재 진입 경로

| 진입 | 실제 동작 | 근거 |
|---|---|---|
| 기본 실행, `--manage` | 프로젝트 목록을 연다. 행 선택은 관리 대상 전환과 분리돼 있다. 프로젝트 열기는 세션을 확인하고 외부 KedWorkbench.exe를 시작한다. | WorkspaceStart.CreateWindow, MainWindow.Projects, MainWindow.Workspace, MainWindow.External |
| `--workspace` | `--manage`가 없을 때 시작 계획에 따라 최근 프로젝트 또는 첫 견본을 연다. | WorkspaceStart.CreateWindow, Startup |
| 프로젝트 상세 → 프로젝트 도구 | 같은 런처 창을 내부 `Screen.Workbench`로 전환한다. 외부 작업 공간을 열지 않아도 들어간다. | MainWindow.Projects의 Manage, MainWindow.Workbench의 BuildWorkbench |
| 검사 및 배포 → 수정 | 배정과 시나리오 편집은 내부 화면을 경유한다. 리소스는 OpenTool, 미리보기는 PlayStory로 간다. | MainWindow.Production.HandleInspectionAction |
| `--classic` | `launcher=false`인 MainWindow를 만든다. 현재 작품이 있으면 내부 작업 화면, 없으면 목록에서 시작한다. 일반 빌드의 classic에도 K05 모듈은 없다. | WorkspaceStart, MainWindow 생성자 |
| 세션 초기화 실패 | classic과 같은 생성자 경로를 쓴다. 상태 메시지를 표시하고 본문을 비운다. 오류 안내를 보존해야 한다. | MainWindow.OpenSession, Rebuild |
| K05Assets / K05Modules | 서로 배타적인 빌드 옵션이다. K05Assets는 리소스 뷰를 직접 참조한다. K05Modules는 통합 탭과 모듈 호스트를 넣는다. `_launcher`가 참이면 ShowModule이 편집 탭을 비활성화한다. | K05Assets.props, Kl.App.csproj, MainWindow.Modules |

## 2. 기능별 담당 제안

### 런처 유지

| 기능 | 조치 |
|---|---|
| 프로젝트 목록, 검색, 정렬, 고정, 최근 작업, 폴더 추가·재연결·경로 복사·목록에서 빼기 | 현재 목록을 단일 관리 화면으로 유지한다. 행 선택만으로 실행 중인 작품이 바뀌지 않아야 한다. |
| 새 프로젝트, 템플릿 카탈로그·견본, 버전 고정·변경·복구, 확정본 적용 | 현재 템플릿 경로를 유지한다. 템플릿 원본 편집은 Template Editor가 담당한다. |
| 내 작품으로 저장 | ProjectMenu의 ShowCopyDialog를 프로젝트 상세 또는 행 메뉴로 옮긴다. 새 프로젝트 ID를 발급하고 열려 있는 게임·편집기와 원본은 유지한다. 사본에 미저장 내용이 포함되지 않음을 안내한다. |
| 최초 원고 만들기 | NewStory의 Director 설치·지원 버전 확인과 생성 요청을 유지한다. 원고 없는 프로젝트에만 표시한다. Director가 실제 파일을 만든다. Workbench의 EditorTarget은 파일이 없으면 런처로 돌려보낸다. 생성과 손상 복구를 구분한다. |
| 설치·업데이트, 도구 확인 및 설치 요청 처리 | 런처가 설치하고 검증한 경로를 Workbench에 넘긴다. EditorInstall.Ensure가 내부 화면에서만 계속되는 조건을 프로젝트 ID와 작업 상태 검사로 바꾼다. |
| 자료 가져오기, 보관함, 패키지 출처·이용 조건, 원고 하나와 에셋 조합 | 유지한다. MainWindow.Studio는 이 조합 화면이다. K05 탭 호스트와 함께 삭제하지 않는다. |
| 프로젝트 검사, 누락 자료·배정 상태·출처 확인, ZIP 내보내기 | DistributionDialog와 Core 검사를 유지한다. 검사 결과의 수정 버튼을 담당 기능에 직접 연결한다. |
| 작업 공간 시작, 세션 검증, 설치 응답, 런처 복귀, 최근 작업 기록 | MainWindow.External과 WorkbenchPackage를 유지한다. 프로젝트 ID·루트·명세 지문과 세션 일치 검사를 보존한다. |
| 카탈로그 견본 실행과 종료 후 정리 | 임시 사본과 최근 프로젝트를 분리한다. 작업 프로젝트의 Player 제어를 옮겨도 견본 실행에 필요한 공용 코드는 남긴다. |

### Workbench와 개별 편집기

| 기능 | 현재 확인한 범위 | 권고 |
|---|---|---|
| 게임 열기·게임으로, 처음부터 미리보기 | 기존 세션에는 Game·PreviewStart를 전송한다. 세션이 없으면 내부 화면에서 EnterGame·Play를 직접 호출한다. | 사용자 프로젝트의 실행 주체를 Workbench로 통일한다. 세션이 없으면 시작 목적에 따라 OpenHome을 지정한다. 미리보기는 홈 자동 실행을 끄고 준비 완료 후 한 번만 요청한다. |
| 시나리오·에셋·연출 편집기 열기 | 일반 런처는 이미 Editor 또는 StartExternal(project, role)을 사용한다. classic에는 OpenTool 직접 실행이 남아 있다. | 기존 세션 재사용과 설치 후 이어 열기를 보존한다. 동일한 편집기 창을 중복 생성하지 않는다. |
| 현재 대사 따라가기, 대사 위치로 이동, 장면·카메라·스탯 확인, 연출 줄 재생 | Workbench의 CompanionWindow.Commands·Scene, EditorTools, Reading, Playback에 구현이 있다. | 런처에 중복 구현하지 않는다. 대본·화자·캐릭터 작성은 Director, 연출은 Tools, 리소스 편집은 Assets가 맡는다. |
| 저장·내보내기·합성·재생 갱신 | Workbench의 WorkspaceSave와 StorySync가 편집기 호출과 임시 사본 처리를 맡는다. K05에도 별도 저장 구현이 있다. | Workbench를 작업 세션의 조정자로 유지한다. 런처의 StorySync.CheckCurrent, RenameCopy 및 배포 전 검증을 보존한다. |
| 단축키, 창 배치, 모니터, 배치 프리셋, 활성 창·미저장 상태 | Workbench에 독립 창 제어가 있다. K05는 탭 전환 시 저장 확인·위치 복원을 별도로 처리한다. | 탭 자체를 옮기지 않는다. 작품 전환 취소와 편집기 복귀 시 위치 유지를 실제 창으로 검증한다. |
| 리소스 사용처 → 연출 줄로 이동 | K05 TabPosition.OpenUsage는 줄 ID로 Tools에 이동하며 실패하면 원래 탭으로 돌아간다. Workbench에서 같은 Assets 발신 경로는 확인하지 못했다. | 필요한 경우 Assets → Workbench → Tools로 연결한다. 현재 Player 줄 따라가기와 다른 요청이다. 다른 프로젝트의 줄은 거절한다. |
| 문구 시험과 인물 미리보기 | K05 Reading은 화면에만 문구를 적용한다. Workbench에 TryDisplayText와 stand 처리 코드는 있으나 동등한 UI 호출은 확인하지 못했다. | 화면에만 적용하는 기능이 필요하면 Workbench·Assets에서 별도 검증한다. 원고 저장과 구분한다. |

### 결정이 필요한 캐릭터·배경 설정

현재 배정은 기존 화자에 인물·의상·표정을 연결하고 장면에 배경·음악을 지정한다. 키로 자동 채우기, 이전 배정 불러오기, 배정만 저장, 연출 초안 적용이 있다. 초안 적용은 임시 사본에서 Tools의 `compose`를 실행하고 결과와 합성 기록을 반영한다. 별도 장면이나 보관본이 있으면 덮어쓰지 않고 배정 저장만 허용한다.

**단기 권고는 런처에 배정 대화상자를 유지하고 프로젝트 상세에서 직접 여는 것이다.** 외부 Workbench에 동등한 배정 편집기가 확인되지 않았다. 검사에서는 누락된 배정과 초안 반영 여부를 계속 읽어야 한다. MainWindow.Casting.OpenCasting의 화면 조건과 검사 결과에서의 Go(Screen.Workbench)를 함께 바꾼다.

장기적으로 신규 캐릭터와 화자 정의는 Director에 둔다. 배정 편집과 초안 적용은 Workbench에서 담당 도구를 여는 흐름으로 옮길 수 있다. 이전 전에 자료 복사·출처 기록, 기존 연출 보존, 실행 중 쓰기 충돌, 실패 시 복구를 검증한다. Workbench 자체에 새 배정 편집기를 만들 필요는 없다.

## 3. 제거 후보와 선행 조건

| 대상 | 제거 전 확인 |
|---|---|
| `--classic`, `launcher=false`, 내부 작업대·중복 메뉴 | 위 진입점 이동 후 제거한다. 시작 오류, 뒤로 가기, 자료 가져오기 복귀, 검사 후 이동, Ctrl+N·Ctrl+O, 목록 더블클릭을 확인한다. README와 GUIDE의 옵션 설명도 수정한다. |
| MainWindow.Starter.ShowStarterDialog, MainWindow.NewProject(string) | 전자는 선언 외 일반 호출을 찾지 못했다. 후자는 이전 실험 테스트에서 호출한다. 현재 PickNewProject → ManageTemplates 경로는 보존한다. |
| K05Assets 직접 삽입 | MainWindow.Assets, 전용 탭·참조·AssetsTabTests를 함께 정리한다. 독립 Assets 실행은 유지한다. |
| K05Modules 내장 UI | Navigation, Game, Modules, Reading, TabPosition, StorySync, Starter와 ProjectMenu·Distribution의 조건부 부분을 분리한다. 공용 사본 저장과 배포 대화상자를 파일째 삭제하지 않는다. |
| K05 모듈 패키징 | StudioPackages, Ked.Studio.Contract, Module.targets, K05Assets.props, experiments/K05의 패키징·저장 코드가 대상이다. Director·Tools·Assets에도 조건부 모듈 참조가 있다. 세 저장소의 정리와 순서를 맞춘다. 현재 Workbench 패키징과 세션 계약은 유지한다. |
| 구형 설치 Player의 견본 갱신 | 프로젝트 목록에도 RenewLine이 남는다. 템플릿 견본과 분리해 기존 사본 보존·목록 재열기를 확인하고 정리한다. |

## 4. 권장 작업 순서와 완료 조건

1. **5A 관리 기능 이동** — 사본 저장, 최초 원고 생성, 배정, 검사 후 이동을 프로젝트 상세에 연결한다. 비동기 작업 완료 시 사용자가 다른 프로젝트를 선택해도 대상이 바뀌지 않아야 한다.
2. **5B 실행 통일** — 외부 작업 공간이 없거나 이미 열려 있거나 다른 프로젝트를 편집 중인 경우를 각각 검증한다. 게임·미리보기·편집기 요청에서 중복 실행과 미저장 손실을 막는다. 독립 견본은 기존처럼 동작해야 한다.
3. **5C 내부 화면 폐지** — 기본 실행·관리·직접 실행·설정 오류 경로를 검증하고 내부 화면과 classic 전용 분기를 제거한다. 내부 화면의 버튼을 직접 누르던 테스트는 실제 프로젝트 상세와 외부 요청 검증으로 바꾼다.
4. **5D 실험 정리** — 사용처 이동과 문구 시험의 유지 여부를 확정한다. K05 전용 뷰·계약·패키징·테스트를 정리한 뒤 관련 저장소의 기본 빌드를 확인한다.
5. **L09-6F / L09-7** — 헤드리스 UI와 Core 회귀 검증 후 실제 Workbench 연결, 편집기 미저장 취소, 첫 저장, 재합성, Player 확인, 프로젝트 전환, 배포 검사를 수행한다. 기존 Windows 파이프 접근 거부는 별도로 재현한다.

### 근거 위치

- 런처는 `src/Kl.App/MainWindow.*.cs`, `WorkspaceStart.cs`, `StudioPackages.cs`, `src/Kl.Core/LauncherSession.*.cs`, `StorySync.cs`, `CastingDraft.cs`, `tests/Kl.App.Tests`를 확인했다.
- Workbench는 `src/Kwb.App/App.axaml.cs`, `CompanionWindow.*.cs`, `src/Kwb.Core/EditorTarget.cs`, `EditorTools.cs`, `WorkspaceSave.cs`, `StorySync.cs`, `Playback.cs`, `Reading.cs`를 대조했다.
- 실험 빌드의 외부 참조는 세 편집기 저장소의 `StudioModule.cs`와 관련 조건부 소스에서 확인했다. 참조가 있다는 사실만으로 일반 빌드에 해당 모듈이 포함된다고 판단하지 않았다.
