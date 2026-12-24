# KED Template Editor 분리 계획

## 새 Codex 채팅에서 시작하기

대상은 새 저장소 `ked-template-editor`와 기존 `ked-launcher`다. 로컬에서 두 저장소를 함께 열고 각 저장소의 지침과 변경 상태를 먼저 확인한다. 사용자는 dev에서 작업하고 단계별 커밋을 원한다. Unity 저장소는 1차에서 읽기 전용 참고 대상으로 둔다. 이 문서는 설계안이며 아직 외부 편집기나 세션 규격이 구현된 상태는 아니다.

목표는 Classic 사본을 외부 편집기로 열어 대화창을 바꾸고, 저장 후 다시 열어 확인하고, 런처에서 v1을 확정한 뒤 선택한 프로젝트에만 적용하는 것이다. v2를 만들어도 기존 프로젝트는 v1에 남아야 한다. 프로젝트의 스토리, 등장인물, 연출, 게임 규칙이나 Workspace 도구 구성은 이 작업에서 변경하지 않는다.

## 현재 코드에서 확인한 경계

확인한 로컬 기준은 ked-launcher cb1cd0e, UIPresentationFlow 273aa92, ked-template-classic 1fd0919, ked-template-cycle b8e592f다. 시작할 때 실제 버전과 차이를 확인한다.

- Launcher의 `src/Kl.Core/LauncherSession.UserTemplates.cs`가 이름과 ID, 원본 ID·버전·지문, 편집본, 확정본과 프로젝트 적용을 담당한다. `OpenUserTemplate`은 현재 `TemplateExample`을 재사용한다. `PublishTemplate`은 저장한 편집본에서 새 스냅샷을 생성한다. `StageLayout`은 선택한 화면 값과 원래 값 복원 정보를 프로젝트에 함께 기록한다. 이 경로를 두 번째로 구현하지 않는다.
- 런처 루트의 `user-templates/<id>/template.json`, `draft/`, `vN/version.json`과 vN의 화면 데이터는 유지한다. 설치된 원본의 Player와 리소스를 공유한다. 사용자 사본은 Unity 프로젝트나 실행 파일 복제본이 아니다.
- 프로젝트의 `ked-player.json`은 원본 실행 버전, `ked-layout.json`은 적용한 사용자 확정본과 복원 정보를 기록한다. Player는 `game/ui/overrides.json`과 참조한 `game/ui/images/<hash>.png`를 읽는다. 이는 확정본을 프로젝트에 적용한 결과다. 프로젝트에서 편집을 다시 열지 않는다.
- `src/Kl.Core/TemplatePackage.cs`에서 배포 대상의 설정과 사용 중인 이미지를 수집한다. 배포본은 런처의 사용자 폴더와 분리되어야 한다.
- Unity의 `UIPresentationFlow/Assets/UIPresentationFlow/Runtime/Presentation/` 아래 `UIPresentationSpec.cs`, `UIResolver.cs`, `Rules/UIVariantResolver.cs`, `Patches/LayoutPatchSpec.cs`를 읽는다. 이미 선택된 View에 테마, 레이아웃, 이미지, 화면 조건별 변형을 적용한다. presentationId는 라우팅 키가 아니다. LayoutPatchSpec의 refId는 화면이 제공한 대상에만 대응한다.
- Classic의 `Assets/Classic/UI/Runtime/KedUIHost.cs`는 화면과 Spec을 연결한다. `Screens/Play/Presentation/Ked.PlayScreenPresentation.asset`에는 UltraWide_HudInBoard 변형이 있다. 기본 레이아웃이 비어 있으면 씬 또는 프리팹의 기본값도 중요하다. SO 하나만으로 모든 좌표와 표시 결과를 복원할 수 없다.
- Classic의 `Assets/Classic/UI/Screens/Play/Playback/ProjectDialogueView.cs`와 `DialogueDesign.cs`, `../Scripts/PlayDialogueBox.cs`가 지원된 외부 값만 읽고 적용한다. ClassicBootstrap과 CycleBootstrap은 배포 실행 시 live를 끈다. 시작할 때 읽는 것과 실행 중 변경 감지는 별개다.

## 책임과 저장 권한

| 담당 | 소유하는 기능 |
|---|---|
| ked-launcher | 카탈로그, 설치·복구, 사본 생성, 편집기 설치·실행·종료 감지, 편집 잠금, 확정, 프로젝트 연결·해제·복원, 배포 |
| ked-template-editor | 한 사본의 화면 선택, 캔버스, 속성, 이미지 가져오기, 실행 취소·다시 실행, 비교·복원, 저장·미저장 확인 |
| 템플릿 제작자와 Unity | 화면 계층, 동작 및 이벤트, SO와 리소스, 지원할 편집 필드와 범위, 런타임 반영, Player 빌드 |
| Player | 실행 시 지원 데이터 검증·적용, 비율 대응과 실제 렌더링, 미지원 값 거절 또는 안전한 기본값 처리 |

