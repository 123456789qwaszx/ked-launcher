# L08-4 · 단일 Story 프로젝트와 실행 규격

2026-12-25 작성 · 구현 전 설계안 · [L08-3 조사](L08-3-STORY.ko.md)의 `stories/main/` 제안을 이 문서의 `story/`로 대체한다. 기존 형식의 변환기, 읽기 분기, 이전 명령행 별칭을 만들지 않는다. 아래 형식과 명령은 새 구현의 목표다.

## 1. 사용자가 보는 단위

한 프로젝트는 하나의 게임이다. 프로젝트를 열면 작업할 원고와 연출 대상이 결정된다. 프로젝트명은 바꿀 수 있다. 화자, 챕터, 장면, 에피소드, 대사, 분기, 회차는 작품 내부에서 계속 사용한다. 사용자가 별도의 Story를 생성하거나 선택하지 않는다.

- Launcher는 프로젝트 생성·복사, 템플릿 버전과 사용자 확정본 적용, 설치·검사·배포를 담당한다.
- Workbench는 한 프로젝트의 편집 세션, 도구 실행, 저장과 합성 조율, Player 및 현재 줄 연결을 담당한다.
- Director는 원고와 진행 그래프, Tools는 연출과 합성, Assets는 자료와 사용처를 담당한다.
- Template Editor는 런처가 관리하는 편집본을 수정한다. 프로젝트는 사용자가 명시적으로 적용한 확정본의 결과만 받는다.
- Player는 확정된 재생 파일과 자료를 읽는다. 실행 중 원고를 찾거나 원고를 자동 합성하지 않는다.

## 2. 제작 프로젝트의 전체 경로

예시 작품의 루트는 `D:\KED\여름 주파수`다. 아래 경로는 모두 작품 루트 기준이다. 선택 기능의 빈 디렉터리는 미리 생성하지 않는다.

| 경로 | 작성 주체와 의미 | 배포 |
|---|---|---|
| `ked-project.json` | Launcher가 발급한 작품 ID, 표시 이름, 고정 템플릿 정보 | 배포용으로 생성 |
| `ked-layout.json` | Launcher가 확정본을 적용한 이력과 원래 값 복원 정보. 기본 레이아웃이면 생략 | 제외 |
| `ked-sources.json` | 가져온 자료의 출처·이용 조건·지문 | 크레디트로 변환 |
| `story/project.vnproject.json` | Director의 유일한 원고 목차. 시작 노드, 화자, 챕터 관계 | 제외 |
| `story/chapters/<fileId>.vnstory.json` | Director의 판 파일. 원고 목차의 상대 경로는 `chapters/<fileId>.vnstory.json` | 제외 |
| `story/casting.json` | 배역·배경·음악 배정과 초안 상태. 사용 시에만 작성 | 제외 |
| `story/exported/*.progression.json` | Director의 진행 데이터 출력 사본 | 제외 |
| `story/exported/yarn/*.yarn` | Director가 내보낸 대사 층 | 제외 |
| `story/exported/.delivered.json` | Director가 출력한 파일 목록과 지문 | 제외 |
| `story/staging/*.yarn` | Tools의 연출 원본. 파일이 없는 빈 폴더로 합성 여부를 결정하지 않는다 | 제외 |
| `story/staging/.composed.json` | Tools가 마지막으로 합성한 파일의 지문 | 제외 |
| `story/shots/` | 장면 전용 모션 저작본. 사용하는 경우에만 생성 | 제외 |
| `story/.ked-sync.json` | 원고·연출과 확정 재생 파일의 마지막 성공 상태 | 제외 |
| `assets/portraits/`, `assets/backgrounds/`, `assets/audio/` 등 | 작품 소유 리소스. 기존 자산 키와 확장 규칙 유지 | 검토한 파일만 |
| `motions/*.motion-authoring.json` | 공용 모션 저작본 | 제외 |
| `game/script/index.json` | Director가 원고에서 생성한 챕터 순서와 기본 진입점 | 포함 |
| `game/script/*.progression.json` | 검증된 Chapter별 진행 그래프 | 포함 |
| `game/script/*.yarn` | 확정된 장면별 대사 또는 연출 합성본 | 포함 |
| `game/script/*.motions.json` | 장면 전용 모션 결과물 | 사용 시 포함 |
| `game/motions.json`, `game/emojis.json` | 공용 모션과 이모지 결과물 | 사용 시 포함 |
| `game/ui/overrides.json`, `game/ui/images/`, `game/theme/images/` | 적용된 UI 값과 이미지. Launcher가 명시적 적용 시에만 변경 | 적용분 포함 |
| `game/archive.json`, `game/ending.json` | Classic 전용 설정과 참조 | 해당 기능 사용 시 |
| `game/cycle/schedule.json` | Cycle 일정과 ChapterId 참조 | Cycle 필수 |
| `.ked/` | 로컬 작업용 잠금, 요청, 로그, 임시 저장과 복구 기록. Git·사본·배포 제외 | 제외 |

