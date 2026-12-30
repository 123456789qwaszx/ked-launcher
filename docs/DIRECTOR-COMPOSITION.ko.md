# Director 저장과 Workbench 내장 합성

Workbench 0.1.18부터 Studio에서 연 Director의 저장은 Workbench가 관리한다. 연출 명령은 무대와 도프시트, 완본에서 편집한다. 커맨드 목록은 F2로 연다. Story Tools를 따로 설치하거나 `st.exe` 경로를 지정할 필요가 없다.

## 원본과 편집 권한

| 구분 | 저장 위치와 동작 |
|---|---|
| 원고 | Director가 `story/project.vnproject.json`을 관리하고 대사를 `story/exported/yarn`으로 내보낸다. |
| 연출 | Workbench가 `story/staging`의 연출과 원고를 줄 ID로 연결한다. 기존 연출과 보관 기록을 유지한다. |
| 완본 | 저장한 재생본은 `game/script`에 있다. 연결된 Director의 미저장 입력은 기존 연출과 함께 화면에 임시로 표시한다. |
| 직접 편집 | Workbench가 작품 편집권을 얻고 연결된 Director의 잠금을 확인한다. Ctrl+S로 원고·연출·재생본을 저장한다. **편집 완료** 시 Director의 재읽기 확인 후 잠금을 해제한다. |

## 미저장 원고와 종료

Workbench 0.1.28과 함께 제공한 Director에서 **스토리**로 원고를 열면, 완본에 입력 중인 대사를 미리 보여 준다. **미저장 미리보기** 상태에서는 게임에 적용되지 않는다. 새 장면이나 에피소드를 만든 뒤에도 대사를 따로 선택할 필요 없이 Ctrl+S로 원고 전체를 저장한다.

- 변경한 원고가 편집기에 반영되고 2초 동안 추가 변경이 없으면 `.ked/director-draft.json`에 초안을 기록한다. 저장을 요청할 때와 초안을 보관하고 창을 닫을 때도 기록한다. 아직 한글 입력기에서 조합 중인 글자나 확정하지 못한 입력은 포함되지 않을 수 있다.
- **저장하고 닫기**는 저장이 성공하고 입력이 더 남아 있지 않을 때만 창을 닫는다. 실패했을 때는 원인을 확인하고 계속 편집하거나 **초안 보관 후 닫기**를 선택한다.
- 다음에 같은 작품의 **스토리**에서 **초안 복구**를 누른다. 변경 내용을 검토한 뒤 저장한다. 복구 시 원본을 덮어쓰지 않는다. **저장본 열기**를 선택하거나 이미 원본이 바뀐 경우 초안은 `.ked/director-draft-*.json`으로 별도 보관한다.

## Director에서 Ctrl+S를 누른 경우

1. [런처](../src/Kl.Core/LauncherSession.Workbench.cs)가 선택한 Director 실행 파일과 지문을 작업 공간에 전달한다. 외부 편집기 역할은 `writer` 하나다.
2. Workbench의 `WorkspaceSave.SaveDialogue`가 작품과 요청을 확인하고 `StorySync.Save`로 임시 사본을 준비한다.
3. Director는 지정된 사본에 `DirectorSave.ExportCopy`로 원고와 대사를 내보낸다. Workbench는 기존 연출과 새 장면에 필요한 기본 슬롯을 확인한다.
4. 합성이 필요하면 Workbench가 사본의 설정과 명령 사양을 읽어 `ComposeFolder.Run`을 직접 호출한다. 출력 소유권, 합성 오류, 보류 파일, 단어 앵커의 이동과 재검토 줄을 확인한다.
5. Workbench가 저장 직전까지 원본의 외부 변경과 요청 만료 여부를 확인한다. 검증을 통과한 파일만 반영하고 Director에 결과를 반환한다.

| 증상 | 확인할 사항 |
|---|---|
| 완본에만 변경이 보임 | Director 원고 또는 완본 초안이 미저장 상태인지 확인한 뒤 해당 창에서 저장한다. |
| 단어 앵커 확인 요청 | 안내된 파일과 줄 ID에서 변경한 대사와 기존 박자 위치를 확인한다. 앵커가 옮겨지면 자동 저장하지 않는다. |
| 외부 변경 또는 저장 보류 | 원본과 작성 중인 내용을 비교한다. 저장이 보류된 파일은 덮어쓰지 않는다. |
| 재검토 안내 | 저장된 대사와 연출 타이밍을 해당 줄에서 확인한다. |
| 편집 완료 후에도 잠금 유지 | 열린 Director의 상태를 확인하고 Workbench에서 **반영 재시도**를 누른다. |