새 저장소는 기존 .NET 10과 Avalonia 버전에 맞춘다. 예시는 `src/Kte.App`, `src/Kte.Core`, `tests/Kte.App.Tests`, `tests/Kte.Core.Tests`다. 무거운 도구 플랫폼이나 별도 공용 레포는 우선 만들지 않는다. 양쪽은 상대 저장소의 소스 파일이나 Kl.Core 프로젝트를 직접 참조하지 않고 독립 빌드한다.

### 옮길 코드

- `src/Kl.App/GameEditorPage*.cs`의 캔버스, 입력, 속성, 유효 범위, 이미지 교체, 비교, 이력, 단축키와 저장 확인을 이관한다. `Look`은 필요한 스타일만 추린다. App에서 LauncherSession, ProjectView, 현재 프로젝트와 도구 모음 의존을 제거한다.
- `src/Kl.Core/DialogueDraft.cs`의 편집 이력과 편집 모델을 이관한다. `DialogueData.cs`, `DialoguePicture.cs`에서 편집기에 필요한 명세 읽기·설정 저장·PNG 검사만 독립화한다. 런처는 확정·적용·배포에 필요한 검증을 유지한다. 두 구현은 동일한 입력과 기대 결과를 담은 버전별 테스트 자료로 맞춘다.
- `MainWindow.UserTemplates.cs`의 편집본 열기를 외부 호출로 바꾼다. `TemplateWindow.Examples.cs`의 연습 모드는 별도 임시 사본으로 열며 사용자 확정본으로 승격하지 않는다. 기존 연습 저장 자료를 삭제하지 않는다. 편집기 미설치 때도 카탈로그, 스크린샷, 기존 확정본 사용은 가능해야 한다.
- `MainWindow.GameEditor.cs`, `LauncherSession.Dialogue*.cs`, `LauncherSession.Examples.cs`는 호출처를 점검해 화면 종속 코드만 정리한다. 기존 프로젝트의 설정 읽기, 배포 검증, Player 상태 수신까지 일괄 삭제하지 않는다. 전환 완료 뒤 편집기 동작 테스트는 새 레포로 옮기고 런처에는 실행 계약과 프로젝트 보호 테스트를 둔다.

## 1차 데이터 교환 제안

실행 예시는 `KedTemplateEditor.exe --session "<절대 경로>/session.json"`이다. 런처는 등록한 실행 파일만 실행하고 인수를 개별 전달한다. 세션별 임시 폴더를 사용한다. 아래 필드와 종료 코드는 제안이며 현재 Player 규격은 그대로 사용한다.

```json
{
  "format": "ked-template-edit-session/1",
  "sessionId": "example-session",
  "copyId": "example-copy",
  "displayName": "여름",
  "baseId": "ked-template-classic",
  "baseVersion": "0.7.2",
  "baseFingerprint": "<실제 원본 지문>",
  "input": "input",
  "draft": "draft",
  "result": "result.json"
}
```

1. 런처는 원본 ID·버전·지문과 편집 명세를 확인하고 같은 사본의 중복 편집 및 확정을 막는다. 원본 제거도 편집 중에는 막는다. 세션의 기준 편집본 지문을 런처 쪽에 보관한다.
2. input에는 검증한 `Editor/dialogue.json`, 대화창·이름표 기본 PNG와 필요한 견본 리소스만 준비한다. draft에는 현재 편집본의 설정과 참조 이미지를 복사한다. 원본 설치 폴더, 프로젝트, 확정본, 실행 파일은 쓰기 대상으로 전달하지 않는다.
3. 편집기는 세션 상대 경로만 사용한다. Ctrl+S 때 PNG를 먼저 저장하고 설정을 임시 파일에서 교체한다. 마지막으로 sessionId, 저장 회차, 설정 지문을 result.json에 원자적으로 기록한다. 이 파일은 마지막으로 성공한 저장을 가리킨다. 화면에는 런처 반영 시점을 명시한다.
4. 1차는 종료 시 회수한다. 종료 코드 0은 정상 종료, 나머지는 실패로 취급한다. 정상 종료 시 저장 결과가 없으면 무변경이다. 저장 뒤 추가 수정을 버리고 닫았다면 마지막 저장까지만 반영한다. 닫기 취소는 편집을 계속한다. 비정상 종료 시 기존 편집본을 유지하고 마지막 정상 저장을 복구할 수 있도록 세션을 보관한다.
5. 런처는 결과에 들어 있는 임의 경로를 신뢰하지 않는다. 세션 ID, 원본과 기준 편집본 지문, 허용 필드와 값, PNG 내용과 크기, 경로 이탈과 링크를 검증한다. 설정과 참조 이미지만 일괄 반영한다. 외부 수정 충돌이나 회수 실패 시 덮어쓰지 않고 복구 경로를 안내한다. 세션 폴더 분리는 데이터 계약이며 운영체제의 쓰기 권한 격리를 보장하지 않는다.
6. 런처 종료 시 편집기가 열려 있으면 먼저 닫도록 안내한다. 재시작 시 남은 세션을 점검한다. 확정은 반드시 런처의 별도 명령으로 실행한다. 저장과 확정은 모두 프로젝트를 변경하지 않는다.
7. 실제 Player 미리보기가 필요해지면 런처가 관리하는 임시 견본에 저장값을 적용한다. 기존 프로젝트를 미리보기 대상으로 쓰지 않는다. 시작 단계에서는 파일과 종료 결과만 사용하고 상시 IPC는 도입하지 않는다.

