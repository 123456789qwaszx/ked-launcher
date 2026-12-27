# L09-R07 Launcher 완료 보고

dev 99c530e → 5d35521. 다른 작품·보관함의 인물 상세에서 키, 의상별 장수, 설정 유무와 공통 표정 이름을 확인한다. 선택한 그림만 읽고 의상 변경 시 번호를 유지한다. 체크한 자료와 미리보기를 분리하고 같은 키는 병합하지 않는다. 여러 PNG의 인물 등록 경로는 기존 등록 화면과 GUIDE에 반영했다.

## 실제 창과 사본

- 실행본은 `artifacts/R07/run/KedLauncher.exe` (Release net10.0), 공유 작품은 `artifacts/R07/copied-project`, 빌드 지문은 `artifacts/R07/ready.txt`에 있다.
- 실제 창에서 Classic maru의 첫 번호 02, 이름 없음, a 30장·b 15장을 확인했다. 독립 시험용 r07_actor로 a/03 → b/03의 놀람 유지와 b/02 빈칸을 확인했다. 두 인물을 보관하고 재실행한 뒤 시험 인물을 보는 상태에서 체크한 maru만 빈 작품으로 복사했다. 같은 키 재복사는 차단됐다. maru 원본과 사본의 46개 상대 경로·SHA-256이 일치했다.
- 실제 창 캡처는 `artifacts/R07/shots/`의 maru-source.jpg, maru-library.jpg, actor-b03.jpg, actor-b02-gap.jpg다. 캡처 후 복사 안내 문구를 다듬었다. 독립 시험용 인물은 별도 independent-copy에서 설정 포함 6개 파일이 일치했다.
- Assets R07 제공본(KedStoryAssets.dll 1AE927CC, Sa.Core.dll 6AE7462F)의 created-project를 assets-source로 복제했다. Launcher Core로 r07_actor를 보관하고 새 프로세스에서 해당 패키지(5fd00bc5)를 공유 작품에 복사했다. 인계 파일 6개 모두 지문과 경로가 같았다. Assets의 AssetLibrary.Read로 다시 읽어 01 기본·02 웃음·03 놀람, a 01~03, b 01·03, a 위치 [0,223.9024], b 위치 [167.93,167.9257]를 확인했다. 두 인물은 ked-sources/2에 기록됐고 대사·연출 파일은 생기지 않았다.

## 자동 검사와 범위

Release 빌드 경고·오류 0건. KED_R04_AUDIT=1 전체 543건 통과(Core 454, App 89), 실패 0건. 외부 Workbench, 설치 Classic, Template Editor 연동 3건은 환경 조건으로 건너뛰었다. 인물·R06 다중 가져오기 선별 검사 7건 통과(헤드리스 r07-gap.png 포함). Assets 테스트 실행본을 로컬에 복제한 R05 교체 회귀 7건도 통과했다.

Launcher에서 확인한 미해결 결함은 없다. Assets 제공본 재열기는 실제 Core 판독으로 검증했다. Assets 편집 창과 Player에서의 배치 확인은 이 세션에서 실행하지 않았다.
