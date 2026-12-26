# L09-6E 런처의 단일 Story 전환 점검

2026-12-26 · dev 03d67a0 기준. 기본 빌드의 진입점과 호출 경로, 조건부 컴파일 코드, 테스트를 구분했다. 릴리즈와 타 저장소 수정은 범위에서 제외했다.

## 기준

프로젝트는 원고 경로 `story/project.vnproject.json`, 연출 경로 `story/staging`, 재생 데이터 경로 `game/script`를 소유한다. 원고와 재생 데이터는 준비 상태가 다를 수 있다. 템플릿은 버전과 지문으로 고정한다. Player 실행에는 `--project`로 루트를 전달한다. 원고 내부의 장·장면 식별자와 프로젝트 식별자는 유지한다.

## 진입점과 처리 권고

| 경로 | 확인한 동작 | 권고 |
|---|---|---|
| WorkspaceStart.CreateWindow | 기본 및 --manage는 프로젝트 관리 화면, --workspace는 작업 공간 진입을 시도한다. --classic 또는 세션 초기화 실패 시 별도 경로로 들어간다. | 기본 화면 유지. --classic 폐지 여부를 결정할 때 초기화 오류 표시 경로를 따로 보존한다. |
| MainWindow.Projects, MainWindow.Workspace, Startup | 프로젝트 선택과 작업 공간 열기가 분리되어 있다. 고정 템플릿 복구 판정이 외부 Workbench 확인보다 앞선다. | 유지. 복구 필요와 Workbench 미설치 오류를 서로 다른 조건으로 검증한다. |
| KedProject, Workbench, LauncherSession | ProjectStory.Name은 상수, ProjectView.Player는 항상 null이다. WorkbenchPlay.Story는 재생 상태에 이름을 반복한다. | 고정 이름을 선택 키로 쓰는 참조를 없앤 뒤 세 필드를 제거한다. 원고 유무와 재생 가능 여부는 유지한다. |
| PlayerTemplate.SelectionOf, MainWindow.Players, MainWindow.Workbench | 성공과 실패 모두 RequiresTemplate이 참이다. OpenPlayers는 템플릿 관리로 빠지고 SelectPlayer는 요청을 거절한다. | 외부 Player 선택 창과 해당 분기, 거절 전용 API를 함께 제거한다. 공유 JSON 설정, Player 실행 파일 검증, 버전 검사와 템플릿 복구는 남긴다. |
| MainWindow.Library → MainWindow.Studio → LauncherSession.Market.Assemble | 보관한 원고가 있으면 조합 화면에 진입한다. 원고 하나와 설치한 템플릿이 필요하다. 외부 Player와 일정 템플릿은 거절한다. 두 자료 그룹 모두 player가 false다. | 조합은 유지한다. Player 선택 문구와 분기를 걷어내고 원고 판정은 IsStory로 통일한다. 일정 템플릿은 선택 전에 제한을 알린다. |
| LauncherSession.Library, ContentUnit | 보관함은 여러 원고를 소유할 수 있다. 프로젝트에 원고나 재생 데이터가 이미 있으면 복사 충돌을 검사한다. | 보관함 및 직접 복사, 충돌 방지를 유지한다. 프로젝트에서 두 번째 원고를 선택하는 기능을 만들지 않는다. |
| MainWindow.Production, 배정, 검사 및 배포 | 프로젝트별 배정과 검사, 배포가 연결된다. 배정은 원고의 화자와 장면을 사용한다. | 유지. 화자 작성은 Director, 연출은 Tools가 담당한다. 런처의 배정 화면 이관 여부는 별도 결정한다. |
| K05Assets.props, MainWindow.Game, Modules, StorySync, TabPosition | K05Modules 실험에는 이야기 이름 대조가 남는다. K05Assets는 별도 빌드 옵션이다. | 일반 빌드 정리와 분리한다. 실험을 유지한다면 프로젝트 단위로 전환하고 옵션별로 별도 빌드한다. |

## UI 테스트에서 확인한 기존 가정

기존 15건의 실패를 최초 실패 지점 기준으로 구분했다. 뒤쪽 검증은 앞선 실패를 해결한 뒤 다시 확인해야 한다.

| 수 | 대상 | 이번 조치 또는 다음 검증 |
|---:|---|---|
| 2 | 기본 실행과 --manage | 유효한 템플릿으로 프로젝트를 만든 뒤 Workbench만 누락시켜 명시적으로 열 때 오류가 표시되는지 검사한다. |
| 4 | 카탈로그 생성, 배정, 직접 복사, 보관함 복사 | 생성 위치와 원고 파일명을 고정하고 복사한 내용도 비교한다. |
| 1 | 보관함 조합 | 템플릿 선택 전후의 버튼 상태, 생성 후 지문과 원고 경로를 확인한다. |
| 1 | 키보드 탐색 | 연출 데이터가 있는 프로젝트에서 Tools 인자와 Player의 --project 및 --ked-launch previewStart를 검증한다. |
| 3 | 외부 Player 선택, 고정, 실행 중 선택 취소 | 고정 템플릿 변경·취소와 세이브 보호로 대체할 대상이다. |
| 2 | 프로젝트 목록과 도구 미설치 | 기존 Player 버전 안내를 기대한다. 검색, 이동된 폴더 찾기, 개별 도구 오류 확인은 계속 필요하다. |
| 2 | 견본 실행과 새 프로젝트 | 예전 이야기 지정 실행과 즉시 빈 프로젝트 생성을 기대한다. 견본 원본 보호, 템플릿 선택 후 생성 및 목록 복귀를 검증해야 한다. |

## 정리 순서

1. 기본 경로의 고정 이름과 외부 Player 선택 분기를 정리한다. 독립 실행 파일 등록과 배포 파일 수집의 공유 호출처를 먼저 확인한다.
2. 이전 화면의 검색, 단축키, 설치 복구, 견본 사본 보호, 실행 중 변경 방지 검증을 현재 경로로 옮긴다. 이전 화면을 폐지할 때도 이 검증은 남긴다.
3. L09-6F에서 런처 단독 테스트를 다시 실행한다. Windows 파이프 권한 실패는 별도로 재현하고 사용자 격리를 유지한다.
4. L09-7에서 실제 Director 저장, Tools 연출 저장, 재생 데이터 갱신, Workbench 재진입, Player 실행을 같은 프로젝트로 확인한다. 다른 프로젝트를 열었을 때 원고와 세션이 섞이지 않는지도 확인한다.
