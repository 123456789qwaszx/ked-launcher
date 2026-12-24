# 독립 작업 공간 연동

WB08 개발판에서는 KedLauncher.exe 옆의 `workbench/KedWorkbench.exe`를 실행한다. [ked-workbench](https://github.com/123456789qwaszx/ked-workbench/tree/dev)에서 Publish-Workbench.ps1로 빌드한 ZIP을 설치 폴더에 풀면 된다. 기존 템플릿, tools.json과 도구 설치본은 유지한다. 모든 관련 프로세스를 종료한 뒤 workbench 폴더를 옮기면 내장 실행 경로로 돌아간다.

MainWindow.External은 실행과 상태 복귀를, LauncherSession.Workbench는 작품과 도구 정보 준비 및 사용 기록을 맡는다. 설치와 배포는 Launcher가 담당한다. src/Kl.Core/WorkbenchV1의 Contract.cs와 Control.cs는 ked-workbench의 src/Kwb.Protocol과 함께 검토하고 갱신한다. 상대 저장소 프로젝트를 참조하지 않는다.

KWB_TEST_EXE에 Workbench 배포 실행 파일, KWB_TEST_BUNDLE에 Classic 0.7.2와 세 편집기가 들어 있는 Studio 설치 폴더를 지정하고 `dotnet test KedLauncher.sln -c Release --filter FullyQualifiedName~RemoteWorkbenchTests`를 실행한다. 임시 설치 사본에서 실제 게임과 Director를 열고 닫는다.
