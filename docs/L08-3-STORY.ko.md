# L08-3 · Story 소유권과 저장소별 변경 범위

> 후속 [L08-4 실행 규격](L08-4-PROJECT.ko.md)에서 아래 조사 당시 제안한 경로를 변경했다. 구현 기준은 루트의 `story/`와 `game/script/`다.

2026-12-25 · 로컬 소스와 견본 조사. 아래 새 규격은 L08-4 제안이며 아직 구현하지 않았다. 구버전 읽기, 프로젝트 변환기, 구형 Player 실행 분기는 이번 계획에서 제외한다.

## 결정과 제안

- 결정된 원칙은 **프로젝트 하나가 Story 하나를 소유한다**는 것이다. 프로젝트를 열면 그 작품의 시나리오를 편집한다. 템플릿은 Player와 게임 규칙, 지원 기능, 견본과 시작 자료를 제공한다. 프로젝트 생성 후 원고와 연출의 소유자는 프로젝트다.
- 제안은 프로젝트 루트 아래 `stories/main/`과 `game/story/main/`을 고정하는 것이다. `main`은 내부 경로다. 사용자에게 표시하거나 프로젝트 이름에서 만들지 않는다. 프로젝트 JSON에 변경 가능한 `story` 속성을 추가할 필요도 없다. 다른 작품의 `main`과 구분하는 기준은 프로젝트 루트와 실행 세션이다.
- 폴더 깊이를 유지하는 이유는 Director의 저장 경로 검사, Tools의 합성, 샷 모션 출력이 같은 규칙을 사용하기 때문이다. 다중 Story를 위한 열거와 선택 로직은 제거한다. 각 저장소의 프로젝트 경로 계산은 한 곳에 둔다.
- 원고는 `stories/main/*.vnproject.json` 한 개와 그 목차가 가리키는 여러 `story/*.vnstory.json` 파일이다. `exported/`, `staging/`은 같은 작업 폴더에 둔다. 최종 진행 JSON과 Yarn은 `game/story/main/`에 둔다. 빈 제작 프로젝트는 최초 원고 만들기로 안내한다. 재생 데이터만 있는 작품은 원고 편집과 재생·배포 가능 여부를 구분한다. 여러 원고나 대상 폴더를 발견하면 첫 항목을 임의로 열거나 삭제하지 않는다.
- Chapter·Scene·Episode·대사 ID, 분기, 회차, 엔딩은 그대로 둔다. Cycle의 일정은 ChapterId를 참조한다. Story 경로를 바꾸면서 내부 콘텐츠 ID까지 일괄 치환하면 안 된다.

## 현재 의존성이 생기는 지점

1. `ked-presentation-runtime/scripts/template_bundle.py`가 견본 이름을 패키지의 `story`로 기록하고 그 값으로 Cycle 일정 검사와 기능 선언을 결정한다.
2. Launcher의 `TemplatePackage.cs`에서 `Bind()`가 그 이름을 `ked-player.json`에 넣는다. `Check()`는 템플릿과 작품의 Story 이름이 같아야 통과한다. 별도로 `LauncherState`가 편집 대상과 마지막 재생 대상을 기억한다.
3. `LauncherSession.Workbench.cs`가 현재 Story를 세션에 싣는다. Workbench는 원고, 저장 요청, 합성, 재생, 줄 위치를 이 값에 결합한다. Launcher와 Workbench 양쪽에 별도 판독기와 동일한 역할의 코드가 있다.
4. Player 실행 시 `--target-story`가 전달된다. 공통 `TemplateLaunch.Resolve`는 경로와 선택 파일을 대조한다. `--story`는 특정 이야기 시작 요청으로 용도가 다르다. 홈 진입, 줄 미리보기, 탐색, 인물 확인을 똑같이 취급하지 않는다.
5. 배포 시 Launcher가 ZIP 안에 `ked-project.json`을 새로 쓰고 시작 정보에 Story와 binding을 함께 넣는다. KedStart도 다시 읽는다. 제작 프로젝트만 바꾸면 배포 실행이 깨진다.

## 저장소별 작업 지시

### 1. ked-launcher · 1e1ff82 · 필수

