# 처음 쓰는 사람의 안내 — 툴 셋과 유니티

이 툴 셋으로 비주얼 노벨의 장면을 만들고 유니티에서 봅니다. 작가 · 연출가 · 애니메이터가 툴을 하나씩 맡고, 연출가와 애니메이터는 유니티를 직접
열어 결과를 봅니다.

툴마다의 자세한 조작은 각 툴의 설명서(6절 — 런처 카드의 「쓰는 법 ↗」)에 있습니다. 이 문서는 **툴들이 어떻게 이어지고, 무엇이 어디에 생기고, 유니티에 어떻게 들어가는가**만
적습니다.

## 1. 한눈에

툴은 유니티와 직접 이어지지 않습니다. **툴이 유니티 프로젝트 안의 정해진 폴더에 파일을 써 넣고, 유니티는 재생할 때 그 파일을 읽습니다.** 재생하는
동안 파일이 바뀌면 유니티가 다시 읽고 지금 줄을 다시 틉니다 — 툴에서 고치고 유니티 창으로 돌아가 보면 됩니다.

```
작가        Story Director ──▶ 진행 JSON(챕터 · 장면 · 에피소드 · 선택지) ──────────────┐
                          └──▶ 대사 Yarn(대사만 — 연출 없음)                          │
                                     │ 줄 ID로 합친다                                  ▼
연출가      Story Tools ── 줄마다 연출을 붙인다 ──▶ 게임용 Yarn(대사 + 연출) ──▶  유니티 프로젝트
                                                                                (Assets/Dialogue/…)
애니메이터  Character Rig ── 몸짓 · 이모지를 만든다 ──▶ motions.json · emojis.json ──▶      │
                                                                                     ▼
                                                     유니티에서 재생해 본다(연출가 · 애니메이터)
```

| 누가 | 툴 | 하는 일 | 내는 것 | 유니티로 가는 길 |
|---|---|---|---|---|
| 작가 | Story Director | 챕터 · 장면 · 에피소드, 대사 · 선택지 · 조건 | 챕터마다 진행 JSON, 장면마다 대사 Yarn | 진행 JSON은 저장할 때 정해 둔 유니티 폴더로 복제됩니다. 대사 Yarn은 Story Tools가 가져갑니다 |
| 연출가 | Story Tools | 줄마다의 연출 — 카메라 · 자리와 구도 · 표정 · 몸짓 · 이모지 · 화면 | 게임용 Yarn(대사 + 연출) | 고칠 때마다 유니티 폴더에 바로 씁니다(저장 단추가 없습니다) |
| 애니메이터 | Character Rig | 캐릭터의 몸짓(모션)과 이모지 | `motions.json` · `emojis.json` | 저장할 때 유니티 폴더에 바로 씁니다(자리를 정해 두었을 때 — 3절) |

## 2. 준비

**툴** — 런처 하나로 받습니다.