## 편집 범위와 배포 경계

- 1차 대상은 Classic에서 이미 지원하는 대화창 PNG, 아래 여백, 기존 본문 크기다. 비율 선택은 미리보기 전용이다. Cycle의 기존 날짜 위치 등 표시 항목은 지원되는 범위만 보존하고 호감도·회차 규칙은 편집 대상에서 제외한다. 미지원 데이터는 임의로 지우지 않는다.
- 이미 빌드한 Player에서는 실제 런타임이 읽는 필드만 허용한다. 명세만 추가해도 읽는 코드가 없으면 작동하지 않는다. 명세가 없는 빌드는 실행·견본·프로젝트 생성만 제공한다. 설치된 바이너리, .asset, 프리팹, 원본 지문을 편집하지 않는다.
- 이후 특정 화면의 위치 편집이 필요할 때만 Unity 쪽에 필드별 적용 코드를 추가한다. 예컨대 타이틀 메뉴 Y 위치 하나를 안정적인 화면·요소 키와 단위, 허용 범위로 공개한다. 화면 비율별 기존 배치를 먼저 계산하고 노출된 값만 적용한다. 재적용 때 누적 이동이 없도록 기준 배치에서 다시 계산한다. 지원 추가에는 새 Player 빌드가 필요하다.
- 사용자 확정본은 해당 원본 지문에 묶인다. 원본 갱신 시 자동 이전하지 않는다. 이미 내보낸 게임은 그대로 두고 변경된 확정본을 선택해 다시 내보낸다. 원격 테마 패치, Addressables, AssetBundle 수정, 임의 컴포넌트 추가와 범용 SO 직렬화는 보류한다.

## 구현 순서와 완료 조건

1. TE01. 두 저장소의 빌드와 기존 테스트를 기록한다. 세션 파일 예제와 호환성 테스트를 먼저 작성한다. 기존 `tests/fixtures/templates/dialogue`의 상속·전체 설정·거절 사례와 LF 기준 지문을 보존한다.
2. TE02. 새 편집기를 단독 실행한다. Classic 테스트 세션에서 이미지 교체, 여백, 크기, 비교·복원, undo/redo, 저장 후 재열기를 검증한다. 실패한 저장은 이전 데이터를 유지해야 한다.
3. TE03. 런처에서 사본 선택, 세션 생성, 설치된 편집기 실행, 저장 회수, 무변경·충돌·강제 종료 복구를 연결한다. 공백·한글 경로, 잘못된 버전, 같은 사본 동시 실행을 시험한다.
4. TE04. 런처 안의 중복 편집 화면을 정리한다. 연습과 실제 사본이 서로 덮어쓰지 않도록 한다. 미설치, 재설치, 업데이트와 기존 편집본·확정본 호환을 검증한다.
5. TE05. 두 프로젝트에 v1을 적용하고, v2를 확정한 뒤 한 작품만 v2로 바꾼다. 다른 작품의 파일과 실행 결과가 유지되는지 확인한다. v1 복귀, 원본 복원, 런처 재시작, 독립 배포 ZIP에서 화면을 검증한다. 별도 Unity 확장은 이 단계 통과 후 결정한다.

이전 세션에서 런처의 WorkspaceWireTests.ValidatesBindingRejectsReplayAndReconnects 및 TemplateIntegrationTests.HomeThenPreviewThenEditRequiresRealTicketPidLockAndRevision은 변경 전에도 실패했다. 현재 환경에서 재확인하고 새 회귀와 구분한다.