**저작 원본과 재생 결과를 구분한다.** `story/`는 한 곳뿐이다. `story/story/`, `stories/<name>/`, `game/story/<name>/`은 만들지 않는다. `game/`에는 템플릿 설정과 적용된 UI도 있으므로 재합성 때 폴더 전체를 비우지 않는다. `story/exported/`는 독립 저작 데이터가 아니다. `game/script/`를 직접 고쳤다면 변경을 알리고 덮어쓰기를 보류한다.

공유 저장소에 원고·연출·자료·확정 재생 파일과 상대 경로로 작성한 지문 기록을 함께 둔다. 절대 경로, 실행 중인 프로세스 정보, 사용자 설정, 세이브, 도구 실행 파일, 템플릿 설치 원본과 편집본은 프로젝트에 복사하지 않는다. 프로젝트 안에서는 `runtime.target.json`이나 `compose.json`으로 다른 프로젝트를 출력 대상으로 지정할 수 없다.

## 3. 식별자와 문서

### 작품 정보

`ked-project.json` 예시다. 버전과 지문은 예시이며 실제 설치본을 가리키지 않는다.

```json
{
  "format": "ked-project/2",
  "projectId": "574d342736444bbe93902965c914805c",
  "name": "여름 주파수",
  "template": {
    "id": "ked-template-classic",
    "version": "1.0.0",
    "fingerprint": "3cc5730e0d8353a35dece3aa242938ddcd23d62138fe24752501424d3787c5ad",
    "contentVersion": 1,
    "saveVersion": 1
  }
}
```

- 프로젝트 이름과 게임 템플릿 선택을 한 문서에서 확정한다. `ked-player.json`, `ked-template.required`, Story 이름, 현재 Story, 마지막 재생 Story, `targetId`를 없앤다. Player API 요구 사항은 설치 패키지의 실행 규격으로 판단한다. 프로젝트에 Player 설치 경로를 쓰지 않는다.
- `projectId`는 Launcher가 발급하는 32자리 소문자 GUID다. 이름 변경, 폴더 이동, 확정본 적용, 버전 변경, 재배포에서는 유지한다. 새 작품, 견본에서 생성, ‘내 작품으로 저장’은 새 ID를 발급한다. 단순 폴더 복제는 동일 작품으로 취급하며 실행 중인 다른 루트에 잘못 붙이지 않는다.
- `fingerprint`는 설치 원본의 매니페스트 바이트에 대한 SHA-256 소문자 64자리다. 템플릿 ID·버전·지문은 설치본에서, 콘텐츠·저장 규격은 해당 패키지 선언에서 가져온다. 직접 입력된 경로나 자동 최신 버전으로 대체하지 않는다.
- 표시 이름은 프로젝트가 소유한다. 원고의 제목은 편집용 메타데이터다. 배포 이름을 다르게 지정해도 원본을 고치지 않는다. 파일명, ChapterId, EpisodeId, 화자 및 대사 ID를 표시 이름에서 다시 만들지 않는다.
- 하나의 게임만 배포하므로 별도 대상 ID를 두지 않는다. `sessionId`는 실행 세션마다, `requestId`는 요청마다, `edition`은 ZIP 생성마다 새로 발급한다. 이 세 값은 어느 것도 저장 슬롯을 구분하는 키로 쓰지 않는다.