- `src/Kl.Core/KedProject.cs`, `LauncherSession.cs`, `LauncherState.cs`, `Workbench.cs`, `GameSession.cs`에서 폴더 목록과 선택·최근 재생 이력으로 대상을 정하지 않는다. 프로젝트 하나의 원고, 연출, 재생 가능 상태를 판독한다. 프로젝트 최근 사용 기록은 유지한다.
- `LauncherSession.ProjectCopy.cs`, `LauncherSession.Templates.cs`, `TemplateStore.cs`에서 Starter와 견본의 고정 경로를 검사하고 복사한다. 사본은 새 프로젝트 및 대상 ID를 받는다. 템플릿 버전·확정본 변경은 같은 작품의 원고와 ID를 보존한다.
- `TemplatePackage.cs`, `TemplateBinding.cs`, `PlayerTemplate.cs`, `ProjectPlayback.cs`에서 Story 속성 생성·비교를 제거한다. 대신 대상 경로와 콘텐츠, 템플릿 ID, 버전, 지문, 지원 기능, 저장 규격을 확인한다. 현재 `ChangeTemplateVersion`은 다른 templateId를 거부한다. 이 제한을 푸는 문제는 별도 설계다.
- `LauncherSession.Workbench.cs`, WorkbenchV1 계약, `PlayerLink.cs`, `ReadingChannel.cs`, `LauncherSession.DialogueLive.cs`와 `StorySync.cs`에서 사용자가 고른 이름 대신 프로젝트와 세션에 요청을 결합한다. 원본 변경, 이전 요청, 중복 대사 ID 검사를 유지한다.
- `LauncherSession.Starter.cs`의 `first`, `LauncherSession.Market.cs`의 원고 조합, `ContentUnit.cs`의 자료 경로, `LauncherSession.Casting.cs`의 임시 프로젝트도 수정한다. 기존 원고가 있는 프로젝트에 두 번째 원고를 조용히 병합·덮어쓰지 않는다. 보관함에서 새 작품 생성과 기존 작품에 자료 추가를 구분한다.
- `LauncherSession.Distribution.cs`, `DistributionStory.cs`, `GameStart.cs`와 KedStart 배포 산출물을 함께 바꾼다. 새 프로젝트 규격, 단일 재생 경로, 시작 파일과 실제 명령행을 대조한다. 원고와 편집 전용 파일은 ZIP에서 제외한다.
- `MainWindow.Workbench.cs`, `Projects`, `NewStory`, `Templates`, `Production`, `Distribution`과 검색·단축키에서 이야기 선택, 다른 이야기 비교, 이름 중복 표시를 제거한다. 최초 원고 작성, 사본 저장, 배정, 설치 복구와 검사·배포는 보존한다.

### 2. ked-workbench · 7a08948 · 필수

- `src/Kwb.Protocol/Contract.cs`와 Launcher 측 대응 파일을 함께 개정한다. 세션 시작의 선택 가능한 Story, `PlayStory`의 다른 이야기 지정 기능을 없앤다. 실행 중인 작품이 바뀐 요청은 거부한다.
- `Kwb.Core/KedProject.cs`, `TemplateBinding.cs`, `EditorTarget.cs`, `Playback.cs`에서 한 작품의 원고와 재생 경로를 사용한다. `EditorTools.cs`, `WorkspaceSave.cs`, `StorySync.cs`, `Reading.cs`, `ReadingChannel.cs`, `DistributionStory.cs`의 저장·재합성·미리보기·줄 검증도 맞춘다.
- `CompanionWindow.Commands.cs`, `CompanionWindow.Scene.cs`에 내부 경로 이름을 노출하지 않는다. 결과물을 다시 패키징하고 런처의 Workbench 고정 버전과 파일 지문을 갱신한다.

### 3. ked-presentation-runtime · 95bca152 · 필수