1. [ked-launcher의 Releases](https://github.com/123456789qwaszx/ked-launcher/releases)에서 `ked-launcher-v…-win-x64.zip`을 받아, 문서나 바탕 화면처럼
   쓸 수 있는 폴더에 풉니다(`Program Files`는 안 됩니다).
2. `KedLauncher.exe`를 엽니다. 처음에 Windows가 막으면 「추가 정보」 → 「실행」.
3. 자기 툴의 카드에서 「받기」 → 「실행」. 새 판이 나오면 카드에 뜹니다. 옛 판은 남아 있어 골라 열 수 있습니다.

**유니티** — 연출가 · 애니메이터.

- Unity 6(6000.3)을 Unity Hub로 깔고, 개발자가 알려 준 게임 프로젝트를 엽니다(기준은
  [ked-presentation-runtime](https://github.com/123456789qwaszx/ked-presentation-runtime)).
- 여는 씬은 `Assets/Samples/Scenes/PresentationSample.unity`입니다.

**이야기 폴더** — 이야기 하나가 폴더 하나입니다. 팀은 이 폴더를 Git으로 주고받습니다.

```
<이야기>/
  <이야기>.vnproject.json · story/   Story Director의 프로젝트(작가가 연다)
  exported/                         Story Director가 저장할 때마다 다시 쓴다 — 손대지 않는다
    <챕터>.progression.json          진행 JSON
    yarn/<챕터>_<장면>.yarn          대사만 든 Yarn
  staging/                          Story Tools의 연출 층(연출가가 연다)
    compose.json                    대사 · 유니티 폴더와의 짝(3절)
  shots/ 등                         Character Rig의 저작본(*.motion-authoring.json — 자리는 자유)

<유니티 프로젝트>/Assets/Dialogue/Story/<이야기>/   게임이 읽는 자리 — 진행 JSON · 게임용 Yarn(손대지 않는다)
```

## 3. 처음 한 번 — 툴과 유니티를 잇는다

PC마다 한 번 합니다. 경로는 PC마다 다릅니다.

**Story Director(작가 또는 그 PC의 사람)**

1. 이야기 폴더의 프로젝트를 열고 [⚙ 설정] → 「내보내기 (복제할 폴더 선택)」.
2. **진행 JSON**의 복제할 폴더에 `<유니티 프로젝트>/Assets/Dialogue/Story/<이야기>`를 고르고 확인합니다. 다음 저장(Ctrl+S)부터 거기로 복제됩니다.
3. **대사 Yarn**은 비워 둡니다 — 대사 Yarn은 Story Tools가 연출과 합쳐 유니티로 보냅니다(같은 폴더에 두 벌이 들어가면 같은 이름의 노드가
   겹칩니다).

이 설정은 프로젝트 곁의 `runtime.target.json`에 적힙니다. PC마다 다르니 Git에 올리지 않습니다.

**Story Tools(연출가)**

1. 툴바의 **「이야기 잇기…」** 를 누르고 세 칸을 채운 뒤 「잇고 열기」를 누릅니다.
   - **이야기 폴더** — Story Director의 프로젝트가 든 폴더. 그 안의 `exported/yarn`이 대사, `staging`이 연출이 됩니다(`staging`은 없으면
     만듭니다). Story Director에서 이 이야기를 한 번도 저장하지 않았으면 대사가 없어 잇지 못합니다.
   - **게임 폴더** — `<유니티 프로젝트>/Assets/Dialogue/Story/<이야기>`(Story Director의 진행 JSON과 같은 폴더).
   - **모션 파일** — Character Rig가 쓰는 `*.motions.json`(없어도 됩니다). 고르면 타임라인에 모션의 길이와 곡선이 보입니다.

   짝은 `<이야기>/staging/compose.json`에 상대 경로로 적히고, 툴이 곧바로 `staging`을 열어 대사와 합칩니다.
2. 그다음부터는 「대본 폴더 열기…」(또는 최근 목록)로 **`<이야기>/staging`** 을 엽니다. ⚠ 유니티의 게임 폴더를 열면 대사와 합치지 않습니다 —
   작가가 고친 대사가 들어오지 않습니다.

**Character Rig(애니메이터)**

1. 저작본을 열고(새 문서면 먼저 「다른 이름으로…」 저장) 툴바의 **「게임 파일 자리…」** 를 누릅니다.
2. **motions.json** · **emojis.json** 칸에 유니티 프로젝트 안의 파일을 고르고 「정하기」를 누릅니다(쓰지 않을 것은 비워 둡니다). 자리는 저작본 곁의
   `<이름>.game.json`에 적히고, 다음 저장(Ctrl+S)부터 거기에 씁니다.
3. 이미 있는 파일(예: 견본의 `Assets/Dialogue/motions.json`)을 고르면 **덮어도 되는지 한 번 더 묻습니다** — 「덮어도 된다 — 정하기」를 누르면 다음
   저장이 그 파일을 이 저작본의 것으로 바꿉니다(원래 내용은 사라집니다). 견본을 남기려면 새 이름(예: `Assets/Dialogue/<이야기>.motions.json`)을
   고르고 유니티의 More Motions Json에 꽂습니다.

> 「이야기 잇기…」와 「게임 파일 자리…」는 Story Tools · Character Rig의 **v0.1.0 다음 판부터** 있습니다. v0.1.0이면 런처에서 새 판을 받습니다.
> 그 전에는 개발자가 명령줄(`st compose` · `mt target`)로 한 번 해 두고 `compose.json` · `.game.json`을 함께 올립니다.

**유니티(연출가 · 애니메이터)**

1. `PresentationSample.unity`를 열고 하이어라키의 `[VNAppBootstrap]`을 고릅니다.
2. **Story Folder** — 기본 `Assets/Dialogue/Story` 그대로 둡니다. 하위 폴더까지 읽으므로 이야기마다 폴더를 두면 됩니다. 바꾸더라도
   `Assets/Dialogue` 안에 둡니다 — 대본(`.yarn`)은 거기서만 찾습니다.
3. **Motions Json · More Motions Json · Emojis Json** — Character Rig가 쓰는 파일을 **꽂습니다**. 비워 두면 에디터에서
   `Assets/Dialogue/motions.json` · `emojis.json`을 시작할 때 한 번 읽을 뿐, **재생 중에 고친 것을 다시 읽지 않습니다**. 모션 파일이 여럿이면
   More Motions Json에 더합니다(같은 이름이 두 파일에 있으면 콘솔에 오류가 뜨고 앞의 것을 씁니다).
4. 이모지를 쓰면 그 그림(PNG)을 `Resources/Emojis/` 폴더(예: `Assets/Samples/Content/Resources/Emojis/`)에 넣고 Texture Type을
   **Sprite (2D and UI)** 로 둡니다 — 유니티는 이모지의 그림을 PNG의 이름으로 찾습니다.
5. 씬을 저장합니다.

유니티 쪽의 자세한 것은 런타임의 [README](https://github.com/123456789qwaszx/ked-presentation-runtime/blob/dev/README.md#툴로-만든-것을-유니티에서-보기)에 있습니다.

## 4. 매일의 흐름

1. **작가**가 Story Director에서 쓰고 저장합니다 → `exported/`가 다시 쓰이고, 진행 JSON이 유니티 폴더로 복제됩니다.
2. **연출가**가 Story Tools 창으로 돌아오거나 F5를 누르면 작가의 대사를 들여와 합치고, 유니티 폴더에 게임용 Yarn을 씁니다. 새 줄은 「연출 없음」,
   글이 바뀐 줄은 「다시 볼 것」 딱지가 붙습니다. 연출을 고칠 때마다 곧바로 유니티 폴더에 쓰입니다.
3. **애니메이터**가 Character Rig에서 저장하면 → 상태 줄에 "게임에 썼다"가 뜨고 유니티 폴더의 파일이 바뀝니다.
4. **유니티**에서 ▶ 재생 → 타이틀의 [처음부터] → 챕터 카드 → 장면.
   - 재생하는 동안 Yarn · 모션 · 이모지 파일이 바뀌면 0.5초 안에 다시 읽고 **지금 줄을 다시 틉니다**.
   - 챕터 · 장면이 새로 생겼거나 진행 JSON이 바뀌었으면 재생을 멈췄다 다시 켭니다(재생을 시작할 때 폴더를 훑습니다).
   - 키: `Space` 다음 대사 · `R` 한 줄 되감기 · `T` 지금 줄 다시 · `좌/우 Ctrl`(누르는 동안) 빨리 넘기기 · `A` 자동 진행 · `S` 빠르게 ·
     `D` 느리게(0.5 → 0.25 — 몸짓을 볼 때) · `F1` 자리 격자 · `F2` 인물 표지(F1 · F2는 에디터에서만).

## 5. 막혔을 때

| 증상 | 볼 것 |
|---|---|
| 유니티에서 챕터 카드가 하나도 없다 | Story Director의 진행 JSON 복제할 폴더(3절) · 검증 오류로 진행 JSON이 나가지 않았는지(Story Director의 [구성] 탭 「검증 보고」) |
| 작가가 고친 대사가 유니티에 안 보인다 | Story Tools를 `staging` 폴더로 열었는지 · Story Tools 창으로 한 번 돌아왔는지(또는 F5) |
| Story Tools에 "손으로 고친 게임 yarn" 띠가 선다 | 누가 유니티 폴더의 Yarn을 직접 고쳤다. 게임용 Yarn은 손대지 않는다 — 대사는 Story Director에서, 연출은 Story Tools에서. 「덮어쓰기」로 다시 합친다 |
| 몸짓을 고쳤는데 그대로다 | Character Rig 상태 줄에 "게임에 썼다"가 떴는지(게임 파일 자리 — 3절) · 유니티의 Motions Json 칸에 그 파일이 꽂혔는지(비워 두면 재생 중에 다시 읽지 않는다) |
| 이모지가 그림 없이 뜬다 | 그 PNG가 `Resources/Emojis/`에 같은 이름으로 있는지 · Texture Type이 Sprite인지(3절) |
| 노드 이름이 겹친다는 알림 | 대사 Yarn이 유니티 폴더에도 복제되었다 — Story Director의 대사 Yarn 복제할 폴더를 비운다 |
| 툴이 잠깐씩 멈춘다(Story Director) | 툴이 적어 둔 `%LOCALAPPDATA%\VnTool\logs\slow.log`를 개발자에게 보낸다 |

## 6. 툴마다의 설명서

| 툴 | 처음이면 | 조작 전부 |
|---|---|---|
| Story Director | zip 안의 「먼저 읽어주세요.txt」 | [작가 설명서](https://github.com/123456789qwaszx/ked-story-director/blob/main/docs/writer-guide.md) |
| Story Tools | — | [화면의 쓰는 법](https://github.com/123456789qwaszx/ked-story-tools/blob/main/docs/USER-GUIDE.md) |
| Character Rig | [그림 설명서](https://github.com/123456789qwaszx/ked-motion-tool-characterRig/blob/main/docs/guide/README.md) | [쓰는 법](https://github.com/123456789qwaszx/ked-motion-tool-characterRig/blob/main/docs/USER-GUIDE.md) |
| 유니티(런타임) | [README — 툴로 만든 것을 유니티에서 보기](https://github.com/123456789qwaszx/ked-presentation-runtime/blob/dev/README.md#툴로-만든-것을-유니티에서-보기) | 사용법 · 대본의 꼴 · 커맨드 — 같은 README |
