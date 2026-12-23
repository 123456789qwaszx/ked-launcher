# Classic·Cycle 공통 계약 · L03

Launcher가 구현하는 첫 호환 범위다. 두 Player의 적용 확인 전까지 공동 승인 대기다. [정상·거절 벡터](../../tests/fixtures/templates/)의 표기와 대소문자를 그대로 쓴다. JSON은 UTF-8이고 아래에서 선택이라고 표시하지 않은 필드는 필수다. 명세와 선택에서 알 수 없는 키, 중복 키와 null을 거부한다. T02의 후보 중 ked-project/2는 보류한다. ked-project/1, ked-release/1, ked-player/1과 기존 시작 파일의 의미를 유지한다.

## 1~3. 생산자가 만드는 폴더 또는 루트 ZIP

| ked-template.json 키 | 타입과 값 |
|---|---|
| format, launch, platform | 문자열 ked-template/1, ked-launch/1, win-x64 |
| templateId, name, publisher | 문자열 ked-template-classic 또는 ked-template-cycle, 표시명, 공급자 식별자 |
| version, minimumLauncher | 문자열 세 자리 숫자판 x.y.z. 앞자리 0 채우기 금지. 로컬 미지정 0.0.0 빌드는 개발 기준 `LauncherSession.DevelopmentVersion`을 사용한다. 현재 0.9.1이다. |
| projectVersion | 문자열 x.y. 작품 player가 요구하는 최소 호환 수준 이상 |
| contentVersion, saveVersion | 양의 정수. 첫 판은 각 1을 읽고 쓴다. 세대가 다르면 실행·교체 중단 |
| editVersion | 정수 0이면 편집 미지원. 1은 아래 GE03 대화 화면 명세를 요구하는 Launcher 구현안 |
| story | 문자열. 두 원본의 stories와 game/story 아래에 공통으로 존재하는 시작 이야기 폴더 이름 |
| executable | 문자열 Player/파일명.exe. 그 폴더가 작업 디렉터리다. |
| features | 중복 없는 문자열 배열. studioHome, distributionHome, display 필수. Cycle은 schedule 필수이며 story와 line 직접 시작을 선언할 수 없다. story, line, previewLine, seek, stand, replaceText는 지원할 때만 추가한다. seek에는 previewLine이 필요하다. |
| files | 객체 배열. 각 항목은 path(아래 상대 경로), sha256(파일 바이트의 소문자 64자리 16진 문자열)이다. manifest 자체를 제외한 전체 목록이다. |

Player/에 깨끗한 배포용 Unity 빌드만 넣는다. 이름이 일치하는 _Data/globalgamemanagers, UnityPlayer.dll 및 GameAssembly.dll 또는 Mono 구성은 필수다. sample-project/와 Starter/에 각각 ked-project.json, 원고와 합성 결과를 둔다. Cycle은 두 곳 모두 game/cycle/schedule.json과 참조된 ChapterId 전부를 같은 이야기 안에 둔다. Notices.txt는 필수이며 Cover.png는 선택이다. manifest는 최대 16 MiB, 그 외 파일은 최대 50,000개다. 표시명과 공급자명은 1~80자다. 선택 파일은 4 KiB 이하다. 경로 구분자는 /만 쓴다. 원본의 .gitignore와 .gitattributes는 패키지에서 뺀다. 숨김 파일은 stories/이름/exported/.delivered.json과 stories/이름/staging/.composed.json만 허용한다. Player/에 제작 파일, 로그, PDB와 저장 파일을 넣지 않는다. 절대 경로, 상위 이동, 링크, 장치명, 대소문자 충돌, 누락과 미등록 파일은 거부한다.

패키지 fingerprint는 ked-template.json 원문 바이트의 SHA-256 소문자다. 공급처에서 따로 얻은 지문으로 동봉본과 카탈로그를 검증한다. 수동 가져오기는 사용자가 신뢰한 로컬 사본이다. 자체 지문이 공급자 신원을 보증하지 않는다. Launcher는 templates/게임ID/판에 검증된 전체 폴더를 게시한다. 같은 ID와 판의 지문이 다르면 중단한다. 다른 판은 병렬로 둔다.

### 첫 견본 지정

묶음 제작자가 런처 폴더의 `studio/first-template.json`에 첫 체험을 지정할 수 있다. 파일은 UTF-8로 4 KiB 이내이며 아래 다섯 필드가 필요하다. 이 예시는 로컬에서 검수한 Classic 0.7.2의 `ked-template.json` 원문 지문을 사용한다.

```json
{
  "format": "ked-first-template/1",
  "templateId": "ked-template-classic",
  "version": "0.7.2",
  "fingerprint": "826828dbff918c9e964d018e0c7369297e80ea48d30233786dee38da9039acf1",
  "autoPlay": true
}
```

직접 실행과 `--workspace`에서만 적용한다. `state.json`이 없고 `samples/`에 작업 이력이 없을 때 첫 실행을 기록한 뒤, `autoPlay`가 참이고 설치본의 ID·버전·지문이 모두 일치하면 임시 사본에 `studioHome`을 요청한다. 자동으로 대사를 진행하지 않는다. 설정이 없거나 잘못되면 사용자가 직접 고른다. `studio/offline`은 업데이트 공급 방식만 정한다.

