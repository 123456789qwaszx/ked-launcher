# Player 인계 · 대화 화면과 실시간 장면

Launcher 로컬 dev의 구현안이다. Classic 395a1cab, Cycle a1812c56, 공통 런타임 a8688373에서 확인했다. 기존 두 게임의 editVersion은 0이다. 아래 세대 1은 Launcher 시험 자료에서 검증했으며 양쪽의 운영 합의는 남아 있다. Classic과 공통 런타임에서 먼저 대조한다.

## 같은 예시를 읽는 방법

인계 ZIP의 루트를 기준으로 [공통 계약](CONTRACT.md)과 [시험 자료](../../tests/fixtures/templates/dialogue/)를 함께 사용한다. 저장소에서는 각각 docs/templates/CONTRACT.md와 tests/fixtures/templates/dialogue/에 있다. 예시 PNG는 판독 시험용 1픽셀이다. 실제 기본 그림은 Player에서 제공한다.

| 하위 폴더 | 작품 루트에 대응하는 입력 | 기대 결과 |
|---|---|---|
| inherit | game/ui/overrides.json | 세 키 모두 상속 |
| all | 설정과 images의 PNG | 그림 교체, 아래 여백 76, 본문 32 |
| reset-size | 같은 그림과 여백, size 제거 | 그림과 76 유지, 본문 기본값 27 |
| reject | all과 같은 설정, 끝이 잘린 PNG | image 거절, 직전 정상 구성 유지 |

각 폴더의 design.json은 기대하는 응답의 design 부분이다. 작품에 복사하지 않는다. reject는 설정만 읽어 성공 처리하는 오류를 검출한다. Launcher도 배포 전에 PNG 손상을 거절한다.

## GE05에서 맞출 입력

- ked-template.json의 editVersion을 지원 판에서만 1로 설정한다. Editor/dialogue.json, Editor/dialogue_box.png, Editor/speaker_nameplate.png 세 파일을 files의 SHA-256 검사 대상에 추가한다. [명세 예시](../../tests/fixtures/templates/dialogue/Editor/dialogue.json)를 따른다. 프로젝트의 선택 9개 필드와 실행 인수는 그대로 둔다.
- ked-dialogue/1의 공개 화면 ID는 dialogue다. 대화창 배경 image, 아래 여백 bottom, 본문 크기 size를 노출한다. bottom과 size는 명세의 default, min, max를 따르는 정수 px이고 증감은 1이다. 명세 허용 한계는 각각 0~600, 8~100이다. 예시의 조작 범위 0~360과 16~60 및 ultrawide 지원을 실제 레이아웃으로 조정해 회신한다. background와 portrait는 선택한 작품의 assets/backgrounds/와 assets/portraits/ 아래 PNG 상대 경로다. 누락 시 편집기는 중립 배경이나 인물 없는 화면을 사용한다.
- 기준은 1600×900, 왼쪽 위 원점, 오른쪽과 아래가 양의 방향이다. 대화창은 아래 중앙 앵커로 1400×210이다. 16:9에서 x=100, y=690−bottom이다. 프리팹에서 읽은 초기 bottom은 46이다. 이름표는 창 왼쪽 위에서 (+30, −39), 332×58이다. 이름은 (+56, −34), 크기 26이다. 본문은 (+56, +49), 1230×106, 크기 27이다. 21:9 미리보기는 2100×900에서 가운데 정렬한다. 비율별 기본 배치 후 작품 공통값을 적용하고 개인 글자 배율은 마지막에 한 번 적용한다.
- Classic의 PlayScreen 참조와 PlayDialogueBox.ApplyLayout, SetTextScale, FitLine, UI 재생성 및 UltraWide_HudInBoard 뒤 최종 값을 확인한다. 교체 그림은 최대 8 MiB, 1~4096 × 1~2048, 8비트 RGB/RGBA, 비인터레이스 단일 PNG다. 알파를 유지하고 창 전체에 늘린다. 9분할 테두리는 없다. 전부 검증한 다음 한 번에 적용한다.
- 작품의 game/ui/overrides.json은 UTF-8, 최대 64 KiB, formatVersion 정수 1과 dialogue 객체로 구성한다. 키 부재는 상속이다. image는 작품 루트 기준 game/ui/images/소문자SHA256.png다. 파일 내용과 이름의 지문을 모두 검사한다. 형식 불명, 중복 키, 링크, 범위 이탈, 절대 경로와 상위 이동은 거절한다. 사라진 키는 Launcher가 원문 값을 보존하고 배포를 보류한다. 최초 실패는 안전한 기본값, 후속 실패는 직전 정상 세트를 표시한다.

