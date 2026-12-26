# L09-7 단일 Story 저장 및 합성 검증

2026-12-26 · 런처 dev 03d67a0과 로컬 수정본. Director dev d0075fd0, Tools dev 3070f53의 작업 보고서를 확인했다. 실제 사용한 Vn.Authoring.dll의 SHA-256은 Director 보고서의 5F3E18CD…659D, St.Authoring.dll은 Tools 보고서의 1B4E7218…EE66과 일치했다.

## 대상과 절차

Classic은 Builds/L08-final, Cycle은 Builds/L08의 0.7.2 패키지를 사용했다. 각 패키지의 Starter와 sample-project에서 런처가 임시 프로젝트를 각각 생성했다. 원본과 사용자 작업 폴더는 수정하지 않았다.

1. LauncherSession으로 패키지를 추가하고 CreateTemplateProject로 새 프로젝트와 견본 사본을 만든다. 프로젝트 ID가 중복되지 않고 고정된 템플릿 지문이 일치하는지 확인한다.
2. DescribeWorkbench로 만든 v2 시작 정보를 직렬화하고 다시 읽는다. 이 단계는 실제 프로세스 통신을 포함하지 않는다.
3. Director의 ProjectStore로 story/project.vnproject.json을 읽는다. 변경 없는 저장과 첫 대사에 프로젝트별 식별 문구를 추가한 저장을 서로 다른 사본에서 실행한다.
4. DirectorSave.Save에 실제 st.exe를 지정하고 저장 후 st compose를 story/staging에 다시 실행한다. 편집한 경우 원고를 재개방하고 game/script의 Yarn에도 같은 문구가 포함되는지 검사한다.
5. 런처에서 프로젝트 ID를 확인하고 CheckDistribution을 실행한다. 검사 대상에 game/script/index.json이 있고 story/ 아래 저작 파일이 없어야 한다. 템플릿 제거 및 복구 후 연결을 다시 확인한다.

| 프로젝트 | 에피소드 | 대사 | 변경 없이 저장 | 편집 후 저장·합성·배포 검사 |
|---|---:|---:|---|---|
| Classic 시작 자료 | 4 | 17 | 통과 | 통과 |
| Classic 견본 사본 | 4 | 17 | 통과 | 통과 |
| Cycle 시작 자료 | 11 | 36 | 통과 | 통과 |
| Cycle 견본 사본 | 11 | 36 | 통과 | 통과 |

## 남은 범위

- 보관용 *.retired.yarn은 활성 연출 판정에서 제외한다. game/script에 있으면 파일을 보존하고 실행 및 배포를 차단한다.
- Workbench 저장 기록이 있는 프로젝트를 Director 단독으로 수정한 경우는 별도 검증이 필요하다. Director 보고상 기존 동기화 기록과 달라져 재저장 전까지 차단된다. 기록을 무시하거나 삭제하지 않는다.
- Tools가 참조 검증하는 jump를 Runtime이 실행할 수 있는지는 별개다. 이번 Cycle 패키지는 detour를 사용한다.
- 실제 Workbench 창, Windows 파이프 연결, Unity Player 화면 재생, 배포본 실행은 위 표의 통과 범위에 포함하지 않는다.

## 2026-12-26 후속 검사 · L09-6E-5B~D / 6F / 7

기준은 Launcher dev e0d8395 이후 작업본, Workbench e5e4510, Director d0075fd0, Tools 3070f53, Classic 114a33b, Cycle 7752d94다. 위 표는 이전 검사 결과다.

### 런처 변경과 검증

