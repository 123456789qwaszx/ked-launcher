# 독립 작업 공간 사용과 배포

일반 Launcher는 프로젝트, 템플릿, 설치, 업데이트 안내와 게임 배포를 맡는다. 작업 공간을 열면 Workbench가 게임과 편집기를 연결한다. 프로젝트 도구에서 시나리오 편집, 연출, 에셋 관리만 실행한 경우에는 게임을 자동으로 시작하지 않는다. 실행 중인 게임이 있으면 닫기 전에 대상 작품을 확인한다.

## Studio

‘작업 공간 열기’는 한 창에 게임, Story Assets, 편집 가능한 전체 대본을 표시한다. ‘게임 실행’은 단독 Player를 연다. ‘스토리’와 ‘연출’은 각각 독립 창을 연다. 작품에 연결된 두 편집기에서 미저장 작업을 마친 뒤 완본의 ‘편집’을 누른다. Ctrl+S는 저장, F6은 저장 후 현재 줄 재생, ‘편집 종료’는 원고와 연출을 다시 읽고 양쪽 잠금을 해제하는 동작이다.

창 배치와 저장, 호환 도구, 실제 샘플 검증은 [Studio 구현 계획과 결과](KED-STUDIO-PLAN.ko.md)에 기록한다. 잠금 통신을 지원하지 않는 편집기가 연결되어 있으면 완본 편집 진입을 보류한다.

## 개발

Windows x64에서 두 dev 저장소를 같은 상위 폴더에 두고 .NET 10 SDK로 실행한다.

```powershell
cd C:\Users\river\Documents\GitHub\ked-launcher
dotnet run --project src/Kl.App
```

Windows Debug 빌드는 형제 저장소의 Publish-Workbench.ps1을 실행해 출력 폴더에 Workbench를 준비한다. 별도 경로는 MSBuild의 WorkbenchSource 속성으로 설정한다. 양쪽 코드와 스크립트를 신뢰할 수 있는 개발 사본에서 사용한다. 변경된 실행 파일을 교체하려면 관련 창을 모두 닫는다. 소스가 없으면 기존 배치본을 사용한다. 누락·손상된 경우 아래 명령으로 복원할 수 있다.

```powershell
./Prepare-Workbench.ps1 -Source ../ked-workbench -Destination ./src/Kl.App/bin/Debug/net10.0/workbench
```

## 배포와 업데이트

- KedLauncher.exe 옆에 workbench/KedWorkbench.exe와 workbench/workbench.json이 모두 필요하다. 이 두 파일은 같은 빌드의 쌍으로 교체한다. WB11 이후 내장 Workspace로 돌아가는 경로는 없다.
- 설치·갱신 전에 게임, 편집기, Workbench와 Launcher를 모두 종료한다. 기존 설치본은 사본을 먼저 보존한다. 업데이트 ZIP은 두 실행 파일과 Workbench 메타데이터만 바꾼다. 템플릿, tools.json, export와 기존 도구가 있는 설치본에서 쓴다. 문제가 생기면 전체 실행 파일 조합을 이전 사본으로 되돌린다.
- workbench.lock.json에서 버전과 소스 커밋을 함께 고정한다. release.yml은 태그 빌드에서 이 커밋을 체크아웃하고 제어 계약 두 파일이 같은지 검사한 뒤 배포한다. 비공개 형제 저장소는 읽기 권한이 있는 WORKBENCH_READ_TOKEN 시크릿이 필요하다. SHA-256은 파일 손상 검사에 쓰며 배포자 서명을 대신하지 않는다.
- 공식 릴리스에는 Launcher의 기존 업데이트 안내와 ZIP 배포 방식을 사용한다. 별도 백그라운드 자동 업데이트는 제공하지 않는다. Release의 dotnet publish를 단독 실행할 때는 Prepare-Workbench.ps1도 실행해야 한다.
- 제작 중 저장은 Workbench가 처리한다. Launcher는 저장 중인 작품의 복사·배포를 보류하고 .ked-cast-*/pending.json이 발견되면 다시 열기와 해당 쓰기를 막는다. 복구 기록과 원본을 모두 보존한 뒤 확인한다.

## 유지보수

MainWindow.External은 실행·재접속, LauncherSession.Workbench는 실행 명세와 상태, WorkbenchV2는 제어 계약을 담당한다. 일반 관리 화면의 단독 재생, 첫 견본, 게임 구성, --classic 호환 경로와 K05 실험은 별도다. [조사 기록](WB09-AUDIT.ko.md)과 [검증 결과](WB16-VALIDATION.ko.md)를 참조한다.