## 표시 보고와 실시간 수치

기존 KED_STUDIO_READING의 v=2 JSON에 선택 필드 design과 scene을 추가한다. 기존 session, project, request, pid와 player.lock 조건을 유지한다. revision은 대사 화면, edit는 문구 교체 전용이다. 새 실행 인수는 없다.

- design.digest는 설정 파일 원문 바이트의 소문자 SHA-256이다. 설정이 없으면 빈 바이트열의 SHA-256이다. 같은 파일명의 원본을 골라도 변경된 PNG의 해시가 새 경로에 들어가므로 설정 지문도 바뀐다. 플레이 중에는 포커스 복귀와 설정 교체를 감지해 다시 읽는다. Launcher에서 실행 중인 게임으로 전환해도 실제 보고 전에는 미확인이다.
- design.screen은 dialogue다. 읽은 뒤 state=pending, 실제 대화 화면이 해당 구성을 그린 뒤에만 play 또는 preview에서 displayed를 보낸다. 실패는 rejected와 property(image, bottom, size 또는 dialogue), reason(제어 문자 없는 1~240자)을 보낸다. 홈 표시는 대화 표시 완료가 아니다. 진행, 읽음, 보상과 저장 슬롯을 변경하지 않는다.
- scene은 현재 대사에서 화면에 최종 적용한 전체 표본이다. [표본 예시](../../tests/fixtures/templates/dialogue/scene.json)의 키를 따른다. sequence는 1부터 시작하여 같은 화면에서도 변경될 때 증가한다. 배경과 BGM이 없으면 null이다. 슬롯은 고유 slot, 무대 또는 덮는 화면 키 place, 인물, 표시 그림, 깊이, 위치, 배율, 회전과 표시 여부를 보낸다. 카메라는 X, Y, 확대율, 회전각이다. 수치는 런타임에서 최종 적용한 단위를 그대로 보낸다. stats는 현재 수치, conditions는 현재 달성 여부다. 각각 안정된 키를 쓴다. 슬롯 최대 64개, 스탯과 조건은 각각 최대 256개다. 누락된 표본은 Launcher가 추측하지 않는다.
- StudioDisplay.Snapshot과 StudioConnection의 변경 감지에 두 필드를 연결한다. 현재 revision과 edit만 검사하므로 같은 대사의 카메라 변화도 전송 대상에 넣어야 한다. 변경 시 150~250ms 간격, 정지 시 1초마다 전체 상태를 보낸다. 길이 2바이트 big-endian을 유지한다. LivePreviewServer.Write의 기존 4096바이트 제한을 Studio v2 보고에 한해 32768바이트로 확장한다. Launcher에서 돌아오는 문구 명령은 4096바이트를 유지한다.

## 회신할 결과

1. 예시 네 가지의 판독 결과, 실제 조작 범위와 비율별 최종 좌표, 카메라·슬롯 단위 및 조건 ID의 의미를 회신한다.
2. 기존 설치본과 충돌하지 않는 Windows x64 Classic 설치 ZIP 또는 template 폴더, 별도 ked-template.sha256, 소스 커밋과 판을 전달한다. 오프라인 통합본에는 Cycle의 실제 Windows 패키지와 별도 지문도 필요하다. Cycle의 대화 편집 지원은 Classic 확인 후 진행한다.
3. 일반·울트라와이드 화면 캡처, 동일 대사 안의 장면 변화, 표시 완료와 거절의 비식별 보고를 전달한다. 미지원 설치본에서 재현하려면 견본을 작품으로 복사하고 게임 구성을 연다. 현재는 미지원 안내가 나온다. 게임 실행 후 현재 장면을 열어도 장면 표본은 미수신이다.

연출 도구의 새 창은 기존 작품 경로와 --line 줄ID로 연다. 이미 열린 창에서 직접 이동하려면 Story Tools의 WorkspaceEndpoint가 hello에 locate를 광고하고 해당 줄 선택 후 completed를 반환해야 한다. 현재 판에서는 입력을 보존하고 검색할 줄 ID를 안내한다.
