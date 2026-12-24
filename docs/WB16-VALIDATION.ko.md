# WB16 · Launcher 내장 작업 공간 정리 검증

Windows x64에서 Launcher 6d0209c를 기준으로 작업했다. Workbench는 7a08948, 버전 0.1.1, 제어 계약 v1이다. Launcher의 src 아래 40개 파일에서 2,395줄을 삭제하고 171줄을 추가했다. 실험용 K05 저장 코드는 experiments/K05에 분리했다.

| 단계 | 결과 |
|---|---|
| WB09 | 4ae853b에서 기준판 호출부와 시험 255곳을 색인했다. |
| WB10 | Workbench 3f9c8e9·8aad885, Launcher 78af655에서 패키지 버전, 실행 중 교체 방지, 자동 배치와 릴리스 구성을 추가했다. 별도 출력 폴더에서 Windows PowerShell 빌드와 이전 파일 교체를 시험했다. |
| WB11 | 381a72d에서 내장 창 생성 경로를 제거했다. 누락, 손상, 버전 오류, 관리 모드와 첫 견본을 검증했다. |
| WB12 | Workbench bf7bebb와 Launcher 45ea3d1에서 UI 및 배치 시험을 분리했다. 도구 모음 접근성, 화면 배치, 키, 설정과 닫기 거절은 Workbench에서 확인한다. |
| WB13 | Workbench 7a08948과 Launcher 93b9223에서 게임 복귀와 편집기 실행을 연동했다. 실제 Classic Player와 모의 연출 파이프로 위치 추적, 중복 억제, 이동과 F6 요청을 시험했다. |
| WB14 | 6015bd0에서 일반 Launcher의 저장·합성 수신기와 WorkspaceWire를 제거했다. 작업 중단과 저장 중 복사·배포 거절, 동기화 영수증 검사, K05 Core 선택 빌드를 검증했다. |
| WB15 | 00fa7e2에서 이전 창 모드와 세션 상태를 정리했다. 기존 관리 화면 키보드 전환을 수정하고 Launcher 창과 세션을 새로 만들어 잔존 Workbench에 다시 연결했다. |
| WB16 | 프로젝트에서 작업 공간 열기와 편집기만 먼저 열기를 각각 실제 배포 Workbench, Director, Player로 검증했다. 게임을 자동 실행하지 않는 경로에서 Game 명령으로 실행하고, 두 경로 모두 Director 실행 중 닫기 거절, 도구 모음만 닫기, 게임 유지, 새 Launcher 세션에서 같은 PID 복귀와 정상 종료를 확인했다. |

## 최종 결과

| Release 시험 | 통과 | 실패 | 생략 |
|---|---:|---:|---:|
| Workbench | 64 | 0 | 0 |
| Launcher Core | 409 | 0 | 1 |
| Launcher App | 73 | 0 | 0 |

별도 실행 중이던 St.App의 중복 실행 보호로 중간에 RealEditors가 실패했다. 해당 프로세스가 종료된 뒤 전체 64개가 통과했다. 실제 세 편집기의 연결·종료를 검증했다. 저장은 모의 Director와 실제 st.exe를 사용했다. 실제 Classic 템플릿의 사본 생성과 버전 전환 및 게임 내보내기가 통과했다. 외부 템플릿 편집기에서 직접 여백을 저장하는 InstalledEditorReturnsSavedMargin 시험은 생략했다.

## 재현 환경

두 저장소를 같은 상위 폴더에 놓는다. 아래 bundle은 Classic 0.7.2, Director 0.14.1, Assets 0.7.0, Tools 0.4.1을 포함한 Studio 0.9.1 사본이다. 실행 중인 편집기와 게임을 닫고 Launcher 루트에서 실행한다.

```powershell
$bundle = (Resolve-Path ./artifacts/Release-0.9.1/KED-Studio-0.9.1-Classic).Path
./Prepare-Workbench.ps1 -Source ../ked-workbench -Destination artifacts/verify/workbench -Pinned
$env:KWB_TEST_EXE = (Resolve-Path artifacts/verify/workbench/KedWorkbench.exe).Path
$env:KWB_TEST_BUNDLE = $bundle
$env:KWB_CLASSIC = Join-Path $bundle 'templates/ked-template-classic/0.7.2'
$env:KED_TE_CLASSIC = $env:KWB_CLASSIC
$env:KED_TE_START = Join-Path $bundle 'export/KedStart.exe'
$env:KED_TE_OUTPUT = Join-Path $env:TEMP ([guid]::NewGuid().ToString('N'))
dotnet test ../ked-workbench/KedWorkbench.sln -c Release -p:NuGetAudit=false
dotnet test KedLauncher.sln -c Release -p:NuGetAudit=false
```

## 범위

- Launcher UI는 Avalonia 헤드리스로 검증했고 Workbench와 Player는 별도 Windows 프로세스로 실행했다. 재접속은 동일 시험 프로세스에서 새 MainWindow와 LauncherSession으로 검증했다.
- 신규 Workbench ZIP, WB08 개발 패키지에 WB16 업데이트 ZIP을 덮은 사본, 기존 Debug 출력 폴더에서 버전과 파일 지문을 대조했다. 업데이트 사본에서 tools.json이 유지됐다. 사용자 설치본에 직접 업데이트하지 않았다.
- GitHub Actions 태그 배포, 서명, 실제 다중 모니터, 실제 원고 입력부터 연출 F6까지의 수동 연속 작업, Cycle 실기, 저장 도중 강제 종료 후 복구는 검증하지 않았다. 일반 Launcher의 단독 재생과 프로젝트 검사, 선택적 K05 기능은 유지했다. 기존 시험의 수와 현재 시험의 수는 일대일로 대응하지 않는다.