### 템플릿 패키지와 확정본

`ked-template/2`와 `ked-launch/2`를 사용한다. 패키지에는 템플릿 ID·버전·게시자·실행 파일·지원 플랫폼·최소 런처·지원 기능·콘텐츠/저장/편집 규격·파일별 지문을 둔다. 대상 Story와 견본 폴더 이름으로 규칙을 판정하지 않는다. 일정 기능은 명시된 기능과 해당 템플릿의 검증기로 확인한다.

| 설치 패키지 내부 | 의미 |
|---|---|
| `ked-template.json` | 패키지 명세와 파일 목록 |
| `Player/` | 빌드된 Unity 실행 파일과 종속 파일 |
| `Starter/` | 새 작품의 시작 자료 |
| `sample-project/` | 완성된 견본의 제작 자료 |
| `Editor/` | 편집 가능 항목, 기본값, 이미지 규격 |
| 카탈로그·스크린샷 | 설치 전에도 읽을 수 있게 런처 공급처에서 별도 제공 |

Starter와 견본은 동일한 상대 경로의 **생성 재료**다. 영구 프로젝트 ID나 자신의 패키지 지문을 내장하지 않는다. 패키지 제작 검사는 임시 작품을 구성해 실행한다. Launcher는 선택한 자료만 임시 루트에 복사하고 작품 정보와 ID를 발급한 뒤 검사를 통과하면 공개한다. 견본 실행도 임시 작품을 사용하며 원본을 바꾸지 않는다.

새 제작 프로젝트는 템플릿을 반드시 하나 지정한다. 설치 탭의 공용 Player나 PC에 등록한 외부 실행 파일로 누락된 템플릿을 대신하지 않는다. 공용 Player를 새 작품에 사용하려면 같은 규격의 템플릿 패키지로 제공한다. 설치본이 사라져도 프로젝트 목록, 원고와 자료는 열 수 있으며 게임 실행과 배포에 앞서 정확한 버전을 복구한다.

템플릿 변경은 게임 규칙과 필수 데이터가 맞는지 먼저 검사한다. 교체 시 Starter를 다시 복사하지 않는다. 원고·그래프·연출·자료·기존 ID를 보존하고 패키지 선택과 확정 UI 파일만 함께 갱신한다. 교체 실패 시 기존 상태를 유지한다. 같은 Story 구조를 쓴다는 이유만으로 Classic과 Cycle을 자동 호환시키지 않는다. 편집본 저장은 기존 프로젝트를 갱신하지 않는다.

## 4. 편집과 저장

| 상황 | 처리 |
|---|---|
| 빈 작품 | Launcher가 Director에 최초 원고 생성을 요청한다. 빈 상태에서는 작성 진입을 허용하고 재생·배포를 보류한다. 원고가 손상된 기존 작품에 새 파일을 덮어쓰지 않는다. |
| 원고만 있는 작품 | Director가 진행 JSON 및 대사 Yarn을 출력한다. 연출 원본이 없으면 대사 Yarn을 그대로 확정한다. |
| 연출이 있는 작품 | Director가 대사 층을 준비하고 Tools가 대사와 연출을 합성한다. 최종 Yarn 작성자는 한 번의 저장에서 하나뿐이다. 일부 장면만 연출된 경우 나머지 장면의 대사도 보존한다. |
| 원고 없이 재생 파일이 있는 작품 | 재생·검사·배포는 실제 파일로 판정한다. 원고 편집은 복구 안내를 보여 준다. 배포본을 제작 프로젝트로 등록하지 않는다. |
| 저장 실패·외부 변경 | 마지막 성공 결과를 보존하고 실패 이유를 표시한다. 새 원고가 반영됐다고 표시하지 않으며, 해결 전 최신본 배포를 막는다. |

