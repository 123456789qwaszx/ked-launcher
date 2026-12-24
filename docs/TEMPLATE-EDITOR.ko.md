# 템플릿 편집기 설치와 복구

Windows에서 .NET 10 SDK를 사용한다. 두 저장소가 나란히 있을 때 Launcher 저장소에서 다음 명령으로 신뢰하는 편집기 빌드를 설치한다.

~~~powershell
dotnet publish ../ked-template-editor/src/Kte.App -c Release -o artifacts/EditorPublish
./Install-TemplateEditor.ps1 -Published artifacts/EditorPublish -LauncherRoot 'D:\KED Studio'
~~~

LauncherRoot는 런처 실행 파일이 있는 폴더다. 편집기를 닫고 같은 명령을 다시 실행하면 이전 설치를 tools/editor-backup-…에 보관한다. 런처는 tools/template-editor/KedTemplateEditor.exe만 실행한다.

카탈로그에서 사본을 열고 Ctrl+S로 저장한다. 정상 종료하면 마지막 저장만 회수한다. 연습은 examples 아래에 별도 저장된다. 새 버전 확정과 개별 프로젝트 적용은 런처에서 따로 실행한다.

비정상 종료나 충돌 시 표시된 edit-sessions 하위 폴더를 보관한다. session.json의 copyId와 원본 정보를 확인하고 result.json이 있는 경우 폴더 전체를 복사한 뒤 복사본을 KedTemplateEditor.exe --session "절대경로\session.json"으로 열어 마지막 저장을 확인한다. 별도 실행은 자동 반영되지 않는다. 런처에서 사본을 다시 열어 필요한 변경을 재적용한다. 확인이 끝난 세션은 edit-sessions 밖으로 옮기면 다음 시작 때 안내가 사라진다. 세션 폴더는 OS 보안 격리를 제공하지 않는다.
