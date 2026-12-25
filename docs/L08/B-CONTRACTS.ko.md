# L08-4B · 파일과 실행 계약 1.0

구현 목표일 뿐 현재 배포된 도구의 지원을 뜻하지 않는다. [A](A-PROJECT.ko.md)의 소유권과 수명 규칙에 다음 세부 사항을 적용한다.

## 1. 파일 판독

| 문서 | 스키마 | 정상 입력 |
|---|---|---|
| ked-project.json | [project](schemas/project.schema.json) | [제작](fixtures/classic/ked-project.json) · [배포](examples/distribution.json) |
| game/script/index.json | [script](schemas/script.schema.json) | [목차](fixtures/classic/game/script/index.json) |
| ked-template.json | [template](schemas/template.schema.json) | [형식 예](examples/template.json) |
| start.json | [start](schemas/start.schema.json) | [형식 예](examples/start.json) |
| Workbench 시작 파일 | [session](schemas/session.schema.json) | [형식 예](examples/session.json) |

- UTF-8, BOM 없이 기록한다. 필드명과 열거값은 대소문자를 구별한다. 중복 키, 알 수 없는 필드, 누락, 잘못된 타입과 지원하지 않는 버전을 거부한다. catalog 내부와 기존 원고·진행·저작 포맷은 각 담당 규격을 유지한다. JSON Schema 2020-12 통과 후 아래 의미 검사도 한다.
- 파일 지문은 원본 바이트의 SHA-256 소문자 64자리다. 재직렬화하지 않는다. GUID는 소문자 N 형식이며 빈 GUID를 발급하지 않는다. 파일 경로는 프로젝트·패키지 기준 상대 경로에 /를 사용한다. 빈 구성요소, 절대 경로, 상위 이동, Windows 예약 이름·장치·스트림, 끝 공백·점, 링크와 대소문자 중복을 거부한다. 루트를 벗어나는 쓰기를 허용하지 않는다.
- 패키지 files에는 명세 자신을 제외한 모든 파일을 한 번씩 적는다. executable이 목록에 있어야 한다. 모든 파일 검증 후 명세의 지문을 작품에 고정한다. Starter, 견본에 고정 작품 명세를 넣지 않는다. editVersion 0이면 편집 미지원이다. studioHome과 distributionHome은 필수, 나머지는 실제 지원분만 선언한다. schedule이면 일정과 그 참조를 검사한다. 스키마 예제의 Player는 가상 파일이다.
- 목차의 각 파일명은 한 폴더 안의 ChapterId.progression.json이다. 순서와 시작점은 독립적이다. ChapterId, StartEpisodeId, NextOptions의 대상, DialogueEntryId와 Yarn title, 줄 ID, 일정의 ChapterId를 대조한다. 중복과 미해결 참조를 오류로 처리한다. 표시 이름으로 ID를 재생성하지 않는다.

## 2. 출력 소유권과 저장

Director가 원고와 진행 파일, 목차, 대사 층을 만든다. staging에 유효한 원본이 하나라도 있으면 Tools가 모든 최종 Yarn을 작성한다. 연출 없는 장면은 대사를 복사한다. 연출이 하나도 없으면 Director가 모두 작성한다. 읽지 못한 연출은 실패다. 대사와 연출은 줄 ID로 결합한다. 연출을 마지막으로 지운 경우 기존 합성 기록과 현재 파일을 대조한 뒤 소유권을 넘긴다.

- [Director 기록](fixtures/classic/story/exported/.delivered.json)의 files는 format, folder, name, sha256을 가진 배열이다. format은 ScriptIndex, Progression, DialogueYarn 중 하나다. folder는 기록 위치에서 본 고정 문자열 `../../game/script`만 허용한다. 이 값은 대조에만 쓰고 실제 목적지는 루트로부터 계산한다.
- [Tools 기록](fixtures/classic/story/staging/.composed.json)의 files는 최종 Yarn 파일명에서 지문으로 가는 사전이다. 기록 간 중복을 거부한다. 사라진 출력은 이전 기록에 있고 현재 지문까지 일치하는 경우에만 정리한다. 외부 변경 시 충돌 파일을 표시한다.
- Workbench가 저장 요청별로 작업 사본을 만들고 원고 저장 → 대사 출력 → 필요 시 합성 → 참조 및 지문 검사 → 변경 재확인 → 반영 순서로 진행한다. 실패 시 이전 결과로 복구한다. 작업 중 잠금·복구 정보는 .ked/ 전용이다. story/.ked-sync.json은 마지막 성공을 요약하는 로컬 도구 기록으로 쓴다. 없으면 원본과 출력 기록을 다시 검증하며 성공으로 간주하지 않는다. 개별 편집기 간 통신에 이 파일을 쓰지 않는다.