## 저장소별 전환 순서

1. **ked-workbench**에서 외부 합성기 호출을 내장 합성으로 교체하고 기존 작품의 저장과 재시도를 확인했다.
2. **ked-story-director**에서 외부 프로그램 탐색과 실행을 제거했다. 따로 실행한 Director도 기존 KED 작품을 저장할 수 있도록 같은 합성 라이브러리를 포함한다. 이때만 Director가 사본을 직접 합성한다.
3. **ked-story-assets**에서 실행 파일을 통한 사용처 조회 경로를 제거했다. **ked-story-tools**는 합성, 명령 사양, 카탈로그, 사용처 조회 라이브러리를 제공한다. 이전 편집창과 명령줄 프로젝트는 제거했다.
4. **ked-workbench**의 독립 연출 버튼, Ctrl+Shift+5, 연출 창 잠금 및 동기화 통신을 제거했다. **ked-launcher**는 이전 설정의 연출 도구와 합성기 등록을 무시한다. 설치 파일과 선택 기록은 삭제하지 않는다.
5. 런처와 Workbench의 시작 계약 및 고정 버전을 함께 갱신했다. [오프라인 패키지](templates/VERIFICATION.md)에도 Workbench와 Director를 포함한다.

## Workbench 0.1.19의 공용 라이브러리

런처의 [연출 초안](../src/Kl.Core/CastingDraft.cs)은 St.Authoring의 ComposeFolder.Run으로 합성한다. 보류 파일이나 오류가 있으면 저장을 중단한다. [사용처 검사](../src/Kl.Core/ScriptReferences.cs)는 ScriptAssets.Read가 반환한 작품 경로, ID, 대본 수, 지문과 자료 키를 검증한다. 기존 st.dll과 명령줄 JSON 변환은 제거했다.

Workbench의 상단 리소스 패널과 교체 확인창은 저장된 대본과 템플릿 선언, 이모지와 모션을 함께 확인한다. 하단 사용처 목록은 편집 중인 완본을 검색한다. 일부 자료를 확인할 수 없으면 미사용 판정을 보류한다.

Director와의 통신은 창 활성화와 대사 따라가기를 분리한다. 완본이나 패널에서 대사를 선택하면 Workbench 안에서 이동한다. 저장 동기화, 편집 잠금, 외부 변경 검사는 유지한다.

### 패키지 검사

Classic과 Cycle의 빌드 전 검사는 PowerShell 7.6 이상에서 런처의 lib/R03/St.Authoring.dll을 읽는다. 다른 폴더에서 검사하려면 KED_AUTHORING에 파일 경로를 지정한다. Ked.AssetKeys.dll과 Ked.Presentation.Core.dll, St.Spec.dll도 같은 폴더에 둔다.

런처와 Workbench, Director가 포함하는 St.Authoring.dll은 SHA-256으로 대조한다. 0.1.19 로컬 검증본의 SHA-256은 `38aeac6415b63145e6272c1e3e5d39b28c78c27237e0e5cfa5135eebc87cd89e`이다. 이 파일은 코드 정리 커밋 직전에 빌드해 제품 버전에는 직전 커밋이 표시된다. 정리 후 빌드와 형식·메서드 서명, IL 및 내장 리소스를 대조했다.

## 검증 범위

- `DirectorCompositionTests.HostedDirectorSavesWithOnlyWriterInstalled`는 Director의 실제 내보내기 함수와 테스트용 통신 상대를 사용한다. 대사가 바뀌고 기존 카메라 명령이 남는지 확인한다.
- `FirstSaveAndCancel`은 Director 화면을 포함한 저장과 취소를 검사한다. Workbench 테스트는 첫 저장 시 기본 슬롯 생성, 연출 없는 원고, 직접 편집 잠금과 재시도, 분기 및 일정 보존도 검사한다.
- Classic과 Cycle의 시작 작품과 견본에서 대사를 수정하고 기존 출력 보호, 재생본과 배포 ZIP, 템플릿 복원을 확인했다. 실제 실행 파일로 두 템플릿에서 Workbench와 Director 연결, Player 복원을 검사했다.
- 검증에 사용한 Director 0.14.2는 로컬 빌드다. 기존 설치를 자동 교체하지 않는다. 별도 실행한 구형 Director에는 이전 합성기 의존성이 남아 있을 수 있다.