`--manage`와 `--classic`으로 시작해도 첫 실행을 기록하며 게임을 열지 않는다. 가져오기·새로 고침·다음 실행에서 첫 체험을 재시도하지 않는다. 실행과 복사 직전에는 설치 파일 전체를 다시 검사한다.

## 4. 작품을 만드는 쪽은 Launcher다

ked-project.json의 format은 ked-project/1이다. 선택의 단일 원본은 작품 루트 ked-player.json이다. 기존 ked-player-selection/1과 같은 자리에 /2 하나만 쓴다.

| 키 | 타입과 규칙 |
|---|---|
| format | 문자열 ked-player-selection/2 |
| projectId, targetId | 서로 다른 소문자 32자리 UUID(N) 문자열. 사본은 둘 다 새로 만든다. 이동·같은 대상 재배포·호환 업데이트에서는 유지한다. |
| templateId, version, fingerprint | 설치본의 문자열 값과 정확히 일치한다. |
| contentVersion, saveVersion, story | 명세의 두 정수 세대와 대상 이야기 문자열에 고정한다. |

Launcher는 새 사본에 ked-template.required 표식도 만든다. 내용은 고정 문자열 ked-player-selection/2이며 게임이나 버전 정보는 담지 않는다. 표식이 남아 있는데 선택이 없거나 /1이면 누락·충돌로 중단한다. 이동과 백업 시 이 파일도 보존한다.

경로, URL, 임의 인수는 넣지 않는다. 버전이 없으면 동일 지문의 판을 가져온다. 손상·충돌 시 원본을 보존하고 선택 백업을 복구한다. 구형 작품 변환과 게임 간 전환은 제공하지 않는다. 새 작품을 별도로 만든다. 선택 자체가 없는 구형 작품은 기존 기본값 규칙을 쓰므로 /2 파일을 삭제하지 않는다.

## 5~6. 실행 및 응답

Studio와 KedStart는 셸 없이 다음 쌍을 ArgumentList에 준다. 모든 자식 Player에 KED_PLAYER_SKIP_REGISTRATION=1을 설정한다. 값의 경계는 인수 단위다.

```text
--project <절대 작품 폴더> --ked-launch <intent> --project-id <projectId> --target-id <targetId> --template-id <templateId> --template-version <version> --target-story <story> --content-version 1 --save-version 1
```

| intent | 최초 추가 인수 / 실행 중 JSON 키 | Player의 완료 조건 |
|---|---|---|
| studioHome, distributionHome | 없음 | 타이틀 또는 일정 홈을 표시한다. 대상 선택만으로 새 회차를 열지 않는다. |
| story | --story 값 / story | 제작자가 명시적으로 선택한 일반 이야기 시작. 교체 확인은 게임이 맡는다. |
| line | --line line:ID / line | 일반 이동. 보호 미리보기와 구분한다. |
| previewLine, seek | --preview-line line:ID / previewLine, seek이면 --at-us 정수 / atUs 추가 | 해당 줄 또는 그 줄의 0 이상 마이크로초 위치를 격리해 표시한다. |
| stand | --stand 인물[:옷[:표정]], 선택 --background, --beside / stand 객체 | 인물 확인을 격리한다. stand는 character 및 선택 outfit, expression, background, beside.character를 쓴다. |

명시적 새 게임·이어하기·로드는 홈의 게임 UI에서만 결정한다. 미지원 기능을 일반 재생으로 바꾸지 않는다. 공용으로 등록된 기본판의 구형 실행 인수와 /1 표시 응답은 유지한다. Studio는 KED_STUDIO_READING=port:session:request를 전달한다. session과 request는 무작위 UUID(N)이다. Player는 작품 player.lock을 쓰기 잠금하고 로컬 TCP에 접속한다. 실행 중에는 동일 프로세스와 잠금을 확인한 뒤 player-request.json을 원자 교체한다. 기존 동작 키에 kedLaunch(intent), studioRequest(새 request)를 붙인다. 시작 전 파일과 중복 request를 무시한다. 새 세션에 지난 파일을 재생하지 않는다. 포커스 복귀에는 요청을 쓰지 않는다.

기존 [표시 연결](../SPEC.md)을 재사용한다. 루프백 TCP, 길이 2바이트 big-endian, UTF-8 JSON 한 보고마다 응답 한 개다. 기존 4096바이트 한도를 유지하되 GE03의 Player → Launcher 보고는 최대 32768바이트로 확장한다. /2는 다음 키를 전부 보낸다. project는 끝 구분자를 뺀 절대 경로(Windows 대문자)의 UTF-8 SHA-256 대문자다. pid는 실제 자식 프로세스 ID다.

```json
{"v":2,"session":"11111111111111111111111111111111","project":"<경로 지문>","request":"22222222222222222222222222222222","pid":1234,"revision":1,"story":null,"line":null,"mode":"home","editable":false,"edit":0,"result":null}
```