## 3. Launcher와 Workbench

1. Launcher가 세션 파일을 일회성으로 발급한다. `--session <파일 절대 경로>`와 환경 변수 KED_WORKBENCH_TICKET에 담은 세션 파일 바이트 지문을 전달한다. 시작 시 같은 사용자, 티켓, 미사용 id, UTC Unix 초 now < expires를 확인한다. 예제 시계는 1800000000이며 90초 뒤 만료다. 실제로 실행할 때 새 값으로 발급한다. 소비 후 티켓을 자식에 전달하지 않는다.
2. root, settings와 도구·Player 경로는 정규화된 로컬 절대 경로다. root의 제작 명세와 projectId, projectHash를 모두 비교한다. program, composer, player의 hash는 실행 파일 지문이다. 역할 중복을 금지하고 composer는 stager만 사용한다. player가 null이면 problem에 이유를 넣고 features는 빈 배열, openHome은 false다. 누락 도구는 해당 program을 null로 하고 problem을 제공한다.
3. 동일 루트·ID·지문이면 창을 활성화한다. 다른 루트면 ID가 같아도 별도 전환이다. 미저장·실행 상태를 확인하고 종전 세션과 그 요청을 무효화한다. 명세 변경이나 저장 진행 중에는 전환과 배포를 보류한다.
4. 양쪽 Kwb.Protocol을 함께 v2로 바꾼다. 동일 사용자 파이프의 접두사는 수신 측에 따라 ked-workbench-v2- 또는 ked-launcher-wb2-다. 뒤에 전달된 settings 문자열의 UTF-8 SHA-256 소문자 앞 24자를 붙인다. 4바이트 little-endian 길이 뒤 UTF-8 JSON 본문을 보낸다. 길이는 1~131072바이트다.
5. 공통 요청은 `{version:2, session, projectId, request, action, payload}`, 응답은 동일 식별자와 `{ok, result, problem}`을 쓴다. session은 시작 파일 id, request는 일회성 GUID다. 연결 전 GetState만 session과 projectId가 null일 수 있다. GetState는 실행 여부와 열린 작품 식별을 반환한다. 기존 명령의 고유 payload는 양쪽 구현에서 함께 유지하되 Story와 binding은 제거한다.
6. Workbench 수신은 GetState, Activate, Active, Key, Settings, CloseToolbar, Editor, Game, PreviewStart, CloseGame, Close다. PlayStory는 제거한다. Launcher 수신은 Show, Tools, Follow, Used, Dialogue, Install이다. 설치 후 경로와 지문을 다시 검증한다.

## 4. 편집기와 Player

- 도구별 KED_WORKSPACE_SESSION을 발급한다. 기존 WorkspaceCall의 version, session, request, role, target, command, value, revision, deadline과 WorkspaceReply의 call, instance, result, features를 유지한다. target은 A의 역할별 절대 경로에서 끝 구분자를 제거하고 Windows 대소문자를 통일한 경로의 지문이다. 도구 세션을 작품과 연결한다. save와 preview의 대상·인스턴스·리비전·기한을 대조한다. 단순 열기로 원고를 생성하지 않는다.
- Player 최초 인수는 [A 5절](A-PROJECT.ko.md)의 표와 [인수 배열](examples/cli.json)을 사용한다. 배열 요소 하나가 인수 하나다. 옵션 순서는 자유이며 중복이나 남는 인수는 거부한다. at-us는 부호 없는 십진 표기 0~9223372036854775807이다. line: 뒤에는 실제 줄 ID를 쓴다. 자료 키로 파일 경로를 받지 않는다. 후속 요청도 같은 파서와 기능 검사를 거친다.
- [화면 응답 예](examples/display.json)의 pending은 요청 시점의 기대값이다. version, session, projectId, request, pid, revision, mode, line을 발급 기록과 대조하고 한 번만 소비한다. editable은 Player가 반환하는 수정 가능 상태다. 본문 교체에는 현재 줄과 리비전, editable 및 replaceText 지원이 모두 필요하다. 세션 종료·게임 재시작·재합성 때 이전 요청을 폐기한다. 요청 실패를 홈 이동으로 대체하지 않는다.
- 배포에서는 KED_STUDIO_READING, KED_WORKSPACE_SESSION, KED_WORKBENCH_TICKET 등 제작용 값을 상속하지 않는다. distribution 표시와 distributionHome을 함께 검사한다. 편집 파이프·제작용 요청 파일을 열지 않는다.

세션 파일 외 IPC의 명령별 payload와 기존 편집기 프로토콜은 양쪽 구현에서 대조해 왕복 테스트로 확정한다. 예제와 스키마가 검증하지 않는 기능을 통과로 기록하지 않는다.