Workbench 세션에서는 Workbench가 저장과 합성을 한 번만 조율한다. 도구가 독립 실행될 때만 자체 저장 경로를 쓴다. 회신에는 세션, 요청, 원고 리비전과 성공 여부를 포함한다. 작업 사본에서 생성 → 검증 → 원본 변경 여부 재대조 → 결과와 지문 기록 함께 반영 순서로 처리한다. 중단된 작업의 복구가 끝나기 전에는 편집·교체·배포를 진행하지 않는다.

`staging/` 폴더가 비어 있더라도 기존 합성 기록에 연출이 남아 있다면 삭제 의도를 확인한다. 빈 폴더를 근거로 기존 연출을 조용히 제거하지 않는다. 원고의 시작 노드와 진행 그래프의 진입점은 출력 시 일치시킨다. 파일 열거 순서로 시작 챕터를 고르지 않는다. Cycle은 일정에서 명시한 ChapterId로 진입한다.

재생본의 `game/script/index.json`은 원고 없이도 순서와 기본 진입점을 알 수 있도록 Director가 생성한다. 예시는 다음과 같다.

```json
{
  "format": "ked-script/1",
  "startChapterId": "summer_frequency_01",
  "chapters": ["summer_frequency_01.progression.json"]
}
```

`chapters`에는 같은 폴더의 파일명만 순서대로 기록한다. 해당 파일의 ChapterId는 유일해야 하며 기본 진입점과 일정이 가리키는 챕터가 있어야 한다. 각 그래프의 StartEpisodeId와 실행할 Yarn 노드가 유효해야 한다. 누락된 참조, 중복 대사 ID·노드, 목차에 없는 진행 파일은 검사 단계에서 알린다. 인덱스는 원고에서 다시 생성할 수 있는 출력물이다. 새 Story 선택 기능이나 별도 시나리오 편집 화면을 추가하지 않는다.

## 5. 실행 규격

### Launcher → Workbench

`KedWorkbench.exe --session "<임시 세션 파일 절대 경로>"`와 일회성 환경 변수 `KED_WORKBENCH_TICKET` 전달 방식을 유지한다. Launcher와 Workbench의 Start, 명령, 상태 및 파일 검증 코드를 같은 버전으로 변경한다.

| 세션 v2 항목 | 의미 |
|---|---|
| version, id, expires | 규격 2, 일회성 세션 ID, 시작 허용 기한. 만료는 시작 요청에 적용 |
| root, projectId, projectHash | 정규화된 절대 경로, 작품 ID, 열 때의 프로젝트 명세 지문 |
| settings, follow, openHome | 런처가 제공한 로컬 설정 경로, 따라가기, 최초 홈 열기 여부 |
| player, features, problem | 검증된 Player 실행 파일 경로와 지문, 지원 기능, 실행 불가 사유 |
| tools | 역할, 도구 ID·버전, 실행 파일과 지문, 필요한 경우 합성 CLI, 설치 상태 |

Story 선택, 원고 선택, 별도의 binding 본문은 보내지 않는다. Workbench는 루트에서 작품 정보를 읽고 ID와 명세 지문을 대조한다. Writer는 `story/project.vnproject.json`, Stager는 `story/staging/`, Assets는 프로젝트 루트를 사용한다. 최초 작성은 Writer의 명시적 생성 명령으로만 한다. 원고나 연출이 없을 때 단순 조회가 파일을 만들지 않는다.

- 같은 루트·작품 ID·명세 지문을 가진 작업 공간이면 기존 창으로 복귀한다. 다른 프로젝트로 전환할 때 미저장 작업과 실행 중인 게임을 확인한다. 템플릿 교체와 이름 변경은 열린 세션을 닫은 뒤에만 허용한다.
- 도구 설치가 필요하면 Workbench가 Launcher에 요청한다. Launcher가 검증한 경로만 다시 전달한다. Player를 사용할 수 없어도 원고 작성과 복구 가능한 관리 작업은 허용한다.
- 활성 Workbench가 있으면 Launcher는 해당 세션에 실행을 요청한다. 없으면 런처 단독 미리보기도 같은 실행 규칙을 사용한다. 같은 루트에 독립적인 제어 주체 둘을 만들지 않는다.
- 저장·줄 이동·표시 응답은 세션, 요청 ID, 대상 작품, 대사 ID, 리비전을 해당 작업에 맞게 대조한다. 늦은 응답, 재사용된 요청, 이전 작품의 쓰기는 거부한다. 진행 중인 저장이 끝나기 전에는 배포나 프로젝트 전환을 보류한다.

