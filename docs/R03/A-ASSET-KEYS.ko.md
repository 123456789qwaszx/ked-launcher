# L09-R03-2 · KED 에셋 키 규격 1

2026-12-27 결정. 아래는 전환 목표다. 현재 제품에 적용된 부분은 마지막 절을 따른다.

## 1. 결정과 근거

프로젝트 내부의 파일 참조는 **자료 종류와 종류별 상대 키의 쌍**이다. 명령이 종류를 정한다. 같은 이름의 배경과 팝업은 공존한다. 같은 종류에서도 폴더가 다르면 구분한다. 파일명으로 다시 찾거나 누락된 폴더를 추측하지 않는다.

R03-1에서 같은 Classic 사본의 School/Room.png를 Tools와 Assets는 찾았지만 Launcher는 누락으로 판정했다. 오디오 night/bell은 Launcher만 받아들였고 표정 1은 01.png를 둔 Launcher 검사에서 실패했다. 세 경우 모두 생산자와 소비자의 변환 규칙이 달랐다. 각 프로그램은 같은 라이브러리로 키를 만들고 실제 파일을 찾는다.

| 종류 | 실제 프로젝트 경로 | 명령 또는 정의에 쓰는 값 |
|---|---|---|
| Background | assets/backgrounds/School/Room.png | school/room |
| CutInPanel | assets/cutin-panels/battle/flash.png | battle/flash |
| Popup | assets/popups/ui/phone.png | ui/phone |
| EmojiImage | assets/emojis/red/heart.png | red/heart |
| Audio | assets/audio/bgm/summer.wav | bgm/summer |
| Portrait | assets/portraits/Mina/a/01.png | 인물 mina, 의상 a, 표정 01 |

배경은 `<<bg_spawn bg school/room>>`, 소리는 `<<bgm bgm/summer 0.5s>>`로 쓴다. 두 번째 bgm은 예시 폴더다. 루트의 summer.wav는 summer다. bgm, sfx, voice는 같은 Audio 인덱스를 사용한다. audio/ 접두사 허용이나 자동 제거는 없다. 기존 견본은 전환 때 일괄 재작성한다.

초상은 명령에서 세 인수를 유지하고 조회할 때만 mina/a/01로 묶는다. 인물 설정 character.json은 별도 메타데이터다. Director의 화자 이름과 캐릭터 ID를 구분한다. 모션은 기존 소문자 영숫자와 밑줄로 된 정의 이름을 유지한다. emoji 명령은 정의 이름을 참조하고 정의의 프레임이 EmojiImage를 참조한다.

## 2. 키와 파일의 대응

- 종류 루트와 확장자는 위 표로 고정한다. 종류 루트는 소문자 그대로 쓴다. 스캐너가 OS 구분자를 /로 바꿔 프로젝트 상대 경로를 넘긴다. 명령과 저장 데이터에는 /만 허용한다.
- 키는 NFC 정규화 후 invariant 소문자로 변환한다. 각 경로 조각에는 한글을 포함한 문자와 십진 숫자(.NET char.IsLetterOrDigit), 밑줄, 붙임표, 내부 마침표를 허용한다. 빈 조각, 앞뒤 마침표, 공백, 절대 경로, 역슬래시, Windows 장치명, 끝의 .png 및 .wav는 거부한다. 첫 조각 assets와 Audio의 첫 조각 audio는 예약한다. 프로젝트 상위 경로와 표시 이름에는 이 규칙을 적용하지 않는다.
- 초상은 정확히 세 조각이다. 표정은 ASCII 한두 자리 숫자이며 00~99로 기록한다. 스캔한 1.png와 01.png가 함께 있으면 충돌이다. 한 개만 있으면 해당 실경로로 읽는다.
- AssetIndex는 중복을 만나면 두 경로를 보고하고 생성을 중단한다. Resolve는 누락 시 null을 반환한다. 새 파일만 NewProjectPath로 이름을 만든다. 기존 파일을 열거나 교체하거나 ZIP에 넣을 때는 Resolve가 반환한 원래 경로를 쓴다. 키 변환은 파일 시스템 보호를 대체하지 않는다. 실제 복사와 추출은 루트 이탈, 링크, 덮어쓰기를 별도로 검사한다.
- 보관함의 표시 이름은 변경 가능한 메타데이터다. 패키지 ID는 콘텐츠 식별에 사용한다. 단일 원고의 저장 경로 story/는 고정한다. R03-3에서 Launcher는 등록 시 입력한 원고 제목을 보관함 항목에 저장하고 검색과 조합 목록에서 읽는다. 외부 출처 제목과 개인 표시 이름을 분리한다. 동명은 창작자와 짧은 ID로 구별한다.

## 3. 책임과 배포 검사

공통 모듈 Ked.AssetKeys는 netstandard2.1, C# 9로 유지한다. 정본은 이 저장소 src/Ked.AssetKeys다. 도구와 Unity는 동일한 버전의 빌드 산출물을 소비한다. 앱마다 규칙을 복제하지 않는다. Unity는 실제 컴파일과 Player 검증을 거친다.

1. Tools가 명령 명세로 대본을 해석하고 종류, 키, 장면, 줄, 명령과 오류를 제공한다. 사용처 응답은 의미가 바뀌므로 st-assets/3으로 올린다. 실제 합성본의 지문을 확인한다. Launcher는 이 판독기를 배포 묶음에 포함하고 별도 편집기 설치에 기대지 않는다.
2. Assets와 Launcher는 같은 인덱스와 사용처를 대조한다. 템플릿은 CycleLandscape의 harbor와 seoha/a/01 같은 고유 참조를 별도로 선언한다. UI 자료와 모션·이모지 정의의 추가 의존성도 수집한다.
3. 전체 참조가 확인되기 전에는 미사용 확정과 삭제를 막는다. 누락, 충돌, 잘못된 키, 검사 실패는 배포를 중지하고 출처 위치와 조치 방법을 표시한다. Launcher는 대본을 공백으로 다시 분해하지 않는다.

## 4. 적용 순서와 판정

1. R03-2에서 공통 모듈, 키 왕복 및 충돌 테스트, Tools 카탈로그의 표정 정규화를 구현했다. 기존 st-assets/2와 나머지 실행 경로는 아직 전환 전이다.
2. R03-3에서 Launcher의 원고 표시 이름을 분리한다. 서로 다른 원고 두 편을 등록하고 재시작 후 검색, 이름 변경, 조합 대상과 패키지 ID 보존을 확인한다.
3. R03-4에서 Runtime과 Tools, Assets, Launcher의 스캔·배정·패키지·배포를 전환한다. 모든 견본과 생성기, 테스트 자료를 같이 변경한다. 구형 명령 별칭은 두지 않는다. 신구 조합을 릴리스하지 않는다.
4. Classic과 Cycle 각각에서 school/room과 night/room에 서로 다른 그림을 넣는다. 한국어 경로, 다른 대소문자, 중첩 WAV, 1과 01, 잘못된 audio/ 접두사, 누락·충돌을 확인한다. 정상 사례는 편집기, Player, ZIP 재실행에서 같은 자료가 선택되어야 한다. 오류 사례는 임의 선택과 배포를 막아야 한다.

공통 규칙 확인은 저장소 루트에서 `dotnet test tests/St.Authoring.Tests -c Release --filter FullyQualifiedName~AssetKeyTests`로 실행한다. 이 테스트는 메모리에서 경로와 키를 검사하며 실제 파일 접근이나 Unity 재생은 다루지 않는다.
