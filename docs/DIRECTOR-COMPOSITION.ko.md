# Director 저장과 Workbench 내장 합성

Workbench 0.1.18부터 Studio에서 연 Director의 저장은 Workbench가 관리한다. 연출 명령은 무대와 도프시트, 완본에서 편집한다. 커맨드 목록은 F2로 연다. Story Tools를 따로 설치하거나 `st.exe` 경로를 지정할 필요가 없다.

## 원본과 편집 권한

| 구분 | 저장 위치와 동작 |
|---|---|
| 원고 | Director가 `story/project.vnproject.json`을 관리하고 대사를 `story/exported/yarn`으로 내보낸다. |
| 연출 | Workbench가 `story/staging`의 연출과 원고를 줄 ID로 연결한다. 기존 연출과 보관 기록을 유지한다. |
| 완본 | 저장한 재생본은 `game/script`에 있다. 연결된 Director의 미저장 입력은 기존 연출과 함께 화면에 임시로 표시한다. |
| 직접 편집 | Workbench가 작품 편집권을 얻고 연결된 Director의 잠금을 확인한다. Ctrl+S로 원고·연출·재생본을 저장한다. **편집 완료** 시 Director의 재읽기 확인 후 잠금을 해제한다. |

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
3. **ked-story-assets**에서 실행 파일을 통한 사용처 조회 경로를 제거했다. **ked-story-tools**는 합성, 명령 사양, 카탈로그, 사용처 조회 라이브러리를 제공한다. 기존 화면은 회귀 테스트용으로만 빌드한다.
4. **ked-workbench**의 독립 연출 버튼, Ctrl+Shift+5, 연출 창 잠금 및 동기화 통신을 제거했다. **ked-launcher**는 이전 설정의 연출 도구와 합성기 등록을 무시한다. 설치 파일과 선택 기록은 삭제하지 않는다.
5. 런처와 Workbench의 시작 계약 및 고정 버전을 함께 갱신했다. [오프라인 패키지](templates/VERIFICATION.md)에도 Workbench와 Director를 포함한다.

런처의 [연출 초안](../src/Kl.Core/CastingDraft.cs)과 [사용처 검사](../src/Kl.Core/ScriptReferences.cs)는 호환 라이브러리 `st.dll`의 함수를 호출한다. 이 라이브러리에는 실행 진입점이 없다. 줄 단위 북마크, 작업 상태 UI와 별도 연출 담당자용 작업 흐름은 이관하지 않았다.

## 검증 범위

- `DirectorCompositionTests.HostedDirectorSavesWithOnlyWriterInstalled`는 Director의 실제 내보내기 함수와 테스트용 통신 상대를 사용한다. 대사가 바뀌고 기존 카메라 명령이 남는지 확인한다.
- `FirstSaveAndCancel`은 Director 화면을 포함한 저장과 취소를 검사한다. Workbench 테스트는 첫 저장 시 기본 슬롯 생성, 연출 없는 원고, 직접 편집 잠금과 재시도, 분기 및 일정 보존도 검사한다.
- Classic과 Cycle의 시작 작품과 견본에서 대사를 수정하고 기존 출력 보호, 재생본과 배포 ZIP, 템플릿 복원을 확인했다. 실제 실행 파일로 두 템플릿에서 Workbench와 Director 연결, Player 복원을 검사했다.
- 검증에 사용한 Director 0.14.2는 로컬 빌드다. 기존 설치를 자동 교체하지 않는다. 별도 실행한 구형 Director에는 이전 합성기 의존성이 남아 있을 수 있다.