### Launcher 또는 Workbench → Player

공통 인수는 `--project <절대 경로> --ked-launch <의도>`다. Player는 해당 루트의 `ked-project.json`에서 작품과 템플릿 정보를 읽는다. 실행 파일에 내장된 템플릿 ID·버전·지원 규격을 대조한다. 패키지 파일 지문 검사는 Launcher 몫이다. `--story`, `--target-story`, `--target-id`와 명세를 복제하던 개별 인수는 제거한다.

| 의도 | 추가 인수 | 동작 |
|---|---|---|
| `studioHome` | 없음 | 제작용 게임 홈. 새 회차를 강제로 시작하지 않는다 |
| `previewStart` | 없음 | 기본 진입점에서 임시 미리보기. 지원하는 템플릿만 제공 |
| `previewLine` | `--preview-line line:<id>` | 지정 대사 미리보기 |
| `seek` | `--preview-line line:<id> --at-us <0 이상 정수>` | 해당 대사의 연출 시각으로 이동. 마이크로초 단위 |
| `stand` | `--stand <인물 키>`, 선택적으로 `--beside`, `--background`와 각 자료 키 | 인물과 배경 확인 |
| `distributionHome` | 없음 | 감상용 게임 홈. 편집·탐색·세션 요청 금지 |

```powershell
& $player --project 'D:\KED\여름 주파수' --ked-launch studioHome
& $player --project 'D:\KED\여름 주파수' --ked-launch seek --preview-line 'line:sf01_007' --at-us 600000
```

예시는 서로 다른 최초 실행 사례다. 이미 게임이 열려 있으면 재실행하지 않는다. ‘게임으로’는 창만 활성화하고 현재 플레이를 유지한다. 제작용 Player의 실행 잠금과 요청 파일은 `.ked/`에서 관리한다. 최초 실행과 후속 요청에 같은 의도·인수 검사를 적용한다. 중복 인수, 허용되지 않은 요청, 지원하지 않는 기능은 오류로 돌려준다. 임의로 홈이나 새 게임으로 전환하지 않는다.

`previewStart`는 새로 제안하는 기능이다. 일정 주도형 템플릿처럼 일반 첫 장면 재생이 게임 규칙과 맞지 않으면 해당 기능을 선언하지 않는다. 이때 게임 홈에서 시작하도록 안내한다. 줄 미리보기와 탐색은 별도 기능이다.

## 6. 배포와 저장

### Windows ZIP

| 배포 경로 | 용도 |
|---|---|
| `<작품명>.exe` | KedStart 실행 파일 |
| `start.json` | 이번 배포 식별자, Player 파일명과 실행 파일 지문 |
| `Player/` | 선택한 버전의 Player와 실제 종속 파일, 고지문 |
| `Content/<edition>/ked-project.json` | 원본의 작품 ID와 템플릿 정보를 보존한 배포 명세. 배포 표시 이름 적용 |
| `Content/<edition>/game/` | 확정된 재생 데이터, 적용된 UI와 규칙 설정 |
| `Content/<edition>/assets/` | 사용 자료 및 제작자가 검토해 추가한 자료 |
| `Credits.txt`, `README.txt` | 출처와 이용 조건, 감상자 안내 |

```json
{
  "format": "ked-start/3",
  "edition": "86ed13d1c91f47368d4f5bc7c87da6b8",
  "player": "KedPlayer.exe",
  "sha256": "0258d939c51bb628df11225b0d8a8a45984648a9745b9051b139f9ef0c3ea697"
}
```

배포 이름과 해시는 예시다. KedStart는 같은 폴더에서 시작 정보를 읽고 `Player/<player>`와 `Content/<edition>`을 계산한다. 절대 경로·상위 이동·링크를 거부하고 Player 파일과 지문, 작품 명세, 재생 목록을 확인한다. 제작 세션 환경 변수를 제거하고 Player에 콘텐츠 루트와 `distributionHome`만 전달한다. 배포본은 Launcher, Workbench, 편집기, 원고, 사용자 템플릿 보관함 없이 실행된다.