- `scripts/template_bundle.py`에서 매니페스트의 Story 필드를 제거한다. 견본 종류에 따른 검증은 명시적인 견본 설정으로, 일정 지원 여부는 템플릿 ID·기능 선언으로 판별한다. 현재 `spec.story == "cycle"` 및 `story == "summer_frequency"` 조건과 원고 파일명 가정을 모두 점검한다.
- `Assets/Ked.Presentation/Playback/Studio/TemplateLaunch.cs`의 프로젝트 형식, 선택 파일 필드 수, 대상 폴더와 인수 검사를 새 규격 하나로 맞춘다. `StudioDisplay.cs`의 대사 표시·수정 요청은 Workbench와 원자적으로 바꾼다. 두 Unity 템플릿은 해당 로컬 패키지를 참조하므로 양쪽 Player를 재빌드한다.
- 현재 저장 경로는 `saves/<templateId>/<projectId>/<targetId>`다. Story 이름을 없애도 서로 다른 템플릿 ID 사이에서 저장이 자동 공유되지는 않는다. 저장 정책 변경은 이번 범위에 포함하지 않는다.

### 4. ked-template-classic · 1fd0919 · 필수

- `ClassicBootstrap.Project.cs`에서 전체 게임 폴더를 뒤지거나 실행 인수로 Story를 고르는 경로를 정리한다. 공용 모션은 기존 게임 루트에서 읽는다. `ClassicBootstrap.Request.cs`의 이야기 지정 시작, `ClassicBootstrap.Studio.cs`의 표시 응답을 새 계약에 맞춘다.
- `sample-project`의 dune_bazaar 및 `summer-project`의 summer_frequency를 각자 별도 프로젝트의 고정 경로로 준비한다. `scripts/ge07.py` 검증과 배포 기록도 갱신한다. `dune_bazaar_01`, `summer_frequency_01` 등은 챕터·에피소드·음악·앨범 조건에 쓰이므로 경로 이름과 분리한다.

### 5. ked-template-cycle · b8e592f · 필수

- `CycleBootstrap.Project.cs`의 `_launch?.Story ?? "cycle"`을 제거한다. `CycleBootstrap.Request.cs`의 직접 시작 요청은 `story != "cycle"`을 검사한다. 이 분기는 구형 직접 요청이며 현재 패키지 홈 실행과 구분한다. 다중 Story 직접 호출을 제거할 때 같이 정리한다.
- 견본 원고와 재생 폴더를 정규화하고 공통 Player 계약을 적용한다. `game/cycle/schedule.json`, `CycleFlow`의 ChapterId 조회, `CycleSave`의 일정 복원과 내부 Scenario ID는 Story 선택 기능이 아니다. 일정 9개, Chapter 8개, Episode 11개와 엔딩 분기를 검증한다.

### 6. ked-story-director · 0ded51e5 · 경로 및 저장 확인

- `Vn.Authoring/Serialization/KedProject.cs`는 폴더에서 Story를 추출하고 `Vn.App/WorkspaceSave.cs`는 안전 저장 사본에서 `stories/<이름>`을 직접 검증한다. 고정 경로를 유지하면 대부분 그대로 동작한다. 프로젝트 진입·최초 원고 생성 시 대상 선택을 없애고 다른 위치로 저장되지 않게 한다.
- `ExportDestinations.cs`, `ExportDelivery.cs`의 출력 위치, `runtime.target.json`의 명시적 대상과 `exported/.delivered.json`을 확인한다. 실제 여름 주파수 견본에 이전 상대 경로가 있다. 견본은 새 위치에서 다시 내보내고 저장 기록을 재생성한다. 독립 원고 편집 기능과 여러 Chapter는 유지한다.

### 7. ked-story-tools · 31f5b0a · 합성 및 사용처 검사

- `St.Authoring/Composing/ProjectFolder.cs`, `StoryLink.cs`, `ComposeFolder.cs`와 CLI의 프로젝트 합성 대상은 하나다. 명시적인 출력 설정과 잘못된 경로를 확인하고 `staging/.composed.json`의 출력 지문을 검증한다.
- `St.Authoring/Reading/ScriptAssets.cs`는 현재 `game/story` 전체를 재귀 탐색한다. 실제 게임에 포함되는 대상의 Yarn만 집계하고 `StCli.Assets.cs`와 Story Assets의 결과 해석을 맞춘다. 직접 재생 인수와 줄 이동도 확인한다.

### 8. ked-story-assets · 0659655 · 사용처 연동 및 표시 정리

