# KED Studio 새 채팅 인수인계 · Workbench 0.1.33

## 여기서 이어가기

**0.1.33에서 완본의 숨겨진 줄 ID 바로 다음 빈 줄을 지울 수 있게 했다.** 0.1.32에서는 [오디오 선택기](GUIDE.md#완본에서-오디오-미리-듣고-고르기)를 추가했다. 0.1.31에서는 [이징 곡선 선택기](GUIDE.md#완본에서-이징-곡선-고르기)를 추가했다. 0.1.30에서는 [그림 선택기](GUIDE.md#완본에서-그림-고르기)를 추가했다. 0.1.29에서 객체별 명령 자동완성, 인자 안내와 숫자 슬라이더를 추가했다. [사용법](GUIDE.md#완본에서-명령을-완성하고-숫자-조절하기)을 본다. 0.1.28의 동기화와 Director 저장·복구 개선도 포함한다. [저장과 복구](DIRECTOR-COMPOSITION.ko.md)를 확인한다. 완본에 객체 중심 KED Script를 적용했다. [문법과 작성 예](KED-SCRIPT.ko.md), [87개 명령 대응표](KED-COMMANDS.ko.md)를 먼저 본다. 무대 객체의 이력 조회·이동, 상태 분석, 명령 편집을 지원한다. 무대 객체 직접 조작과 좌표계 개편은 사용자가 보류했다. 하단 소재 관리, 객체별 타임라인과 완본의 명령 선택 동기화를 유지한다. 사용자는 기본 조작과 레이아웃 정리를 우선한다. 다음 개선은 실사용 피드백에 맞춰 진행한다. 완본의 대사·비트 접기와 여러 종류 동시 표시를 유지한다. 연출을 일반 텍스트로 골라 다른 대사와 작품에서 재사용할 수 있어야 한다.

- 개발 환경은 Windows x64, .NET 10 SDK, PowerShell 7.6이다. 기준 폴더는 `C:\Users\river\Documents\GitHub\ked-launcher`이고 관련 저장소들은 같은 상위 폴더에 있다.
- 아래 표의 7개 저장소와 `ked-presentation-runtime`의 작업 브랜치는 모두 `dev`다. **로컬 커밋만 존재하는 변경이 많다.** 새 채팅에서 원격 기준으로 초기화하면 작업이 사라질 수 있다. 각 저장소에서 `git status --short --branch`와 `git log -1 --oneline`으로 현황부터 확인한다.
- 사용자는 직접 사용해 보고 개선할 지점을 먼저 제시한다. 여러 저장소에 걸친 구현은 저장소별 순서와 검증 방법을 먼저 설명한 뒤 진행하고, 각 단계의 검증과 실제 커밋까지 마친다. 결과에 변경 이유, 확인한 동작, 남은 한계와 커밋을 함께 적는다.
- 초기 창 배치 A안·B안과 W02·W03은 폐기됐다. 완본 문법은 객체 중심 B안을 채택했다. 이전 계획의 독립 연출창, 별도 리소스 실행 파일, Director의 Player 실행, 줄 단위 북마크·작업 상태 관리는 현재 범위에서 제외했다.

## 지금 열어 볼 실행본

아래 경로는 `ked-launcher`에서 본 상대 경로다. 실행본과 작품은 이 PC의 로컬 산출물이다. Git으로 새로 받은 환경에는 없을 수 있다.

| 목적 | 경로 |
|---|---|
| **완본 빈 줄 삭제 수정 0.1.33** | `../ked-workbench/artifacts/BlankLinePreview/KedLauncher.exe` |
| 완본 오디오 선택기 0.1.32 | `../ked-workbench/artifacts/AudioPickerPreview/KedLauncher.exe` |
| 완본 이징 곡선 0.1.31 | `../ked-workbench/artifacts/EasePickerPreview/KedLauncher.exe` |
| 완본 그림 선택기 0.1.30 | `../ked-workbench/artifacts/SpritePickerPreview/KedLauncher.exe` |
| 완본 자동완성과 숫자 조절 0.1.29 | `../ked-workbench/artifacts/ScriptAssistPreview/KedLauncher.exe` |
| 저장·복구 개선 0.1.28 | `../ked-workbench/artifacts/SaveRecoveryPreview/KedLauncher.exe` |
| 객체 중심 완본 0.1.27 | `../ked-workbench/artifacts/KedScriptPreview/KedLauncher.exe` |
| 여름 주파수 · 변환 사본 | `../ked-workbench/artifacts/KedScriptSamples/classic` |
| 사흘의 책갈피 · 변환 사본 | `../ked-workbench/artifacts/KedScriptSamples/cycle` |
| 무대 객체 이력 0.1.26 | `../ked-workbench/artifacts/ObjectPreview/KedLauncher.exe` |
| 하단 소재 목록 통합 0.1.25 | `../ked-workbench/artifacts/MaterialsPreview/KedLauncher.exe` |
| 객체별 타임라인과 선택 동기화 0.1.24 | `../ked-workbench/artifacts/TracksPreview/KedLauncher.exe` |
| 타임라인 정리와 개별 명령 편집 0.1.23 | `../ked-workbench/artifacts/TimelinePreview/KedLauncher.exe` |
| 명령 접기와 복수 선택 0.1.22 | `../ked-workbench/artifacts/FoldPreview/KedLauncher.exe` |
| 이전 실행본 0.1.21 | `../ked-workbench/artifacts/HistoryPreview/KedLauncher.exe` |
| 이전 완본 편집기 0.1.20 | `../ked-workbench/artifacts/ScriptPreview/KedLauncher.exe` |
| 이전 실행본 0.1.19 | `../ked-workbench/artifacts/RefinePreview/KedLauncher.exe` |
| 여름 주파수 · Classic | `../ked-workbench/artifacts/RefineSamples/classic` |
| 사흘의 책갈피 · Cycle | `../ked-workbench/artifacts/RefineSamples/cycle` |
| 이전 0.1.19 설치 검증용 ZIP | `../ked-workbench/artifacts/RefineBuild/KED-Studio-0.1.19-local.zip` |
| ZIP 지문과 직전 테스트 로그 | 같은 폴더의 `KED-Studio-0.1.19-local.zip.sha256`, `full.log`, `seeded.log`, `unpacked*.log` 등 |

런처에서 작품을 선택하고 **작업 공간 열기**를 누른다. 실제 게임은 런처의 **게임 실행**으로 연다. 로컬 검증본에는 Director 0.14.2가 들어 있다. 공식 릴리스와 기존 설치는 교체하지 않았다.

**0.1.27부터 0.1.33까지 KedScriptSamples의 같은 두 작품을 사용한다.** 최신 실행본은 BlankLinePreview다. 같은 작품을 두 버전에서 동시에 열지 않는다. 이전 실행본은 RefineSamples를 공유한다. 사용자가 편집 중일 수 있으므로 저장·복구·교체 실험은 별도 사본에서 한다. 이전 프리뷰를 새로 복사해 덮어쓰거나, 잠금 파일의 존재만 보고 파일을 지우지 않는다. 처음 검증한 참조 건수도 현재 사본의 편집 상태에 따라 달라질 수 있다.

## 프로그램과 데이터의 책임

| 위치 | 현재 책임 |
|---|---|
| Launcher | 작품 생성·목록, 템플릿, 도구 설치, 게임 실행, 배포, Workbench 버전과 실행 파일 검증 |
| Workbench | 편집 무대, 완본, 소재·객체, 타임라인, 도프시트, 하단 소재 관리, 연결된 Director의 저장·합성 및 편집권 조정 |
| Director | **스토리** 버튼으로 여는 외부 원고 편집기. 화자, 대사, 장면·에피소드, 노드·분기·조건을 관리한다. 외부 편집기 역할은 `writer` 하나다. |
| Story Assets | `Sa.Core`와 `KedStoryAssets`가 Workbench의 파일 추가 확인창, 사용처·교체·출처 확인, WAV 미리듣기를 제공한다. |
| Story Tools | `St.Authoring`과 `St.Spec`이 합성, 명령 사양, 카탈로그, 앵커·타이밍 편집, 사용처 판독을 제공한다. |
| Presentation Runtime·Animation Core | 편집 무대의 프레임 평가와 미리보기에 사용한다. 실제 Player의 자동 갱신 정책은 향후 런타임 기능과 함께 검토한다. |

### 원본과 저장 순서

작품 루트는 `ked-project.json`으로 식별한다. Director 원고는 `story/project.vnproject.json`과 `story/chapters/`, 순수 대사 내보내기는 `story/exported/yarn/`, 연출 원본은 `story/staging/`, 합성된 재생본은 `game/script/`에 있다. `#line:` ID로 대사와 연출을 연결한다. 완본 화면은 최신 작업 내용을 우선 보여 주므로 디스크 재생본과 잠시 다를 수 있다.

1. **Director에서 입력**하면 Workbench가 약 0.65초 간격으로 작업본을 확인해 기존 연출과 합쳐 표시한다. 저장 전에는 재생본이 갱신되지 않는다. 연결한 Director는 변경한 원고를 2초 후 `.ked/director-draft.json`에 별도 보관한다. **초안 보관 후 닫기**로 종료한 경우 다음 실행 때 **초안 복구**를 선택한다.
2. **연결된 Director에서 Ctrl+S**를 누르면 Workbench가 임시 사본을 만든다. Director의 `DirectorSave.ExportCopy`가 원고와 대사를 내보낸다. Workbench는 새 장면의 기본 슬롯을 준비하고 필요할 때 `ComposeFolder.Run`으로 합성한다. 출력 소유권, 외부 변경, 충돌과 앵커 이동을 검사한 뒤 반영한다.
3. **Workbench에서 직접 편집**하면 작품 편집권을 획득하고 연결된 Director를 읽기 전용으로 전환한다. 대사와 `@in`·`@start`·`@이름`·`@end`의 객체 명령을 함께 고칠 수 있다. Ctrl+S는 원고·연출·재생본을 저장하고 편집권을 유지한다. **편집 완료** 시 Director가 저장본을 다시 읽었다는 응답을 받은 뒤 잠금을 해제한다. 실패하면 잠금을 유지하고 **반영 재시도**를 제공한다.
4. **Director를 독립 실행**한 경우에는 Director가 내장 라이브러리로 임시 사본을 합성한다. 별도의 `st.exe`나 `st.dll`을 찾지 않는다.

기존 줄 ID와 카드 출처, 접힘 표시, 주석을 보존한다. 복사한 대사의 중복 ID는 저장 시 새로 발급한다. 구조를 바꾸는 편집은 Director에서 한다. 마지막 연출 삭제 승인, 보관 연출 `*.retired.yarn`, 출력 기록, 비정상 종료 후 `.ked/studio-draft-*.json` 복구를 유지한다. 저장이 막히면 [저장 진단표](DIRECTOR-COMPOSITION.ko.md)를 먼저 확인한다.

## 사용자가 확정한 편집 동작

| 작업 | 기대 동작 |
|---|---|
| 대사·명령 선택 | 대사 클릭 시 완본 행 강조와 무대·시간표 갱신이 함께 일어난다. 명령 클릭 시 해당 대사의 앵커까지 강조하고 앵커 시작으로 이동한다. |
| 대사 오버레이 | 이전·현재·다음 대사를 표시한다. 이전·다음 클릭은 해당 대사로 이동하고 현재 대사의 단어 클릭은 타임라인과 드롭다운을 맞춘다. 설정에서 표시를 전환한다. |
| 완본 읽기 | 기본은 모든 명령 표시와 줄 ID 숨김이다. 일곱 종류를 독립적으로 켜고 끈다. 전체는 모든 종류를 선택하고 대사만은 선택을 비운다. 원문은 모든 접기와 필터를 해제하고 줄 ID를 표시한다. |
| 명령 접기 | 대사 옆 − / +는 대사 전체, 명령 옆 화살표는 같은 대사의 해당 비트 전체에 적용한다. 대사를 펼칠 때 개별 비트 상태가 유지된다. 상단 접기와 펼치기는 현재 파일 전체에 적용하며 필터를 유지한다. 다른 파일을 열면 접기 상태를 초기화한다. |
| 편집 기록 | 완본, 무대에 적용한 연출, 도프시트의 확정된 변경은 Ctrl+Z·Ctrl+Y로 되돌리고 다시 실행한다. Ctrl+S 후에도 유지되며 다른 파일로 전환하거나 편집을 완료하면 초기화된다. 검색창과 숫자 입력칸은 자체 기록을 쓴다. |
| 텍스트와 연출 재사용 | Ctrl+C는 선택한 표시 텍스트를, 연출 복사는 대사 앞 연출 전체를 가져온다. 앵커와 소재 이름은 유지한다. Alt+Shift로 열 선택과 다중 행 수정을 한다. F2는 명령 카탈로그를 연다. |
| 소재 관리 | 소재 목록의 **＋ 추가**, **⋯**와 소재 우클릭 메뉴를 사용한다. **프로젝트 소재 점검**은 설정에서도 연다. **Ctrl+Shift+4**는 소재 검색칸으로, 목록에서 **Ctrl+K**는 전체 검색으로 간다. |
| 리소스와 객체 | 왼쪽 소재를 오른쪽 슬롯에 배정한 뒤 객체를 무대로 드래그하거나 클릭한다. 기존 슬롯에 다른 소재를 놓아 교체한다. **기타 → 카메라**에서 샷을 조정한다. 배경·인물은 즉시 숨김, 페이드 아웃, 불투명도 조절이 가능하다. |
| 명령 수정 | **설정 → 같은 대사·앵커의 기존 연출 명령 수정**은 기본으로 켜져 있다. 줄 ID, 앵커, 객체, 속성을 기준으로 수정한다. 꺼 두면 새 명령을 추가한다. |
| 시간과 단어 | 30fps, 첫 글자 `start`가 0fr다. **대사 전**에서 -30을 적용하면 앞 앵커에 30fr의 `gap`을 설정한다. 눈금 아래에는 단어가 이어지고 현재 단어가 밝아진다. |
| 타임라인 | 객체별로 접고 펼친다. 같은 속성의 명령은 시간이 겹칠 때만 행을 나눈다. 마름모나 막대를 클릭하면 해당 시점으로 이동하고 더블클릭하면 그 명령만 편집한다. 몸통으로 시작 시각을 옮기고 끝 손잡이로 길이를 바꾼다. 다른 명령과 타이핑 시각, 눈금 배율과 재생 헤드를 유지한다. |
| 객체 이력 | 무대 객체 목록에서 인물·배경 슬롯 또는 카메라 옆 **이력**을 연다. 명령을 클릭해 이동하고 더블클릭해 편집한다. **원래 위치**는 열었던 시점으로 돌아가고 **‹ 목록**은 현재 위치에서 닫는다. [사용법](GUIDE.md#한-객체의-연출-이력-확인하기) |

`gap`은 앵커 사이의 시간 간격을 정한다. `pause`는 같은 앵커에서 뒤따르는 명령을 지연한다. 단어 위치를 맞추려고 임의의 `pause`를 계속 쌓지 않는다. 저장할 때 `at`과 `gap`이 모두 참조하지 않는 `[beat=…/]`만 정리한다. 명령에서 참조하는 표지가 사라진 경우에는 해당 행을 확인해야 한다.

## 리소스 사용처 확인 범위

저장본과 현재 편집 중인 대본은 참조하는 소재가 다를 수 있다.

- **출처와 저장본 사용처**와 교체 확인창은 저장된 프로젝트를 검사한다. `ScriptAssets.Read` 결과를 `ProjectUsage.Inspect`에 전달해 작품 경로·ID·지문·대본 수와 키를 대조하고 템플릿 선언, 이모지 이미지·모션 참조를 합친다. 일부 검사 실패 시 확인된 위치는 보여 주고 미사용 판정을 보류한다.
- **무대 아래 사용처**는 미저장 완본을 포함해 현재 편집 화면과 같은 우선순위로 대본을 읽는다. 대사 ID가 있는 위치만 완본으로 이동한다. 템플릿 전용 소재가 이 목록에서 검색되지 않을 수 있다.

직전 검증 사본에서 Classic은 **34 → 40건**, Cycle은 **158 → 160건**이었다. 고유 파일 수가 아닌 참조 건수다. Classic의 `cover`와 `reply`가 대표 사례다. Classic `sf01_002`의 `pose s1` 참조 미확인 경고 한 건은 남아 있다. 실제 재생 오류인지는 확정하지 않았으며 재현 자료를 임의로 수정하지 않았다.

독립 연출창 `St.App`, 전용 테스트·통신과 CLI를 정리했다. 로컬에 예전 `bin`·`obj`가 남아 있어도 현재 빌드 대상은 솔루션과 Git 추적 파일로 판단한다. `Shelf`의 보관 연출 복구, `StagingChecks`의 작품 검사, 구 설정의 폐기된 역할 차단, 실제 Player의 `SceneFrame`과 Director 자동 따라가기는 유지했다.

## 저장소별 기준점과 코드 찾기

아래 표는 0.1.19까지의 정리 작업 기준점이다. 현재 Workbench 커밋은 [고정 버전](../workbench.lock.json)을 확인한다.

| 저장소 | 커밋 순서 | 변경하거나 확인할 곳 |
|---|---|---|
| `ked-launcher` | `b590835` → `9746329` | [Workbench 실행](../src/Kl.Core/LauncherSession.Workbench.cs), [연출 초안](../src/Kl.Core/CastingDraft.cs), [참조 검사](../src/Kl.Core/ScriptReferences.cs), [고정 버전](../workbench.lock.json) |
| `ked-workbench` | `96cec82` → `b1e1fe2` → `e64a84b` → `0313a69` | `src/Kwb.App/CompanionWindow.*` 화면, `src/Kwb.Core/` 편집·저장, `tests/Kwb.Tests/` |
| `ked-story-assets` | `cd92dd0` → `b30e70c` | `src/Sa.Core/ProjectUsage.cs`, `UsageSnapshot.cs`, `src/Sa.App/AssetsView.*` |
| `ked-story-tools` | `bf7f53d` → `6abd9d0` | `src/St.Authoring/Composing/`, `Editing/`, `Reading/ScriptAssets.cs`, `src/St.Spec/` |
| `ked-story-director` | `47c1e12c` → `876e1666` | `src/Vn.App/WorkspaceEndpoint.cs`, `src/Vn.Authoring/Serialization/DirectorSave.cs`, `Composing/StandaloneComposition.cs` |
| `ked-template-classic` | `44cd756` | `scripts/classic_assets.py`, `Test-ClassicAssets.ps1`, `test-r03-player.py` |
| `ked-template-cycle` | `2cde45a` | `scripts/CycleAssets.ps1`, `Test-R03Cycle.ps1`, `build-windows.py` |

Workbench에서 수정 대상을 찾을 때는 아래 파일부터 본다.

| 증상 | 화면 및 로직 |
|---|---|
| 객체 문법과 원본 행 연결 | Presentation Core의 `KedScript.cs`, `KedCommands.cs`, Workbench의 `CompanionWindow.KedScript.cs`, `ObjectScriptTests.cs` |
| 완본 오디오 선택기 | Workbench의 `ScriptAudioPicker.cs`, `ScriptAssist.cs`, `CompanionWindow.Audio.cs`, `AudioPickerTests.cs`와 `ked-story-assets/src/Sa.App/AudioPreview.cs` |
| 완본 이징 선택기 | Workbench의 `ScriptEasePicker.cs`, `ScriptAssist.cs`, `ScriptAssistance.cs`, `StageScene.cs`, `CompanionWindow.Stage.cs`, `ScriptEaseTests.cs` |
| 완본 그림 선택기 | Workbench의 `ScriptSprites.cs`, `ScriptSpritePicker.cs`, `ScriptAssist.cs`, `CompanionWindow.Shelf.cs`, `ScriptSpriteTests.cs` |
| 명령 완성과 인자 편집 | Workbench의 `ScriptAssistance.cs`, `ScriptAssist.cs`, `ScriptPresentation.cs`, `CompanionWindow.Stage.cs`, `ScriptAssistTests.cs` |
| 완본 색상·필터·복사 | `ScriptBox.cs`의 AvaloniaEdit 문서에 원문을 유지한다. `ScriptPresentation.cs`가 YarnLineReader의 줄 위치로 표시 범위와 수정 보호를 계산한다. `ScriptHighlight.cs`, `CompanionWindow.ScriptView.cs`, `CompanionWindow.Script.cs`, `ScriptViewTests.cs`도 함께 확인한다. |
| 완본 표시·저장·잠금 | `CompanionWindow.Studio.cs`, `WorkingText.cs`, `WorkspaceSave.cs`, `StorySync.cs`, `StudioEditing.cs`, `StudioScript.cs`, `StagingSync.cs` |
| 무대·소재·미니 편집창 | `CompanionWindow.Stage.cs`, `CompanionWindow.Shelf.cs`, `CompanionWindow.Inspector.cs`, `StageRigs.cs`, `StageCommandEdit.cs` |
| 객체 이력·명령 이동·변화량 | `CompanionWindow.ObjectHistory.cs`, `StageObjectHistory.cs`, `ObjectValues.cs`, `ObjectHistoryTests.cs`와 Presentation Runtime의 `StageTimeline.Inspector` |
| 타임라인·도프시트 | `CompanionWindow.Timeline.cs`, `CompanionWindow.Sheet.cs`, `StageScene.cs`, `StageTiming.cs`, `StageSheet.Move.cs`, `StageSheet.Gap.cs`, `StudioBeats.cs`, `CueRuler.cs`, `DopeSheet.cs`, `DopeSheet.Tracks.cs` |
| 소재 관리 | `CompanionWindow.Materials.cs`, `CompanionWindow.Resources.cs`, `ked-story-assets/src/Sa.App/AssetsView.Shelf.cs`와 양쪽의 `MaterialActionsTests.cs`, `ShelfTests.cs` |
| 사용처 차이 | 저장본은 `CompanionWindow.Studio.cs`의 `ProjectQuery.Ask`, 현재 완본은 `CompanionWindow.Usage.cs`와 `ShelfReferences.cs` |

## 개발과 검증

**형제 저장소의 소스만 바꿔서는 실행 중인 Studio에 반영되지 않는다.** Workbench는 `lib/R03`과 `Directory.Build.props`의 SHA-256을 사용한다. 필요할 때 `Update-StudioLibraries.ps1`의 갱신 대상을 확인한다. 합성 라이브러리는 Launcher의 `lib/R03`과 `src/Kl.Core/Kl.Core.csproj`, Director의 `lib/Composition`에도 반영한다. 두 템플릿의 빌드 전 검사는 기본적으로 Launcher의 라이브러리를 사용한다. 다른 경로는 `KED_AUTHORING`으로 지정한다.

Workbench를 배포할 때는 테스트 후 커밋한 다음 Launcher의 `workbench.lock.json`에 커밋과 버전을 함께 고정한다. `Prepare-Workbench.ps1 -Pinned`로 실행 파일과 `workbench.json`을 같은 빌드에서 준비한다. 소스 빌드와 기존 RefinePreview는 별개다.

### 사용처 회귀 테스트만 빠르게 실행하기

이 PC에서 `ked-launcher`를 현재 폴더로 두고 실행한다. 샘플 기반 테스트는 `KWB_STUDIO_SAMPLES`가 없으면 일부가 건너뛰어진다. 테스트가 임시 폴더로 복사해 검사한다.

```powershell
$env:KWB_STUDIO_SAMPLES = (Resolve-Path ../ked-workbench/artifacts/RefineSamples).Path
dotnet test ../ked-workbench/tests/Kwb.Tests -c Release --no-restore --filter "FullyQualifiedName~ReferenceShelfTests"
```

### 대사 다음 빈 줄 삭제 · 0.1.33

- Workbench `242a1a9`에서 대사 끝의 숨은 `#line:` 바로 다음에 빈 줄이 있으면 빈 줄 맨 앞의 Backspace나 대사 끝의 Delete로 지울 수 있다. `ScriptBox.RemoveBlankAfterId`가 숨은 ID 뒤의 줄바꿈과 공백만 지우고 커서를 대사의 보이는 끝으로 돌린다. 다음 줄에 내용이 있으면 합치기를 막고 LineId 안내를 표시한다. 숨은 명령과 범위 선택의 보호는 유지한다.
- `ScriptViewTests`에서 빈 `@start`를 지운 다음의 키 입력, CRLF·LF, 공백과 탭, 읽기 전용, 실행 취소·다시 실행, 작품 사본에 저장한 원문을 확인한다. 기존 접기와 복사 테스트는 편집 전 명령 수와 카메라 값을 전제로 하므로 `CleanupSamples`에서 실행한다.
- Workbench 235건, 실사용 작품 사본과 Director 연동 14건, 런처 111건, Cycle 연동 2건이 통과했다.

### 완본에서 오디오 미리 듣기 · 0.1.32

- Workbench `02327a5`에서 완본의 `bgm`, `sfx`, `voice` 파일 키를 클릭하거나 Ctrl+Space를 누른다. 세 명령은 같은 오디오 인덱스를 쓴다. `ScriptAudioPicker`는 유효한 WAV 키를 검색하고 화면에 보이는 페이지의 길이만 읽는다. ▶와 Space로 듣고 파일 이름이나 Enter로 적용한다. 선택을 확정하기 전에는 완본을 변경하지 않는다.
- `ked-story-assets`의 `bef4289`에서 `AudioPreview`에 재생 위치, 음량, 반복을 추가했다. Workbench의 `lib/R03/KedStoryAssets.dll`과 해시를 갱신했다. 하단 소재 목록과 선택기는 한 번에 한 파일만 듣고 해당 창의 미리 듣기 음량을 공유한다. 실행 취소·다시 실행 후 인자 안내가 다음 명령을 가리는 문제도 고쳤다.
- 런타임의 `LineVoiceController.FindLineVoiceKey`는 `@start`에서 마지막으로 유효한 `voice`를 백로그에 연결한다. 뒤의 `stop_voice`는 연결을 해제한다. 이번 작업은 수동 선택을 지원하며 대사 ID 기반 일괄 연결은 구현하지 않았다.
- 소재 116건, Workbench 229건, 별도 사본 검사 13건, 런처 111건, Cycle 연동 2건이 통과했다. 가상 출력 장치로 편집을 검증하고 Windows 기본 출력에서 무음 WAV로 일시 정지, 위치 이동, 이어 듣기와 종료를 확인했다. `../ked-workbench/artifacts/KedScriptTests/shots32/`의 `AudioPicker.png`와 `VoicePicker.png`를 참고한다. 테스트용 보이스 하위 폴더는 작품의 임시 사본에만 만들었다.

### 완본에서 이징 곡선 선택 · 0.1.31

- Workbench `31b4bb3`에서 이징 인자를 클릭하거나 Ctrl+Space로 35종 곡선을 비교할 수 있다. 이징을 생략했다면 앞 인자들을 채우고 길이를 클릭해 **이징 ▾**에서 추가한다. 확정할 때만 해당 인자의 텍스트를 바꾸며 한 번에 실행 취소할 수 있다.
- `ScriptEasePicker`가 런타임의 `EaseFunctions.Evaluate`로 곡선과 시점별 진행률을 그린다. 마우스를 움직이면 임시 장면의 명령 구간을 샘플링한다. 길이가 0이거나 무대가 지원하지 않는 효과는 곡선만 확인한다. Esc로 취소한다.
- 무대는 명령 명세가 지정한 `ArgKind.Ease` 위치에서 이징을 읽는다. `stage.dim`처럼 뒤에 다른 인자가 오는 명령도 처리한다. `../ked-workbench/artifacts/KedScriptTests/shots31/`의 `EaseCurves.png`와 `EaseOvershoot.png`를 참고한다.
- Workbench 223건, 별도 사본 검사 7건, 런처 111건, Cycle 연동 2건이 통과했다. 실행본의 내장 버전과 커밋, Workbench 파일 해시, Director 0.14.2 실행 파일도 확인했다.

### 완본에서 스프라이트 교체 · 0.1.30

- Workbench `66ab9d7`에서 **직접 편집** 중 그림 인자를 클릭하거나 Ctrl+Space를 눌러 썸네일을 연다. 현재 페이지의 이미지만 읽고 창을 닫을 때 해제한다. 방향키나 마우스로 후보를 살펴보며 Enter·Tab·클릭으로 선택한다. Esc로 취소한다. 그림 모음이 크면 휠과 PageUp·PageDown으로 페이지를 넘긴다.
- `ScriptSprites.For`는 명령의 `Field.Catalog`를 기준으로 `StageLibrary`에서 후보를 추린다. 배역은 같은 줄의 인자를 보고, 표정 변경은 해당 줄의 `StageScene.Before`와 `TryResolveSlot`으로 직전의 캐릭터·포즈를 찾는다. 이모지는 파일명 대신 연결된 모션 이름을 쓴다. 그림을 고르면 선택한 인자의 원문 범위만 교체한다.
- 무대 미리보기에서 배경이나 인물이 등장 전이라도 마우스로 가리키는 동안에는 해당 슬롯을 불투명하게 그린다. 실제 페이드나 위치 명령은 건드리지 않는다. 팝업·컷인·이모지 등 무대에 나오지 않는 효과는 썸네일과 게임에서 확인한다.
- Story Tools `176ee42`에서 `StudioYarn`이 `//` 뒤의 주석 때문에 완본 저장을 거부하는 문제를 고쳤다. 명령 닫힘을 검사할 때만 주석을 제외한다. 원본의 주석은 유지한다. Workbench와 Launcher의 `lib/R03/St.Authoring.dll` 및 해시를 함께 갱신했다. Director 실행본은 0.1.28에서 제공한 저장·복구 수정본과 같다.
- Story Tools 228건, Workbench 206건과 별도 사본 검사 6건, 런처 111건과 Cycle 연동 2건이 통과했다. `../ked-workbench/artifacts/KedScriptTests/shots30/SpriteHover.png`에서 배경 미리보기를 볼 수 있다. 표정 교체 검사는 임시 폴더에만 같은 그림을 두 번호로 복사해서 수행했다.

### 완본 자동완성과 숫자 조절 · 0.1.29

- Workbench `57ce9af`에서 직접 편집 중 비트 안의 명령을 완성한다. `s1.`, `bg_main.`, `camera.`처럼 입력하거나 Ctrl+Space를 누른다. `StageCommandSpecTable`과 `KedCommands.Name`을 함께 사용하고 대상이 앞에 오는 명령은 대상 인자를 제외해 안내한다. `motion`처럼 생략 가능한 낱말이 있는 명령은 `Bind`로 위치를 찾는다.
- `ScriptArgument`는 원문 범위와 `CommandArgSpec`을 보관한다. 슬라이더를 끌 때는 표시와 무대만 갱신하고 마우스를 놓을 때만 원문 숫자를 교체한다. Esc나 포인터 캡처 해제 시 미리보기를 취소한다. 표정·배경 등 이름 인자는 `Field.Catalog`로 구별하며 썸네일 선택기는 0.1.30에서 추가했다.
- 실행본은 기존 Director 0.14.2의 저장·복구 수정본을 사용한다. 0.1.29의 Workbench 회귀 검사 194건, 변환 작품 사본을 사용한 별도 검사 5건이 통과했다. 후자에는 Director 연동 2건과 편집·저장 재검사가 포함된다.
- 새 실행본으로 런처 검사 111건과 Cycle 연동 재검사 2건이 통과했다. 편집기 화면은 `../ked-workbench/artifacts/KedScriptTests/shots29/Assist*.png`에서 확인할 수 있다.

### 변환 직후 자동 반영과 Director 저장·복구 · 0.1.28

- Workbench `9c3fdcb`의 `ScriptConversion.cs`를 런처의 `Convert-KedScript.ps1`에서 호출한다. 사본의 연출·재생본·합성 기록과 `.ked-sync.json`, `.ked-stage-basis.json`을 같은 트랜잭션으로 반영한다. 최초 실행 전 `CheckCurrent`와 `NeedsStagePublish`까지 검사한다. [복구 도구 사용법](KED-SCRIPT.ko.md#기존-작품을-사본으로-변환하기)을 참고한다.
- 실사용 Classic은 이후 저장으로 동기화 기록이 정상이라 수정하지 않았다. Cycle은 원본에서 만든 결과와 일치하는지 확인하고 이전 지문을 별도 백업한 뒤 두 기록만 갱신했다. 두 작품 모두 정상이다.
- Director `0309bb33`의 `WorkspaceSave.cs`는 대사 선택이 없을 때 원고 안의 유효한 대사 ID를 사용한다. Workbench는 연출 재검토용 이전 문구를 남기면서 새 에피소드도 만드는 경우 합성기에서 계산한 연출과 게임 파일 지문 두 개를 검사한다. 저장 보류 이유는 같은 요청의 `saveReason`으로 확인한다.
- Director의 `WorkspaceDraft.cs`에서 원고·구조·번역이 포함된 초안을 저장한다. 저장 실패 후 **저장하고 닫기**는 창을 유지한다. 초안 복구는 저장본이 그대로인 경우에만 제안한다. 이전 버전에는 이 초안이 없었다.
- 회귀 검사는 `ObjectScriptTests.cs`의 최초 열기 및 기존 대사 수정과 에피소드 추가, `DirectorIntegration.cs`의 `FirstSaveAndCancel`과 `NewSceneAndEpisodeSaveWithoutSelectedLine`에 있다. Director 연결 두 검사는 별도 테스트 프로세스에서 실행한다. `KWB_DIRECTOR_TESTS`, `KWB_WRITER`와 `KWB_STUDIO_SAMPLES`를 지정한다.

### 객체 중심 완본 · 0.1.27

1. Launcher `4f3992d`에서 공개 명령 87개를 조사하고 `de4667f`에서 문법과 5단계 검증 기준을 정했다. 일반적인 첫 비트는 `@in`만 쓰고 문장 중간에서는 `[@a]`를 쓴다. 무언 대사와 여러 앞 비트는 위치를 명시한다.
2. Presentation Runtime `da55ba9a`와 `ce37406b`에서 변환, 원본 행 대응, 런타임 직접 판독을 구현했다. Story Tools `44ab8a9`의 합성기는 객체 문법을 연출 원본에 유지한다. 두 저장소의 공통 파서와 명령 목록이 달라지지 않게 한다.
3. Workbench `8010000`과 `8fbeab0`에서 완본의 실제 문서와 저장을 연결했다. 접기·필터, F2, 명령 수정, 타임라인과 이력 이동은 원본 행을 사용한다. Director `130bb3bd`와 런처도 같은 합성 라이브러리를 쓴다. 런처의 배역 초안은 객체 문법으로 만든다.
4. `story/staging/*.yarn`이 편집용이다. `game/script/*.yarn`은 기존 Player용으로 컴파일한다. 새 장면을 저장할 때 컴파일한 원본과 재생 파일을 바이트 단위로 대조한다. [변환 도구](../Convert-KedScript.ps1)로 Classic 1개와 Cycle 8개 장면을 사본에서 변환하고 재합성을 확인했다. 기존 설치나 Unity Player는 교체하지 않았다.
5. 런타임 683건, Story Tools 887건, Director 원고 959건, Workbench 173건과 별도 첫 저장 1건, 런처 코어 458건과 추가 검사 2건, 런처 화면 111건과 Cycle 2건이 통과했다. 변환 사본에서 저장 후 객체 이력 복원도 재확인했다. 런처의 외부 템플릿 편집기 수동 여백 저장 검사는 실행하지 않았다. 로그와 화면은 `../ked-workbench/artifacts/KedScriptTests/`에 있다.

### 객체 이력 조회·분석·편집 · 0.1.26

1. Workbench `40bb752`에서 무대 객체의 **이력**을 열면 카메라 또는 인물·배경 슬롯의 명령을 현재 완본에서 읽는다. 장면 시작부터 열었던 대사와 프레임까지의 범위를 유지한다. 행을 클릭하면 완본과 타임라인, 무대가 함께 이동한다. **원래 위치**로 돌아갈 수 있다.
2. Presentation Runtime `a4912006`의 `StageTimeline.Inspector`가 명령별 직전 상태와 목표값, 변경한 속성을 제공한다. Workbench `08f61ca`에서 미리보기 DLL과 지문을 갱신하고 속성 복수 선택, 현재 상태, 진행·중단 표시를 추가했다. 경로와 대사 간 상태는 무대 미리보기 기준이다. 계산할 수 없는 모션은 **미리보기 제외**로 표시한다.
3. Workbench `152846f`에서 같은 속성의 이전·다음 명령 이동, 원문 한 줄 복사, 더블클릭과 Enter로 개별 명령 편집을 연결했다. 이력은 완본 입력과 실행 취소·다시 실행에 따라 다시 계산한다. [사용법](GUIDE.md#한-객체의-연출-이력-확인하기)과 [계산 기준](STUDIO-TIMELINE.ko.md#장면에서-한-객체의-이력-확인하기)을 참고한다.

Presentation Runtime 666건, Workbench 171건(Director 첫 저장·취소 포함), 런처와 Classic 연결 111건, Cycle 추가 연결 2건이 통과했다. 임시 사본에서 같은 시각의 명령 구분, 다른 분기 제외, 겹친 명령의 중간값과 중단 시점, 원문 복사, 명령 변경 후 다음 명령의 직전 값 갱신, Ctrl+Z·Y 및 원래 위치 복귀를 확인했다. 런처 내장 고정 버전과 Workbench 커밋, 실행 파일 SHA-256을 대조했다. 로그와 화면은 `../ked-workbench/artifacts/ObjectTests`와 그 아래 `shots/`에 있다.

### 소재 목록 통합 · 0.1.25

Workbench `05a791b`에서 소재 목록과 무대 객체를 함께 유지하고 Story Assets `97adf6d`와 `3652c0a`의 `AssetsView.ForShelf`를 사용한다. 확인창과 전체 검색이 필요할 때만 덮어 표시한다. 기존 단축키 설정과 런처의 `Editor assets` 요청은 소재 검색칸으로 이어진다.

배경·그림 PNG와 오디오 WAV 추가를 지원한다. 인물은 기존 표정 파일을 교체할 수 있다. 완본 직접 편집 중에는 추가와 교체가 잠긴다. 교체는 키를 유지하며 같은 키를 쓰는 모든 장면에 영향을 준다. 추가·교체 후 현재 프레임과 유효한 임시 배정을 유지한다. **다시 읽기**는 기존처럼 임시 배정을 해제한다.

Story Assets 115건, Workbench 165건, 런처 111건과 Cycle 추가 연동 2건이 통과했다. 임시 사본에서 우클릭한 파일의 교체 취소, 새 소재 선택과 11프레임 및 임시 배정 유지, 저장본과 편집본의 사용처 구분을 확인했다. Classic과 Cycle에서 연속으로 보낸 `Editor assets` 요청을 처리했다. 테스트 로그와 화면은 `../ked-workbench/artifacts/MaterialsTests`에 있다.

### 객체별 트랙과 선택 동기화 · 0.1.24

Workbench `7a83f89`에서 객체와 속성별로 트랙을 묶었다. 같은 프레임에서 시작하는 명령과 진행 시간이 겹치는 명령은 별도 행으로 나눈다. 드래그 중에는 행 구성을 유지하고 적용 후에 다시 배치한다. 객체 이름 옆 화살표로 접는다. 초기 슬롯 선언은 기본으로 접힌다. 완본에서 명령을 선택하면 해당 객체를 펼쳐 선택 위치를 보여 준다.

`StageScene.Focus`와 타임라인이 명령의 실제 시작 시각을 공유한다. 같은 행에 명령이 여러 개 있어도 원본 행으로 구분하고 빈 공간 더블클릭은 편집창을 열지 않는다.

여름 주파수 사본에서 첫 대사의 명령 38개가 기본 17행, 슬롯 선언까지 펼치면 28행으로 표시됐다. 인물 `s1`의 명령 14개는 6행에 나뉜다. 2,730가지 이동과 저장 후 다시 읽기를 확인했다. Workbench 회귀 162개, Director 첫 저장·취소 1개, Launcher 화면 및 Classic 연결 111개, Cycle 연결 2개가 통과했다. 로그는 `../ked-workbench/artifacts/TracksTests/`, 화면은 그 아래 `shots/Timeline.png`, `shots/FoldActor.png`, `shots/TrackOverlap.png`에 있다.

### 타임라인과 개별 명령 편집 · 0.1.23

Workbench `e397bfe`에서 타임라인을 정리했다. 상단 리소스는 저장된 작품의 리소스 관리 화면으로 전환하므로 유지했다. 타임라인의 필터, 접기, 높이, 배율, 앞뒤 이동 버튼과 중복 시간 표시는 제거했다. 명령 더블클릭은 `CompanionWindow.KeyEdit.cs`와 `StageSheet.Edit.cs`에서 명세의 인자와 원문 행을 연결한다. 무대에서 여러 속성을 편집하는 설정과 독립적으로 한 행씩 변경한다.

기존에는 첫 단어와 마지막 단어만 표시했다. 실제 시간도 달라질 수 있었다. `LineTimetable`과 재생 측 `InlineCommandTrack`에서 일반 연출은 타이핑과 병행하지만 `pause`와 대기형 화면 덮개는 `gap`과 함께 다음 비트가 열릴 때를 제한한다. 비트의 생성·삭제로 대기 지점이 달라지지 않게 처리한다. 마지막 명령을 옮길 때 필요한 경우 `<<gap a 0fr>>`로 대기 지점을 유지한다. 변경 후 원문에서 시간표를 다시 만들어 타이핑과 다른 명령의 시작을 검증한다.

여름 주파수의 임시 사본에서 첫 대사의 슬롯 선언을 제외한 26개 연출 명령을 각각 105개 다른 프레임으로 옮겨 총 2,730개 후보를 검증했다. `at a depth`를 33fr에서 -2fr로 옮겨 저장한 뒤 다시 읽어도 ‘마이’가 33fr에 표시됐다. Workbench 회귀 157개, Director 첫 저장·취소 1개, Launcher 화면 및 Classic 연결 111개, Cycle 연결 2개가 통과했다. 로그는 `../ked-workbench/artifacts/TimelineTests/`, 화면은 그 아래 `shots/Timeline.png`, `shots/EditKey.png`, `shots/TimelineNarrow.png`에 있다.

### 대사와 비트 접기 · 0.1.22

Workbench `d5be837` 기준 회귀 154개, Director 첫 저장·취소 1개, Launcher 화면 및 Classic 연결 111개, Cycle 연결 2개가 통과했다. 여름 주파수 실사용 작품의 임시 사본에서도 비트 접기와 카메라·배경 동시 선택, 전체 연출 복사를 확인했다. 로그는 `../ked-workbench/artifacts/FoldTests/`, 화면은 그 아래 `shots/SceneBeat.png`, `SceneFold.png`, `SceneMulti.png`에 있다.

`ScriptFolds.cs`가 줄 ID와 앵커로 상태를 관리한다. ID 발급 전에는 문서의 대사 줄을 사용한다. `ScriptFoldMargin.cs`가 대사와 비트별 버튼을 그린다. `ScriptPresentation.cs`는 요약 줄을 표시하는 범위와 복사·편집에서 제외할 범위를 구분한다. 검색과 붙여넣기는 해당 대사·비트와 필요한 종류만 열어 준다. `ScriptFoldTests.cs`는 실제 클릭, 편집 보호, 복사, 실행 취소와 저장을 확인한다.

### 실행 취소와 다시 실행 · 0.1.21

Workbench `4a15fb7` 기준 회귀 152개, Director 첫 저장·취소 1개, Launcher 화면 및 Classic 연결 111개, Cycle 연결 2개가 통과했다. 테스트 로그는 `../ked-workbench/artifacts/HistoryTests/`의 `final.log`, `final-director.log`, `launcher.log`, `launcher-cycle.log`에 있다.

창의 `CompanionWindow.Script.cs`에서 단축키를 받아 AvaloniaEdit의 문서 기록을 한 번만 이동한다. `ScriptBox.AcceptSave`는 저장 시 발급한 줄 ID와 불필요한 비트 표지 정리를 직전 편집에 묶는다. 실행 취소 후 변경을 게임에 반영하려면 다시 저장한다. `StorySync`는 현재 편집 세션에서 저장으로 삭제된 줄만 추적한다. `StudioScript.Apply`가 같은 파일과 노드에서 실행 취소나 다시 실행으로 되살아난 줄의 ID와 번역을 복구한다.

### 완본 편집기 검증 · 0.1.20

Workbench의 일반 회귀 149개와 별도 Director 첫 저장·취소 1개가 통과했다. 고정 커밋 `37ff12b`로 빌드한 실행본으로 Launcher 화면 및 Classic 연결 111개와 Cycle 연결 2개도 통과했다. 로그는 `../ked-workbench/artifacts/ScriptViews/final*.log`에 있다.

편집기 테스트는 고정 문구와 연출이 있는 초기 샘플을 사용한다. 아래 환경 변수는 현재 PowerShell 세션에서만 쓰며, `KL_RENDER_DIR`을 설정하면 Skia로 렌더링한다.

```powershell
$env:KWB_STUDIO_SAMPLES = (Resolve-Path ../ked-workbench/artifacts/CleanupSamples).Path
$env:KL_RENDER_DIR = (Resolve-Path ../ked-workbench/artifacts/ScriptViews/shots).Path
dotnet test ../ked-workbench/tests/Kwb.Tests -c Release -m:1 --no-restore --filter "FullyQualifiedName~ScriptViewTests|FullyQualifiedName~ColumnTests"
```

실사용하던 여름 주파수 작품은 별도 임시 사본으로 확인했다. 헤드폰 장면에서 카메라 필터를 켜고 끌 때 대사 위치가 유지되고, 카메라 3줄과 연출 전체 11줄이 각각 원문 순서대로 복사됐다. 당시 화면은 `../ked-workbench/artifacts/ScriptViews/shots/Scene.png`와 `SceneCamera.png`에 있다. 한글 입력과 저장은 자동 테스트로 확인했다. Windows 한글 IME 조합 중의 동작은 실기 확인이 남았다.

### 이전 검증 기록 · 0.1.19

| 범위 | 결과 |
|---|---|
| Story Assets / Story Tools | 114개 / 884개 통과 |
| Director | 원고 959개, 화면 888개 통과. 연결 명령 정리 후 관련 테스트 15개와 두 템플릿의 저장·연출 삭제 승인·보관 검사를 추가 실행했다. |
| Workbench | 147개와 첫 저장·취소 1개 통과. 별도의 실사용 사본에서 관련 테스트 51개를 다시 확인했다. |
| Launcher | Core 460개 통과. Template Editor에서 여백 변경·저장·종료가 필요한 수동 테스트 1개는 미실행. 화면 및 연결 111개와 Cycle 2개 통과. |
| 배포와 템플릿 | 오프라인 ZIP을 풀어 5개와 Cycle 2개 통과. 두 템플릿 빌드 전 검사, 기본 작품·샘플 총 4종, Classic Player 압축 전후 재생을 확인했다. |

실행별 숫자에는 중복 검증이 포함된다. 상세 환경과 제한은 [Director 저장과 내장 합성](DIRECTOR-COMPOSITION.ko.md)을 참고한다. 배포용 `St.Authoring.dll`은 세 소비 저장소에서 동일하다. 정리 커밋 직전 빌드여서 제품 버전에 이전 커밋이 표시되지만 커밋 후 빌드와 메서드 실행 코드 및 리소스를 대조했다.

## 새 채팅 첫 메시지 예시

> `ked-launcher/docs/KED-STUDIO-HANDOFF.ko.md`를 먼저 읽어 주세요. Workbench 0.1.33의 로컬 실사용본을 기준으로 개선을 이어갑니다. 아래에 설명하는 증상을 현재 코드에서 확인한 다음, 관련 저장소별 변경 순서를 정리하고 구현·검증·커밋까지 진행해 주세요.

기능별 상세 설명은 [편집 무대와 타임라인](STUDIO-TIMELINE.ko.md), [사용 안내](GUIDE.md), [Workbench 빌드·배포](WORKBENCH.ko.md), 형제 저장소의 `ked-workbench/README.md`를 참고한다. 초기 설계 문서의 두 편집기 동시 연결 설명은 이전 구현 기록이다.