mode는 실제 표시 후 home, stand, play, preview 또는 idle, 거절은 error다. 전달한 intent에 대한 표시가 준비될 때까지 요청을 중복 전송하지 않는다. 오류의 상세 원인은 게임 화면에 표시한다. play와 preview만 story와 line:ID를 채운다. revision은 표시가 바뀔 때마다 증가한다. 같은 상태는 1초 간격으로 반복한다. 편집 허용 시 Studio가 {} 대신 session, project, request, story, line, mode, revision, edit(기존+1), text를 보낸다. 적용한 화면만 같은 revision과 새 edit, result=applied 또는 rejected로 회신한다. 원고 저장·합성과 별개다. 다른 프로세스·세션·작품·요청·이전 순번은 폐기한다. 2.5초 무응답은 위치 미확인, 최초 45초·연결 후 15초 초과는 연결 종료다. 중단 후 자동 재시도하지 않는다. Player는 종료 때 잠금을 풀고 Studio는 소켓과 자신이 작성한 요청만 정리한다. 재접속은 게임을 닫고 새 세션으로 연다. 배포는 편집 포트 없이 게임 UI에서 성공·오류를 알린다.

## 7. 저장 소유자는 Player다

사용자별 저장 루트 아래 templateId/projectId/targetId로 격리한다. 경로, 제품 패치, edition은 저장 키에서 제외한다. 슬롯·활성 회차·해금·읽음·일정·보상을 미리보기에서 기록하지 않는다. 복원 실패·구버전 불일치는 원본을 유지하고 이유를 알린다. 기존 경로 키에서의 이행은 별도 동의와 백업 후 Player가 수행한다. Cycle은 진행 중 이벤트를 복원하고 완료된 이벤트는 일정으로 한 번만 반환한다. Scenario → Chapter → Scene → Episode와 Progression을 유지한다.

## 8~9. 대화 화면 편집과 표시 보고 · GE03

현재 Classic과 Cycle의 editVersion=0은 기존 PNG 배포를 유지하고 편집을 열지 않는다. 세대 1의 [명세·화면 좌표·판독 및 회신 규칙](PLAYER-GE03.ko.md)과 [공통 시험 자료](../../tests/fixtures/templates/dialogue/)를 Launcher에서 구현했다. 운영 확정은 Player 판독 결과 대기 중이다.

세대 1은 Editor/dialogue.json, Editor/dialogue_box.png와 Editor/speaker_nameplate.png를 manifest에 포함한다. 작품의 game/ui/overrides.json에는 formatVersion=1과 dialogue의 image, bottom, size 중 수정한 키만 둔다. 교체 그림을 game/ui/images/ 아래 내용 지문으로 먼저 게시하고 설정을 마지막에 교체한다. 배포는 현재 수정본이 참조한 그림만 포함한다. 설정 지문 design.digest, 실시간 장면의 scene.sequence와 기존 대사 revision, edit는 각각 독립이다. 표시 미확인은 배포를 허용하며 현재 수정본의 명시적 거절은 배포를 보류한다.

## 10. Windows 배포

Classic 0.7.2 여름 주파수는 LT02가 포함된 Launcher 0.9.1 이상을 요구한다. Classic 배포에서는 대본 외에 다음 자료를 수집한다.

- 타이틀 표지 `assets/backgrounds/cover.png`, 로고 `assets/title/logo.png`와 타이틀 음악 `assets/audio/title.wav`가 있으면 포함한다.
- `game/archive.json`의 앨범 키와 장면·노트·후일담의 `picture`는 `assets/backgrounds/<키>.png`를 가리킨다. `game/ending.json`의 `picture`와 `music`은 폴더와 확장자를 제외한 이름으로 배경 PNG와 `assets/audio/`의 WAV를 지정한다.
- 배경 음악·타이틀·엔딩곡에 대응하는 `assets/music/<곡 키>.png`와 여름 음악실의 기본 곡·그림도 있으면 포함한다. 효과음과 무관한 표지는 자동으로 추가하지 않는다.
- 선택 정의가 없는 구작은 기본 동작을 유지한다. 잘못된 정의나 끊어진 자료 참조는 배포 검사에서 파일과 항목을 표시한다. 검토한 파일을 변경하면 다시 검사해야 한다.

KedStart는 start.json의 기존 문자열 edition, player, story, sha256과 format=ked-start/2, binding(/2 선택 객체)을 읽는다. Content/edition에 재생용 ked-project/1, 지정 이야기의 모든 진행 그래프와 합성 Yarn, 모션·리소스·교체 PNG 및 Cycle 일정표를 둔다. Player/ 전체와 Notices.txt, Credits.txt, README.txt를 포함한다. 제작 원고·Starter·경로·링크·설치 기록·요청·저장 자료는 제외한다. 지문이나 검토 리비전 변경 시 재검사한다. edition만 배포마다 갱신한다. /1은 기존 --project 및 --story를 유지한다. 이미 배포한 시작 프로그램의 동작은 바뀌지 않는다.
