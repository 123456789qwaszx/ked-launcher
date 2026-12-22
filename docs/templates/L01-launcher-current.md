# L01 · Launcher 경로 조사

기준은 ked-launcher dev 72d9cdb(v0.8.2)이다. 작업 전 깨끗한 별도 사본에서 .NET 10.0.405로 restore, Release build, test --no-build를 실행했다. Core 332건과 App 59건이 통과했다. 솔루션 밖에 있는 Kl.Start는 별도로 게시해야 한다. 아래의 ‘기존’은 이 커밋을 뜻한다.

| 입력 | 기존 동작과 실패 경계 | L03 이후 처리 | 회귀 시험 |
|---|---|---|---|
| 선택 없는 작품 | TargetOf → DefaultTarget → InstalledPlayer. ToolCard.Pick이 고른 설치본이 없을 때만 programs/player.txt를 일반 재생에 사용한다. EnterGame과 배포에는 명세가 필요하다. | 이 순서를 유지한다. 기존 Player가 설치돼도 Classic으로 표시하지 않는다. | ProjectSessionTests, CompanionTests |
| 기본판 고정 | ked-player.json의 ked-player-selection/1 안에 ked-player/1 사본을 둔다. SelectionOf → ResolvePlayer가 정확한 tools/도구/판과 Unity 필수 파일을 찾고 PlayerMatch가 주·부 버전을 비교한다. | 같은 파일에서 버전별로 판독한다. /2 선택은 별도 설치 폴더와 전체 지문에 묶는다. | PlayerTemplateTests, ProjectPlaybackTests |
| 외부 연결 | RegisterPlayer/ConnectPlayer가 EXE 지문과 절대 경로를 Launcher의 player-links에만 기록한다. players/id@판.json을 선택할 때와 실행 직전에 다시 대조한다. DLL 전체의 신원은 보증하지 않는다. | 수동 연결을 유지한다. 템플릿은 같은 이름·같은 EXE라도 다른 제품일 수 있다. | PlayerTemplateTests, DistributionTests |
| 누락·손상 | 모르는 필드·버전·지문 변경·손상은 중단한다. 기본값으로 명시적 재선택이 가능하다. 실행 중 변경은 거절한다. | 템플릿 오류 때 원고를 확인하고 같은 판을 다시 설치한다. 다른 게임으로 자동 전환하지 않는다. | PlayerTemplateTests, ToolInstallerTests |
| 작품 ZIP | CheckDistribution이 선택한 하나의 이야기와 Player를 검사한다. ExportDistribution이 검토 리비전과 복사 지문을 확인한다. KedStart는 start.json의 edition으로 Content를 찾고 EXE를 대조한 뒤 --project와 --story를 준다. | /1 외부 실행 유지. /2는 배포 홈을 열고 작품과 대상 ID를 재사용한다. | DistributionTests, TemplateIntegrationTests |

## 창과 데이터의 흐름

1. WorkspaceStart에서 일반 실행은 CompanionWindow를 연다. Opened → EnterGame(initial) → OpenInitialSample 또는 state.json 최근 작품 → 선택한 이야기(하나면 자동 선택) → StartGame 순이다. 기존 Studio 타이틀은 --project만 전달한다. 게임 구성은 MainWindow를 열고, 게임으로는 InspectGame과 ShowGame이 소유한 프로세스의 창만 복원한다. 외부 잠금이면 중복 실행을 거절한다. MainWindow.Studio는 별도 보관함 조합 화면이다. WorkspaceStartTests, CompanionProjectTests, GameTabTests가 이 경계를 다룬다.
2. tools.json의 player 역할과 프로그램이 ked-presentation-runtime/KedPlayer.exe 하나를 가리킨다. ReleaseCatalog.RefreshAsync와 ReleaseManifest.Parse는 출처와 태그, ked-release/1을 확인한다. ToolInstaller.InstallAsync는 다운로드 지문과 경로를 검사하고 임시 폴더에서 판별 폴더로 이동한다. InstalledTools.List는 설치 폴더를 읽는다. CleanLeftovers가 중단 잔여물을 정리한다. 설치 실패와 목록 갱신 실패는 구분한다. 새 패키지는 이 역할과 전역 등록 파일을 바꾸지 않는다.
3. KedProject.Read의 KnownFormat은 1이다. stories/이름을 열거하고 game/story/이름 바로 아래의 progression으로 HasGame을 정한다. Play → StudioStory는 --story, PreviewLine과 ShowStand는 각각 --preview-line과 --stand를 사용한다. PlayerLink는 player.lock과 실행 경로를 확인하고 실행 중이면 player-request.json을 원자 교체한다. KED_PLAYER_SKIP_REGISTRATION=1을 자식에게 전달한다.
4. WorkspaceTools.LaunchEditor는 선택 작품의 원고·무대·리소스 경로를 별도 도구에 준다. WorkspaceWire가 세션과 역할을 대조한다. WorkspaceSave.SaveDialogue는 StorySync에서 내보내기와 합성을 사본으로 검사하고 PreviewLine 후 표시 응답을 기다린다. ReadingChannel은 루프백에서 세션·작품 경로 지문·요청·표시 순번을 대조하고 CurrentReading은 원고 지문과 유일한 줄을 재확인한다. 화면 문구 변경만으로 원고는 저장되지 않는다. 독립 도구의 자체 재생은 별도 경로다. ReadingTests, WorkspaceWireTests, WorkspaceSaveTests, StorySyncTests가 관련 시험이다.
5. 기존 OpenSample은 samples/sample-project 사본과 출처 파일을 사용한다. RenewSample은 실패 때 보관했던 사본을 복원한다. MainWindow.Starter는 K05Modules에서 CreateStarter를 부른다. 내장 first 장면과 0.6.0 또는 0.7.0 견본 자료를 쓴다. SaveProjectCopy는 허용 목록, 경로, 합성 기록과 복사 전후 지문을 확인한다. 기존 작품은 영구 ID가 없다. 새 사본만 두 ID를 새로 부여한다. StarterTests, ProjectCopyTests가 관련 시험이다.
6. PrepareDistribution은 StorySync, DistributionStory의 그래프·Yarn·자료, DistributionCommands의 알려진 기본판 명령과 RuntimeFiles를 확인한다. 임시 .part를 쓰고 마지막 검사 후 새 ZIP으로 이동한다. 원고와 세션을 제외한다. Kl.Start/Program.Main은 공유 GameStart.Prepare의 인수로 직접 실행하며 실패하면 오류를 표시한다. 검토와 프로세스 시작만으로 화면 표시나 저장 보존을 판정할 수 없다.
