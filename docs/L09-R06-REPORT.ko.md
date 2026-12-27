# L09-R06 · Launcher 보관함과 여러 자료 복사

2026-12-27 · dev · 기준 `2174c99` · 구현 `258ab9a` · [사용 안내](GUIDE.md)

## 사용 흐름

기존에는 파일을 하나씩 가져오고 자료별로 복사했다. 이제 **프로젝트 → 보관함**에서 작품 없이도 PNG와 WAV를 함께 선택하거나 끌어 놓는다. PNG 일괄 지정과 행별 수정, WAV 자동 분류, 단일 인물·원고, 패키지 열기, 다른 작품 및 보관함 조합을 지원한다. 현재 작품으로 바로 복사할 때는 대상 이름과 경로를 표시하고 보관함을 변경하지 않는다.

보관함에서는 검색과 종류 필터를 함께 쓴다. 강조한 행은 미리보기용이며 체크한 자료만 **선택 N개 복사**로 보낸다. 필터로 숨긴 자료는 체크가 풀린다. 기존 파일은 유지하고 성공한 항목을 재시도에서 제외한다. 파일 선택 창의 중복 열기를 막고 좁은 확인 목록에서 마지막 행을 보기 쉽도록 기본 높이를 조정했다.

## 실제 Windows 창과 파일 검증

경로는 별도 표시가 없으면 Launcher의 `artifacts/R06/` 기준이다. 최신 Release는 `run/KedLauncher.exe`, 빈 목록부터 시작한 별도 검증본은 `ui/KedLauncher.exe`다. R05 Classic 사본과 별도 설치 경로만 사용했다.

- Windows 파일 선택기에서 `input/`의 PNG 3개와 WAV 2개를 한 번에 보관했다. 성공 5건. 실제 창 캡처는 `shots/empty.jpg`, `shots/store-five.jpg`(762×742)다.
- 재실행 전 시험용 프로젝트 목록을 연결했다. `second-project`에서 배경 r06_cover와 소리 r06_mic만 체크해 두 건을 복사했다. `shots/select-two.jpg`(1282×832)에 대상과 선택 수가 보인다.
- `direct/`에서 직접 추가한 PNG와 WAV 두 건은 성공하고 같은 이름 한 건은 건너뛰었다. 남은 행만 표시했다. `shots/direct.jpg`, `shots/partial.jpg`는 마지막 일괄 지정 버튼 정리 전의 화면이다. 입력 5개와 보관함 패키지 5개의 지문 및 수량이 유지됐다. 작품의 기존 29개 파일 중 반입 장부만 갱신됐다.
- 실제 LauncherSession으로 작품 없이 다섯 건 보관 → 세션 재시작 → `shared-project`, `second-project`에 각각 r06_sunset과 r06_shore만 복사했다. 최종 빌드에서 재등록 5건은 중복으로 판정했다. 별도 `verify-latest`에 다시 복사한 결과 작품 ID와 이름이 들어 있는 명세 외 28개 파일은 공유 사본과 일치했다.
- `shared-ready.txt`에 실행본과 파일 지문을 기록했다. Story Assets 담당 세션이 복제본을 열었다. `../ked-story-assets/artifacts/R06/shots/R06-final-picture.png`와 `R06-final-sound.png`에서 320×760 화면의 배경 미리보기와 WAV 재생 상태(24.0초, 44100 Hz)를 확인했다. 해당 `work/final`에 공유 사본의 기존 29개 파일이 모두 같은 지문으로 남았다. 음질 청취 평가는 수행하지 않았다.

## 자동 검사와 범위

- Release 빌드 경고 0, 오류 0. `KED_R04_AUDIT=1`로 `dotnet test KedLauncher.sln -c Release --no-build` 실행. Core 452건, App 88건 통과, 실패 0건. 외부 설치본이 필요한 Classic·Template Editor·Workbench 자동 검사 3건은 제외했다. 로그는 `artifacts/R06-build.log`, `artifacts/R06-tests.log`다.
- Avalonia 헤드리스 집중 검사 8건 통과. 드롭은 실제 파일을 사용한 Avalonia 이벤트로 검사했다. OS 탐색기 마우스 드래그는 별도 실행하지 않았다. 검색·종류 교차 필터, 재시작과 두 작품 재사용, 혼합 입력, 중복 제출, 실패 후 이름 수정과 재시도, 취소, 입력 변경, 대상 전환, 출처 충돌과 기존 단건·R05 회귀를 확인했다. 로그는 `artifacts/R06-ui.log`다.
- 담당 범위에서 남은 실패는 없다. 반입 시 형식·잘림·지문을 검사하며 모든 미디어의 전체 디코딩을 보장하지 않는다. 추가한 파일은 자동으로 장면에 배정하지 않는다.