- `AssetLibrary.cs`의 변경 감지 범위, `AssetUsage.cs`의 Story별 사용처 집계, `AssetRemoval.cs`의 삭제 경고, `MainWindow.Check.cs`의 연출 도구 열기 경로를 확인한다. 사용자에게는 장면·파일·대사 위치를 보여준다.
- 그림과 소리는 프로젝트 공용이다. Story Tools 조회 실패를 사용처 없음으로 바꾸지 않는다. 실제 사용 중인 자료의 삭제 방지와 누락 자료 복구를 검증한다.

### 9. ked-template-editor · b8f1b7f · 직접 변경 불필요

- `Kte.Core/EditSession.cs`의 입력은 편집본 ID, 기반 템플릿 ID·버전·지문과 입력·초안·결과 경로다. 프로젝트 Story를 전달하지 않는다. 새 패키지에서 편집본 생성 → 편집 → 확정 → 프로젝트 적용 후 원고가 그대로인지 검증한다. 패키지 지문 변경에 맞춰 새 견본으로 시험한다.

## 추가 저장소 확인

- `ked-progression-runtime` 6430fa0은 Chapter·Scene·Episode 실행을 유지한다. `ked-command-executor`, `ked-animation-core`, `ked-staging-extractor`, `ked-player-build`에서도 이번 프로젝트 Story 경로·선택 계약에 대한 직접 의존을 검색 범위에서 발견하지 못했다.
- `ked-motion-tool-characterRig`의 `ProjectFolder.cs`는 샷 모션을 `stories/<이름>/shots`에서 `game/story/<이름>`으로 보낸다. 고정 경로에서 출력만 확인한다. `ked-vn-workspace/tools/story/build.py`는 별도 과거 제작 파이프라인이다. 재사용한다면 작품별로 분리해서 내보낸다. `KED-3DFacial-Lab`에도 예제 데이터가 있으나 이번 작업 대상에 포함하지 않는다.

## L08-4에서 확정할 규격과 실행 순서

1. 제작 프로젝트, Starter, 배포본의 필수 파일을 구분한다. 하나의 새 형식만 지원한다. 프로젝트 형식, 선택 파일, 패키지, 세션, 시작 파일의 판독기와 작성기를 쌍으로 개정한다. 현재 Launcher·Workbench는 프로젝트 형식 1까지만 읽고 공통 Player는 정확히 `ked-project/1`을 요구한다.
2. 대표 견본을 하나씩 준비하고 Director 저장 → Tools 합성 → Assets 사용처 확인을 먼저 통과시킨다. 공통 Runtime, Classic, Cycle, 패키징 스크립트를 수정하고 Player와 템플릿 패키지를 다시 만든다.
3. Launcher와 Workbench의 계약을 같은 기준으로 맞춘다. 세션 ID, 루트, 요청 ID, 대사 ID, 저장 리비전, 템플릿 지문 검사는 유지한다. 고정된 `main` 값만으로 작품을 구분할 수 없다. 서로 다른 두 프로젝트에 동일한 대사 ID를 두고 이전 창의 수정·저장 요청이 거부되는지 검사한다.
4. 프로젝트 생성, 견본 복사, 자료 조합, 사본 저장, 원고 검사, 확정본 교체와 배포를 연결한다. 새 프로젝트 A와 사본 B의 ID가 다르고 같은 작품의 재배포에서는 유지되는지 확인한다. 같은 게임의 화면만 변경했을 때 원고·합성본·리소스가 바뀌지 않아야 한다.
5. 프로젝트 도구의 중복 UI를 정리한 뒤 재빌드한 KedStart와 실제 Player로 압축 해제·홈 진입·저장·재시작·불러오기를 검증한다. Launcher가 설치되지 않은 환경에서도 실행되어야 한다.

## 조사 범위

로컬 작업 트리의 코드, 패키징 스크립트, 견본 데이터와 테스트 정의를 읽었다. 기존 사용자 변경이 있는 Unity 폰트와 미추적 견본은 수정하지 않았다. 새 형식으로 빌드하거나 실행한 결과는 아니다. 이 문서에서는 조사와 설계 제안만 다룬다.
