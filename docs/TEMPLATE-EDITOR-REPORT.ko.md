# 템플릿 편집기 분리 작업 기록 (TE01–TE05)

Launcher에 있던 대화 화면 편집기를 독립 실행 파일 `KedTemplateEditor.exe`로 분리했다. 두 저장소는 .NET 10과 Avalonia를 사용하고 서로의 프로젝트를 참조하지 않는다. Unity Player와 UIPresentationFlow는 기존 기능을 그대로 사용했다.

## 실행 방법

아래 명령은 `ked-launcher` 루트에서 실행한다. 이번 작업에서 편집기를 설치한 대상은 Release 출력 폴더다.

```powershell
dotnet run --project src/Kl.App -c Release -- --manage
```

관리 화면에서 **템플릿 → Classic 또는 Cycle → 화면 편집 연습…**으로 시작할 수 있다. 연습은 `examples`에 따로 저장되며 확정본으로 승격되지 않는다.

실제 사본은 화면 편집을 지원하는 템플릿을 설치한 뒤 **복사본 만들기… → 내가 만든 템플릿 → 편집본 열기**로 연다. 편집기에서 Ctrl+S로 저장하고 정상 종료하면 Launcher가 마지막 저장을 회수한다. **새 버전 확정…**으로 버전을 만들고 원하는 프로젝트에서만 적용한다.

### 기본 dotnet run에서 달라지는 점

| 확인할 현상 | 원인과 조치 |
|---|---|
| 관리 화면이 바로 열리지 않는다 | 일반 실행은 작업 공간 창으로 시작한다. 관리 화면을 바로 열려면 `-- --manage`를 붙인다. 같은 출력 폴더의 Launcher가 이미 실행 중이면 새 인수가 전달되지 않으므로 기존 창의 설정에서 **도구 관리…**를 연다. |
| 편집기 설치 안내가 나온다 | 기본 빌드는 Debug다. Launcher는 자기 실행 폴더 아래의 `tools/template-editor/KedTemplateEditor.exe`만 찾는다. Launcher 빌드가 편집기를 자동으로 설치하지 않는다. |
| Release에서 만든 사본이 보이지 않는다 | 설치 템플릿, 연습 자료, 사용자 사본도 실행 폴더별로 관리한다. 기존 Release 자료를 사용할 때는 Release로 실행한다. |
| 복사본 만들기 버튼이 없다 | 선택한 템플릿이 설치되어 있고 명세의 `editVersion`이 1인지 확인한다. 편집기 설치 여부와 버튼 표시 조건은 별개다. |

Debug에서도 편집하려면 두 저장소를 나란히 둔 상태에서 다음과 같이 설치한다. 편집기 자체는 Release로 빌드해도 된다. 이 명령은 Release의 사용자 사본을 옮기지 않는다.

```powershell
dotnet build src/Kl.App -c Debug
dotnet publish ../ked-template-editor/src/Kte.App -c Release -o artifacts/EditorPublish
./Install-TemplateEditor.ps1 -Published artifacts/EditorPublish -LauncherRoot src/Kl.App/bin/Debug/net10.0
dotnet run --project src/Kl.App -- --manage
```

경로와 시작 화면은 [MainWindow.OpenSession](../src/Kl.App/MainWindow.cs), [WorkspaceStart](../src/Kl.App/WorkspaceStart.cs), [LauncherSession.TemplateEditor](../src/Kl.Core/LauncherSession.TemplateEditor.cs)에서 확인할 수 있다.

## 단계별 변경과 dev 커밋

| 단계 | 작업 | ked-launcher | ked-template-editor |
|---|---|---|---|
| TE01 | 세션 v1 예제와 기존 설정 파일의 LF 기준 지문 검증 | `a37f6e4` | `7f9a245` |
| TE02 | 캔버스, PNG 교체, 여백과 글자 크기, 비교·복원, 실행 취소·다시 실행, 저장 및 닫기 확인 이관 | — | `343dbd3` |
| TE03 | 사본 잠금, 세션 생성, 프로세스 실행, 종료 결과 검증과 충돌 자료 보관 | `5c2c85f` | — |
| TE04 | Launcher 내부 편집 화면 제거, 연습 자료 분리, 설치·교체 스크립트 추가, 회차 규칙 UI 제거 | `ab2872a` | `2115876` |
| TE05 | 프로젝트별 버전 유지, 독립 배포와 실제 편집기 연동 검증, 경로 거절 테스트 및 테마 수정 | `3fd0c80` | `b8f1b7f` |

## 저장과 복구

- Launcher가 `edit-sessions/<sessionId>/session.json`을 만들고 편집기에 절대 경로를 전달한다. 편집기는 `input`의 명세와 견본을 읽고 `draft`에 설정과 참조 이미지를 저장한다.
- 저장 결과는 `result.json`에 세션 ID, 저장 회차, 설정 지문으로 기록한다. 정상 종료 시 Launcher가 원본과 기존 편집본, 허용 필드, 이미지와 결과 지문을 확인한다. 저장 결과가 없으면 사본을 유지한다.
- 같은 사본을 편집하는 동안 중복 편집과 확정을 막는다. 비정상 종료나 외부 수정 충돌 시 기존 편집본을 유지하고 세션을 보관한다. 재시작 시 남은 세션을 안내하며 복구는 수동으로 진행한다.
- 사용자 사본과 확정본은 `user-templates/<id>/draft`와 `vN`에 보관한다. 저장과 확정만으로 프로젝트가 바뀌지 않는다. 프로젝트 적용과 복원은 Launcher가 담당한다.

## 검증 결과

- 변경 전 Launcher에서 Core 433개와 App 87개가 통과했다. 계획서에 기록된 기존 실패 두 건은 재현되지 않았다.
- 분리 후 실제 Classic 패키지를 포함한 Release 전체 실행에서 Launcher Core 437개와 App 85개가 통과했다. 편집기 Core 2개와 App 1개도 통과했다. 이후 추가한 대화형 테스트는 별도로 실행했다. 마지막 수정 후에는 Launcher 관련 테스트 27개와 편집기 3개를 다시 확인했다.
- 공백과 한글이 포함된 테스트 경로에 편집기를 설치하고 재설치했다. 실제 창에서 아래 여백을 46에서 47로 변경한 뒤 저장하고 닫아 Launcher가 회수하는 것을 확인했다. 확정본은 생성되지 않았다.
- 두 프로젝트에 v1을 적용하고 한쪽만 v2로 변경했다. 다른 프로젝트의 전체 파일 지문이 유지됐고, Launcher 세션 재생성 후 버전 연결과 v1 복귀, 적용 전 설정 복원을 확인했다.
- Classic 0.7.2로 만든 독립 ZIP 두 개를 풀고 각각 실행했다. 같은 첫 대사에서 v1(아래 여백 112, 본문 36)과 v2(아래 여백 175, 본문 42)의 대화창 위치와 줄바꿈 차이를 확인했다.
- Cycle은 날짜 위치만 편집 범위에 포함했다. 기존 호감도 값 보존과 변경 거절을 검증했다. Unity 기능 확장과 실제 Player 실시간 미리보기는 이번 범위에서 제외했다.

[설치·복구 절차와 통합 테스트 실행 조건](TEMPLATE-EDITOR.ko.md)
