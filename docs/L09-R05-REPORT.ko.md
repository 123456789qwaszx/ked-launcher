# L09-R05 · 견본으로 프로젝트 만들기

2026-12-27 · Launcher dev · 구현 `e281532` · [사용 가이드](GUIDE.md)

## 사용 흐름

기존에는 사본 생성 후 목록에서 다시 열어야 했다. 이제 프로젝트 목록의 **새 프로젝트**, Ctrl+N, 카탈로그의 **이 템플릿으로 만들기…**에서 같은 생성 창을 연다. 템플릿 추가 후 해당 설치본을 선택하며, 버전과 사용자 확정본을 유지한다. 일반 생성은 시작 자료가 기본이다. 견본 실행에 성공한 뒤 같은 설치본에서 만들면 견본을 우선 선택한다. 현행 패키지 규격은 견본을 필수로 검사한다. 화면에서도 견본 항목이 없는 경우 해당 선택을 비활성화한다.

두 시작 방식의 설명과 최종 경로를 함께 표시한다. 긴 경로 끝이 잘리던 문제와 이름을 고친 뒤에도 이전 충돌 안내가 남던 문제를 수정했다. **만들고 열기**는 기존 작업 공간 진입과 자동 실행 설정을 따르고 **만들기만**은 새 행을 선택한다. 생성 실패는 창에서 수정한다. Workbench가 없으면 생성한 사본을 그대로 선택하고 **작업 공간 열기**로 재시도하도록 안내한다. 조합·배정 진입과 기존 작품 전환 규칙은 유지했다.

## 검증

- Release 빌드 경고 0, 오류 0. `dotnet test KedLauncher.sln -c Release --no-build`에 `KED_R04_AUDIT=1`을 지정했다. Core 451건, App 85건 통과, 실패 0건. 외부 설치본 환경 변수가 필요한 Classic·Template Editor·Workbench 자동 검사 3건은 제외했다. 로그는 `artifacts/R05-build.log`, `artifacts/R05-tests-final.log`에 있다.
- 카탈로그 추가 직후 만들기, 버전·확정본, 견본 우선 선택과 일반 기본값, 취소, 기존 폴더 보호, 중복 제출, 만들기만, 작업 공간 실행 실패 및 재시도, 다른 작업 공간 유지 등을 검사했다. 화면 렌더링을 켠 최종 집중 검사 4건도 통과했다(`artifacts/R05-ui-final.log`).
- START.ko.md와 SHA-256이 일치한 Classic 0.7.2 Long/final과 Cycle 0.7.2 R03 ZIP을 LauncherSession.InstallTemplate으로 격리 설치했다. 기존 Workbench 0.1.1과 각 패키지의 실제 Player를 사용했다. 아래 두 사본을 각각 **견본으로 시작 → 만들고 열기 → 처음부터**로 확인했다. 종료 후 목록에 두 작품이 남았다. 설치 원본의 견본 파일 23개와 62개 모두 명세 지문과 일치했다.

|진입|사본|타이틀|Workbench 첫 장면|
|---|---|---|---|
|Ctrl+N · Classic|여름 편지|여름 주파수|`line:sf01_001`|
|새 프로젝트 · Cycle|나의 사흘|사흘의 책갈피|`line:cy_open_001`|

## 로컬 실행 자료와 공동 검증

- 빌드는 `src/Kl.App/bin/Release/net10.0/`, 격리 실행 파일은 `artifacts/R05/run/KedLauncher.exe`, 작품은 `artifacts/R05/work/`에 있다. 실제 창 캡처는 `artifacts/R05/shots/`의 `Classic.jpg`, `Cycle.jpg`(592×664), `Classic-first.jpg`, `Cycle-first.jpg`(1920×1080), `Cycle-workbench.jpg`다. 좁은 창과 실패 복구 렌더링은 `templates-narrow.png`, `r05-retry.png`다.
- 배경 교체는 Story Assets 담당 세션이 `../ked-story-assets/artifacts/R05/run/`에서 실행했다. 양쪽 KedLauncher.dll과 Kl.Core.dll의 SHA-256이 각각 일치했다. 해당 세션의 `work/R05Summer`에서 리소스로 `assets/backgrounds/booth_listen.png`를 교체하고 타이틀에서 다시 시작한 실제 Player 캡처(`shots/R05-before.png`, `shots/R05-after.png`)를 대조했다. 같은 `line:sf01_001`과 서하의 대사에서 낮 그림이 밤 그림으로 바뀌었다. `before.csv`의 27개 중 해당 PNG와 실행 로그만 달랐고 `sample.csv`의 원본 23개는 모두 일치했다. Launcher 단독 실행 묶음은 기존 편집 도구를 사용하며 최신 교체 UI 재현에는 공동 검증 묶음을 사용한다.
- 담당 범위에서 미해결 실패는 없다. 디스크 공간 부족으로 첫 복사에 실패해 이번에 만든 불완전한 시험 폴더를 정리하고 Windows x64 실행에 필요한 파일로 구성했다. 추가 실행 묶음을 만들기 전 여유 공간 확인이 필요하다. 개인 작품과 타 저장소는 수정하지 않았다.