Launcher는 제작용 `ked-project.json`으로 프로젝트를 열고, 원고 유무는 편집 가능 여부 판정에만 사용한다. 배포 콘텐츠의 명세에는 `distribution: true`를 기록해 제작 프로젝트로 잘못 여는 일을 막는다. 제작 프로젝트는 해당 키를 두지 않는다. Player는 배포 표시와 실행 의도가 서로 다르면 거부한다. 단순히 원고가 없다는 이유로 배포본이라고 판단하지 않는다.

기존 검사 → 포함 자료 및 이용 조건 확인 → ZIP 저장 흐름을 유지한다. 검사 시점과 압축 직전·완료 시점에 명세 및 포함 파일 변경을 확인한다. 실패·취소 시 임시 ZIP만 정리한다. 기존 ZIP은 덮어쓰지 않는다.

### 저장 데이터의 수명

사용자별 영구 저장소 아래 `saves/<studio|release>/<projectId>/<templateId>/<saveVersion>/`을 사용한다. 경로에 쓰는 ID와 버전은 형식 검사 후 사용한다. 프로젝트 디렉터리와 ZIP에는 저장 데이터를 넣지 않는다.

| 행동 | 결과 |
|---|---|
| 작품명 변경, 경로 이동, 같은 작품 재배포 | 같은 저장 위치. 빌드 버전과 edition은 키에서 제외 |
| 새 프로젝트, 견본에서 생성, 사본 저장 | 새 projectId로 독립 |
| 레이아웃 확정본 교체 | 작품 ID와 저장 규격이 같으면 기존 저장 위치 유지 |
| templateId 또는 saveVersion 변경 | 별도 저장 위치. 자동 변환·삭제 없음 |
| studioHome과 distributionHome | 제작용과 감상용 저장 분리 |
| 미리보기·탐색·인물 확인 | 임시 상태 사용. 실제 이어하기·업적·앨범을 갱신하지 않음 |

같은 경로를 찾는 것과 실제 복원 가능 여부는 별개다. 저장한 ChapterId·EpisodeId나 템플릿 고유 상태를 복원할 수 없으면 이유를 표시하고 저장 원본을 보존한다.

## 7. 구현 순서와 완료 기준

1. 공통 견본을 만든다. 빈 작품, 대사만 있는 작품, 연출과 여러 챕터가 있는 Classic, 일정 주도 Cycle을 새 규격으로 구성한다. 제작용·배포용 명세와 잘못된 요청 예제를 각 저장소의 계약 테스트에서 공유한다.
2. Director, Tools, Assets, 샷 모션 출력 및 Launcher 배정·보관함의 경로를 바꾼다. `story/chapters`의 목차, 출력 지문, 변경 감지, 임시 사본, 리소스 삭제 보호를 함께 확인한다.
3. 공통 Runtime, 템플릿 패키징, Classic과 Cycle을 갱신하고 두 Player를 다시 빌드한다. 홈·줄 이동·회차·일정·저장·복원을 실물로 확인한다.
4. Launcher, Workbench, KedStart의 판독기와 작성기를 같은 규격으로 변경한다. 세션 테스트, 동일 대사 ID를 가진 두 작품 간 전환, 이전 세션의 지연 응답, 복구, ZIP 독립 실행을 검증한다. Workbench 잠금 정보와 배포 묶음도 갱신한다.
5. 런처에서 다중 Story 선택·비교와 중복된 제작 도구 진입점을 제거한다. 자료 가져오기, 사본 저장, 원고 최초 생성과 설치 복구 경로를 확인한다. 기존 규격과 명령행 우회 경로가 남지 않았는지 검색한다.

완료 기준은 새 프로젝트 생성부터 원고 저장, 연출 합성, Player 확인, 템플릿 확정본 적용, 배포본 재실행까지 사용자가 Story를 선택하거나 내부 경로를 지정할 일이 없는 것이다.