- 프로젝트를 열면 외부 Workbench가 실행된다. 검사 화면에서 편집기나 미리보기를 요청하면 새 세션의 홈 자동 실행을 끈다. 기존 세션은 재사용하며 숨긴 도구 모음을 다시 활성화한 뒤 프로젝트와 세션이 여전히 같은지 확인한다.
- 내부 작업대, classic 실행 분기, K05 탭과 모듈 계약, 패키징 실험을 런처에서 제거했다. 최초 원고 생성, 캐릭터·배경 배정, 사본 저장, 자료 가져오기, 검사·배포, 독립 견본 실행은 유지한다. 실험 탭의 사용처 이동과 화면 전용 문구 시험은 새 UI로 이식하지 않았다.
- Director, Tools, Assets의 일반 Release 빌드는 출력 폴더를 각각 분리해 확인했다. 모두 경고와 오류가 없었다. 세 저장소의 조건부 K05Module 참조와 StudioModule 소스는 별도 정리 대상이다.
- L08-4C 공통 검사 통과. 런처 솔루션 Release 빌드 경고 0, 오류 0. UI 82건 통과, 실제 Workbench 묶음 검사 1건 건너뜀. Core 431건 통과, 2건 실패, 실제 편집기 창 검사 1건 건너뜀. Classic 실물 편집본 두 버전을 별도 프로젝트에 적용하고 두 ZIP의 여백 값을 대조하는 InstalledClassicRoundTrip을 포함했다.
- WorkbenchV2PipesBindRequestToSessionAndProject의 양방향 입력 모두 NamedPipeClientStream.ConnectAsync에서 UnauthorizedAccessException이 발생했다. 이전과 같은 오류다. Workbench 저장소의 LauncherInterop과 실물 실행 파일 사본도 첫 GetState를 확인하지 못했다. 사용자 격리 옵션을 유지했다. UI 테스트에서 대체 전송기로 확인한 요청 횟수와 대상 검증은 실물 통신 통과에 포함하지 않는다.

### 실물 패키지 검사 재현

런처 루트에서 실행한다. 이 검사는 형제 저장소의 빌드가 필요하므로 기본 솔루션에 포함하지 않았다. Director의 Release Vn.Authoring.dll, Tools의 Debug st.exe, Kl.Start의 Release KedStart.exe, Classic Builds/L08-final 및 Cycle Builds/L08 아래의 0.7.2 패키지와 배포 메타데이터를 사용한다. 생성한 임시 프로젝트는 검사 종료 시 정리한다.

```powershell
pwsh -NoProfile -File docs/L08/Test-L08.ps1
dotnet build KedLauncher.sln -c Release
dotnet run --project tests/L09.Integration -c Release
dotnet run --project tests/L09.Integration -c Release -- --player
```

첫 실행은 시작 자료와 견본 사본을 모두 검사한다. 마지막 명령은 같은 검사를 반복하고 두 견본의 ZIP을 푼 뒤 GameStart.Prepare가 지정한 Player를 실행한다. Unity 로그에서 KED_TITLE_READY를 확인한 뒤 검사 프로세스를 종료한다. 최상위 실행 파일을 더블클릭하거나 게임 플레이를 자동화하는 검사는 포함하지 않는다.

| 검사 | Classic 0.7.2 | Cycle 0.7.2 |
|---|---|---|
| 새 프로젝트와 견본 사본에 서로 다른 ID 발급, 세션 v2 읽기 | 통과 | 통과 |
| 원고 저장, 대사 수정, 실제 st compose, 재개방 | 통과 | 통과 |
| ZIP 생성·해제, 수정 대사 포함, story 및 .ked 제외, 배포 시작 정보 검사 | 2건 통과 | 2건 통과 |
| 템플릿 제거 후 원고 보존과 고정 버전 복구 | 통과 | 통과 |
| 견본 배포 Player의 타이틀 진입 | 통과 | 설정 저장 오류로 실패 |

### 실패 재현과 인계

1. 두 Player 모두 깊은 Windows 임시 경로에서 game/script의 Yarn 파일을 찾지 못했다. 같은 패키지를 짧은 경로에서 검사하면 대본을 읽었다. 배포 안내에 짧은 압축 해제 경로를 권장했다. Unity 파일 접근 제한 자체의 수정은 남아 있다.
2. Cycle은 짧은 경로에서 대본을 읽고 CycleBootstrap을 시작한 후 `KED_START_REJECTED Could not store preference value`로 종료했다. CycleSettings 초기화 중 Apply가 호출하는 AudioVolumeSettings.SetBgmVolume과 SetSfxVolume이 PlayerPrefs에 쓰는 경로를 우선 점검한다. 예외의 정확한 호출 위치는 로그만으로 확정할 수 없다. 일반 사용자 환경과 설정 저장 실패 환경 양쪽에서 재검사한다.
3. 동일 Windows 사용자 환경에서 실제 Launcher와 Workbench를 함께 열어 최초 저장, 배정, 연출 저장, 재합성, 미저장 전환 취소, 다른 프로젝트로 이동, 기존 창 복귀를 확인해야 한다. 별도 PC의 ZIP 실행, 세이브와 로드, 재배포 시 세이브 유지와 사본 간 격리도 남아 있다.
