# Director 저장과 외부 합성기 조사

Workbench 0.1.17 기준으로 연출 편집 창과 합성기의 역할을 나누어 확인했다. 이미 연출한 작품을 저장하려면 현재 Story Tools 패키지가 필요하다. 연출 창을 열어 둘 필요는 없다.

## 어디서 무엇을 실행하는가

| 작업 | 합성을 맡는 코드 | 설치한 `st.exe` |
|---|---|---|
| Workbench에서 Director의 저장 요청 처리 | `Kwb.Core/WorkspaceSave.cs` → `StorySync.SaveCore` → `ComposeWorkspace` | 기존 연출 또는 새 장면 기본 슬롯이 있을 때 실행 |
| 독립 Director로 KED 작품 저장 | `Vn.Authoring/Serialization/DirectorSave.cs` → `Chapters/ExportDelivery.cs` → `Composing/StComposer.cs` | 활성 연출 파일이 있을 때 `st.txt`에서 실행 파일을 찾아 호출 |
| 편집기의 작업본을 완본에 실시간 표시 | `Kwb.Core/WorkingText.cs`의 `LayerComposer.Compose` | 사용하지 않음 |
| Workbench 완본 직접 저장 및 연출 반영 | `Kwb.Core/StudioScript.cs`, `StagingSync.cs`의 `ComposeFolder.Run` | 사용하지 않음 |
| 무대 하단과 상단 리소스 사용처 | 현재 완본의 `ScriptAssets.UsesIn`, 관리 화면의 `ScriptAssets.Read` | 사용하지 않음 |
| 런처의 연출 초안과 리소스 검사 | [CastingDraft](../src/Kl.Core/CastingDraft.cs)와 [ScriptReferences](../src/Kl.Core/ScriptReferences.cs)가 동봉한 `St.Cli.StCli.Run`을 직접 호출 | 별도 프로세스를 띄우지 않음 |

## Workbench에서 Director를 열고 저장할 때

1. [런처](../src/Kl.Core/LauncherSession.Workbench.cs)는 선택한 Story Tools 설치 경로에서 편집기와 그 옆의 `st.exe`를 찾는다. 편집기 실행 파일을 확인해야 합성기 경로와 지문도 전달한다. 지금 구조에서는 편집기만 제거하고 같은 폴더에 합성기를 남겨도 전달되지 않는다.
2. Director는 Workbench에 저장 요청을 보낸다. Workbench는 기존 원본 지문과 출력 소유권을 확인하고 작품 아래 임시 사본을 만든다. 연결된 연출 편집기가 있으면 쓰기를 잠시 멈춘다.
3. Director가 요청받은 사본에 `DirectorSave.ExportCopy`로 원고와 대사를 내보낸다. 이 호출은 합성기를 전달하지 않는다. Workbench가 대사 내보내기 다음 단계를 맡는다.
4. `StorySync.SaveCore`는 기존 `story/staging/*.yarn` 중 `.retired.yarn`을 제외한 파일이 하나라도 있거나, `SeedNewScenes`가 새 장면에 기본 슬롯을 썼으면 합성을 요청한다. 두 조건이 모두 거짓이면 합성기를 호출하지 않는다. 새 장면은 이전 대사 출력과 완본 모두에 그 파일명이 없고, 첫 줄에 실제 초기화 명령이 추가된 경우다.
5. Workbench가 합성기 지문을 대조하고 `st.exe compose <사본의 story/staging> --json --utf8`을 실행한다. 제한 시간은 11.5초다. 경로·출력 소유자·실행 결과·충돌·이동된 beat를 검사한다. 대사 변경으로 재검토할 줄과 저장할 수 없는 오류를 구분한다.
6. 새 완본, 출력 기록, 줄 ID와 원본 변경 여부를 검사하고 사본의 허용된 변경을 한 번에 반영한다. 실패하면 원본을 유지한다. 열린 연출 편집기는 성공 시 새 저장본을 읽고 실패 시 기존 작업을 재개한다.

## 확인한 범위

- `ked-workbench/tests/Kwb.Tests/DirectorCompositionTests.cs`에서 Classic 사본으로 연출 편집기와 합성기 없이 Director 저장 통신을 재현했다. 내보내기 뒤 응답은 `tools`였고 작품 지문이 바뀌지 않았다. 이 테스트는 Director의 내보내기 함수를 사용하고 통신 상대는 테스트용으로 구성한다.
- 별도 Classic 사본 두 개에서 같은 대사 변경을 각각 설치된 0.4.1의 합성기와 Workbench 내장 `ComposeFolder.Run`에 전달했다. 둘 다 저장에 성공했고 결과 메시지와 `StorySync.Revision`이 일치했다. 이 지문은 원고·연출·완본·관련 JSON 기록을 포함한다. 에셋과 모든 파일을 비교하는 검사는 아니다.
- `InstalledTests.SaveWithRealComposer`는 잘못된 줄 ID로 저장에 실패한 뒤 정상 재시도하는 경로를 검사한다. `StageNewSceneIsSeededOnTheFirstDirectorSave`는 새 장면의 초기 카메라·슬롯 13개와 기존 완본 보존을 검사한다. `FirstSaveAndCancel`은 Director 화면의 저장, 완본 재편집 반영과 취소를 검사한다.
- 이번 비교로 분기, 카드, 충돌, 삭제, 타이밍 보정 등 모든 프로젝트에서 두 구현의 결과가 같다고 결론 내릴 수는 없다. 독립 Director의 호출은 소스에서 확인했다.

## 전환 순서 제안

1. Workbench의 Director 저장부터 내장 합성으로 바꾼다. 사본과 출력 소유권 검증, 변경된 beat 거부, 재검토 줄 안내, 저장 직전 재검사와 일괄 반영을 유지한다. 현재의 `StudioScript.Check`만 호출하면 모든 검증이 보존되지 않는다.
2. Classic과 Cycle에서 신규 장면, 연출이 없는 원고, 마지막 연출 삭제, 기존 카드와 주석, 분기, 실패 후 재시도를 비교한다. Story Tools를 설치하지 않은 상태에서 Director 저장 → 완본 편집 → Director 재열기까지 검증한다.
3. 독립 Director에서 기존 KED 작품을 계속 저장할 수 있도록 합성 모듈을 공유하거나 KED 작품의 저장을 Workbench로 전달한다. 독립 Director의 별도 원고 작성·내보내기 기능은 구분한다.
4. 두 경로에서 외부 의존을 해소한 뒤 연출 창과 설치 역할, 실행 파일 위치 등록, 편집권 협상과 갱신 통신을 정리한다. 줄 단위 북마크와 상태 관리, 전담 연출 작업 흐름은 이식 범위에서 제외한다. 기존 작품의 연출 원본과 공용 라이브러리는 보존한다.
