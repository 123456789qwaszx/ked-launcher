# ked-launcher — 명세 (v1)

2026-12-09 · [`PLAN.md`](PLAN.md) §3에서 정한 대로다. 지은 것의 상태는 `PLAN.md` §6.4.

차례: 1 릴리스의 약속 · 2 런처의 폴더 · 3 구조 · 4 릴리스를 읽는다 · 5 깐다 · 6 실행한다 · 7 짝 · 8 화면 · 9 잘못될 때 · 10 시험 · 11 런처 자신의 릴리스

---

## 1. 릴리스의 약속 — 툴 저장소가 지킨다

### 1.1 릴리스 하나에 붙는 것

- 태그 `v<주>.<부>.<수>`(예: `v0.1.0`).
- 플랫폼마다 zip 하나 — 이름은 저장소가 정한다.
- **`release.json`** — 이름은 꼭 이것이다. 런처는 이 파일로 나머지를 안다.

`release.json`이 없는 릴리스는 런처에 없는 것이다.

### 1.2 `release.json` — `ked-release/1`

```json
{
  "format": "ked-release/1",
  "tool": "ked-motion-tool-characterRig",
  "name": "Character Rig",
  "summary": "캐릭터 모션과 이모지를 짓는다 — 애니메이터의 툴",
  "version": "0.1.0",
  "packages": {
    "win-x64": {
      "asset": "ked-motion-tool-characterRig-v0.1.0-win-x64.zip",
      "run": "Mt.App.exe",
      "sha256": "…64자…"
    }
  },
  "pins": [
    { "repo": "ked-presentation-runtime", "part": "presentation-core", "commit": "7847bf63" }
  ],
  "formats": { "reads": ["motion-authoring/3"], "writes": ["motions/2", "emojis/2"] }
}
```

| 칸 | 꼭 | 뜻 · 규칙 |
|---|---|---|
| `format` | ○ | `ked-release/<수>`. 수가 런처가 아는 것(1)보다 크면 그 릴리스를 읽지 않고 "런처를 새 판으로"라고 알린다 |
| `tool` | ○ | 저장소 이름. 런처의 `tools.json`에 적힌 것과 같아야 한다(다르면 거절) |
| `name` | ○ | 카드의 이름 |
| `summary` | | 카드의 한 줄 |
| `version` | ○ | 태그에서 `v`를 뗀 것과 같아야 한다(다르면 거절) |
| `packages` | ○ | 열쇠는 .NET의 플랫폼 이름(`win-x64` · `osx-arm64`). 런처 v1은 `win-x64`만 본다 — 없으면 "이 PC용이 없다" |
| `packages.*.asset` | ○ | 같은 릴리스에 붙은 zip의 이름 |
| `packages.*.run` | ○ | zip을 푼 폴더에서 열 파일. 폴더 밖을 가리키면(`..` · 절대 경로) 거절 |
| `packages.*.sha256` | | zip의 지문. 있으면 받은 뒤 견준다 |
| `pins` | | 런타임의 어느 부품을 어느 커밋에서 떴나. `part`의 낱말은 `presentation-core`(연출 코어 — `Assets/Ked.Presentation/Core`) · `progression-core`(진행 코어 — `Assets/Ked.Progression/Core`). `commit`은 7자 이상 |
| `formats` | | 읽고 쓰는 파일의 형식 — 보이기만 한다 |

모르는 칸은 무시한다(뒤에 칸을 더해도 옛 런처가 읽는다).

### 1.3 저장소에서 `release.json`을 내는 법

- 저장소 뿌리에 바탕 `release.json`을 둔다 — `version`은 `"0.0.0"`, `asset`은 `{version}` 자리표시로(`…-v{version}-win-x64.zip`), `sha256`은 없다.
- 릴리스 워크플로가 ① 빌드 · 시험 ② zip ③ 바탕의 `version` · `{version}`을 태그의 판으로 바꾸고 `sha256`을 채워 ④ zip과 함께 붙인다.
- `pins`는 코어 사본을 들일 때 사본의 기록(`vendoring.md` · `UPSTREAM.md`)과 **함께** 고친다. 정본은 사본의 기록이다 — 시험 하나가 `release.json`의 커밋이 그 기록의 "원본" 커밋과 같은지 본다(어긋나면 빌드가 막는다).

---

## 2. 런처의 폴더

런처는 zip을 푼 폴더 하나로 온전하다. 쓰는 것은 모두 그 안이다 — 폴더째 옮기면 깐 툴도 함께 가고, 지우면 흔적이 없다(툴 각자의 `%APPDATA%` 설정은 남는다).
예외는 하나다 — 실행 파일의 자리를 적는 PC의 자리 파일(§6.1).

```
KedLauncher\
  KedLauncher.exe
  tools.json                      아는 툴의 목록(런처의 zip에 든다)
  state.json                      툴마다 고른 판(런처가 쓴다)
  cache\<tool>.json               마지막으로 받은 릴리스의 목록 · ETag
  tools\<tool>\<판>\              깐 툴 — zip을 푼 그대로 + release.json
  tools\<tool>\<판>.partial\      까는 중(끝나면 이름을 바꾼다)
  downloads\                      받는 중인 zip(끝나면 지운다)
```

`tools.json`:

```json
{
  "format": "ked-launcher-tools/1",
  "owner": "123456789qwaszx",
  "tools": ["ked-story-director", "ked-story-tools", "ked-motion-tool-characterRig", "ked-presentation-runtime"],
  "roles": { "writer": "ked-story-director", "stager": "ked-story-tools", "rigger": "ked-motion-tool-characterRig", "player": "ked-presentation-runtime" },
  "programs": {
    "player": { "tool": "ked-presentation-runtime", "file": "KedPlayer.exe" },
    "st": { "tool": "ked-story-tools", "file": "st.exe" }
  },
  "guide": "https://github.com/123456789qwaszx/ked-launcher/blob/main/docs/GUIDE.md",
  "guides": {
    "ked-story-director": "https://github.com/123456789qwaszx/ked-story-director/blob/main/docs/writer-guide.md",
    "ked-story-tools": "https://github.com/123456789qwaszx/ked-story-tools/blob/main/docs/USER-GUIDE.md",
    "ked-motion-tool-characterRig": "https://github.com/123456789qwaszx/ked-motion-tool-characterRig/blob/main/docs/guide/README.md"
  }
}
```

카드의 차례는 이 목록의 차례다(작가 → 연출가 → 애니메이터 → 플레이어 — 일이 흐르는 차례).
넷째 `ked-presentation-runtime`은 툴이 아니라 **플레이어**다(런타임을 빌드한 실행 파일 `KedPlayer.exe` — 런타임 `docs/PLAN_player.md`). 릴리스의 약속이 같아 같은 카드로 받는다.

`programs`(런처가 PC에 자리를 적어 주는 실행 파일 — §6.1)와 `roles`(프로젝트의 단추가 여는 툴 — §8.4)는 없어도 된다. 있으면 툴의 이름은 `tools`에 있어야
하고, `programs`의 이름은 자리 파일의 이름이 되므로 글자 · 숫자 · `-` · `_`만, `file`은 깐 폴더 안의 상대 경로여야 한다 — 아니면 `tools.json`을 거절한다.
모르는 `roles`의 낱말은 무시한다.

`guide`(처음 쓰는 사람의 안내 — 머리의 「처음이면 읽기」)와 `guides`(툴마다의 설명서 — 카드의 「쓰는 법」)는 없어도 된다. 있으면 https 주소여야
하고, `guides`의 이름은 `tools`에 있어야 한다 — 아니면 `tools.json`을 거절한다. 설명서는 툴이 아니라 런처가 쥔다 — 릴리스를 새로 내지 않고 바꾼다.

`state.json` — `{ "format": "ked-launcher-state/1", "picked": { "<tool>": "0.1.0" } }`. 없거나 깨졌으면 빈 것으로 본다.

**깔린 것의 진실은 폴더다.** `tools\<tool>\<판>\release.json`이 읽히면 그 판이 깔린 것이다. 따로 적는 목록은 없다.

런처 폴더에 쓸 수 없으면(예: `Program Files`) 켤 때 그 까닭과 "쓸 수 있는 폴더에 풀어 주세요"를 보이고, 받기를 막는다.

---

## 3. 구조

세 툴과 같은 꼴이다.

```
Kl.Core   도메인 — 화면도 Avalonia도 모른다. 바깥(네트워크 · 파일 · 프로세스)은 인터페이스 뒤에 둔다
Kl.App    Avalonia 화면 — 그리기와 입력뿐. 실행 파일의 이름은 KedLauncher
tests\Kl.Core.Tests   xunit
tests\Kl.App.Tests    xunit — 화면은 헤드리스(HeadlessUi.Run · KL_RENDER_DIR로 그림)
```

`Kl.Core`의 부품:

| 부품 | 맡은 일 |
|---|---|
| `ProgramLocations` | PC의 자리 파일을 읽고 적는다(§6.1) |
| `ReleaseManifest` | `release.json`을 읽고 거절한다(§1.2) |
| `ToolVersion` | 판 번호를 읽고 견준다 |
| `IReleaseSource` → `GitHubReleaseSource` · `FolderReleaseSource` | 툴 하나의 릴리스 목록 · zip 받기(§4) |
| `ReleaseCache` | 받은 목록을 `cache\`에 두고 읽는다 |
| `ToolInstaller` | 받기 · 지문 · 풀기 · 이름 바꾸기 · 지우기(§5) |
| `InstalledTools` | `tools\`를 읽어 깔린 판을 말한다 |
| `PinCheck` | 짝의 판정(§7) |
| `ToolRunner` | 실행(§6) |
| `LauncherState` | `state.json` |

솔루션 `KedLauncher.sln` · `Directory.Build.props`(`TreatWarningsAsErrors` · `Nullable` · `ImplicitUsings`) · `Directory.Packages.props`(Avalonia 12.1.1 — 세 툴과 같은 판) · `global.json`(SDK 10.0.100).

---

## 4. 릴리스를 읽는다

### 4.1 GitHub

- 툴마다 한 번: `GET https://api.github.com/repos/<owner>/<tool>/releases?per_page=30` — 머리에 `User-Agent: ked-launcher/<판>` · `Accept: application/vnd.github+json`.
- 초안 · 미리 내는 판은 버린다. 남은 것 가운데 `release.json`이 붙은 것만, 판이 높은 차례로.
- 가장 높은 판의 `release.json`을 받는다(`browser_download_url` — API의 횟수에 들지 않는다). 그것이 깨졌으면 까닭을 남기고 그 아래 판으로 내려간다(다섯 판까지). v1의 화면은 그 밖의 지난 판을 보이지 않는다 — 깔린 판은 폴더의 `release.json`으로 안다.
- 토큰 없이 시간당 60번이다. 받은 `ETag`를 `cache\`에 두고 다음에 `If-None-Match`로 묻는다 — 바뀌지 않았으면(304) 횟수에 들지 않는다.
- 묻는 때: 켤 때 한 번, 「새로 고침」을 누를 때. 저절로 되묻지 않는다.

### 4.2 받아 둔 목록

- 가져온 목록은 `cache\<tool>.json`에 쓴다. 네트워크가 안 되면 그것을 보이고 알림 줄에 "마지막으로 확인한 때 — …"를 적는다.
- 받아 둔 것도 없으면 깔린 판만 보인다. 실행은 늘 된다.

### 4.3 폴더 — 짓는 동안과 시험

환경 변수 `KED_LAUNCHER_SOURCE=<폴더>`가 있으면 GitHub 대신 그 폴더를 읽는다:

```
<폴더>\<tool>\v0.1.0\release.json
<폴더>\<tool>\v0.1.0\<asset>.zip
```

진짜 릴리스가 서기 전에 런처를 짓고, 시험이 네트워크 없이 돈다.

---

## 5. 깐다

「받기」 · 「새 판 받기」는 같은 길이다.

1. zip을 `downloads\<asset>.part`로 받는다 — 진행(받은 바이트 / 전체)을 카드에 보인다. 취소할 수 있다.
2. `sha256`이 있으면 견준다. 다르면 지우고 멈춘다.
3. `tools\<tool>\<판>.partial\`에 푼다. **zip의 항목이 그 폴더 밖을 가리키면 전체를 거절한다**(`..` · 절대 경로).
4. `run`이 가리키는 파일이 풀린 폴더에 있는지 본다. 없으면 거절.
5. 가져온 `release.json`을 그 폴더에 쓴다.
6. `<판>.partial` → `<판>`으로 이름을 바꾼다. 이 한 번이 "깔렸다"다.
7. 받은 zip을 지운다. 그 툴의 고른 판을 새 판으로 바꾼다.

- 켤 때 남아 있는 `*.partial` · `downloads\*.part`는 지운다(끊긴 것이다).
- **옛 판은 그대로 둔다.** 새 판은 새 폴더에 서므로, 옛 판이 도는 중이어도 받을 수 있다.
- 같은 판을 다시 받지 않는다 — 이미 깔려 있으면 단추가 없다.
- 「이 판 지우기」: 고른 판의 폴더를 지운다 — **두 번 눌러야 한다**(처음은 단추가 "한 번 더 눌러 지우기"로 바뀐다). 도는 중이라 지우지 못하면 "툴을 닫고 다시"라고 알린다. 지우면 남은 것 가운데 가장 높은 판이 골라진다.

---

## 6. 실행한다

- 「실행」은 고른 판의 `tools\<tool>\<판>\<run>`을 연다 — 작업 폴더는 그 판의 폴더, 인자는 없다.
- 런처는 툴이 끝나기를 기다리지 않고, 툴의 창을 관리하지 않는다. 같은 툴을 두 번 열 수 있다.
- 고른 판: 처음엔 깔린 것 가운데 가장 높은 판. 카드의 판 차림표에서 깔린 다른 판을 고르면 `state.json`에 남는다.

### 6.1 자리 파일 — 런처가 대신 적는다

툴은 서로를 PC의 자리 파일로 찾는다(런타임 `docs/PLAN_player.md` §5.5 · D13) — `%LOCALAPPDATA%\Ked\programs\<이름>.txt`, 내용은 실행 파일의 절대 경로 한 줄
(UTF-8 · BOM 없음).

| 파일 | 가리키는 것 | 읽는 쪽 |
|---|---|---|
| `player.txt` | `KedPlayer.exe` | Story Tools · Story Director의 「재생」 |
| `st.txt` | `st.exe`(Story Tools의 명령줄 — `St.App.exe` 곁) | Story Director — 저장할 때 합치기를 부른다 |

- 런처는 `tools.json`의 `programs`에 적힌 것만 적는다 — 그 툴의 **고른 판**의 폴더에서 본 `file`.
- **적는 때**: 깔았을 때 · 판을 골랐을 때 · 판을 지웠을 때(그 툴의 것을 덮어쓴다). 그리고 켤 때 — **자리 파일이 없거나 죽은 자리를 가리키는 것만** 메운다.
- 플레이어와 Story Tools도 켜질 때마다 제 자리를 적는다 — **마지막에 적은 쪽이 이긴다.** 그래서 런처는 켤 때 살아 있는 자리를 덮지 않는다
  (소스에서 지은 것을 쓰는 사람의 자리를 켤 때마다 되돌리지 않는다).
- 한 번에 바꿔 쓴다(`<이름>.txt.tmp`에 쓰고 이름 바꾸기).
- 고른 판에 그 파일이 없으면(예: `st.exe`가 들기 전의 Story Tools) 적지 않고 카드가 알린다. 적지 못해도 카드가 알린다 — 툴의 실행은 막지 않는다.
- 남은 판이 없으면 자리 파일은 그대로 둔다 — 가리키는 실행 파일이 없으니 읽는 쪽이 "찾지 못했다"로 본다.
- **런처가 런처 폴더 밖에 쓰는 것은 이 폴더뿐이다.** 툴의 설정(`%APPDATA%`)은 지금처럼 읽지도 고치지도 않는다.

---

## 7. 짝

- 본다: 툴마다 **고른 판**의 `pins`.
- 같은 `repo` + `part`를 든 툴이 둘 이상이고 `commit`이 다르면(짧은 쪽의 길이로 앞머리를 견준다) — 그 툴들의 카드에 경고: "story-tools는 `7847bf63`, Character Rig는 `8c89b42c`에 맞춰져 있다".
- `part`가 다르면 견주지 않는다(director의 진행 코어 ↔ 나머지의 연출 코어).
- 깔리지 않은 툴은 견주지 않는다. `pins`가 없는 툴도.
- 실행은 막지 않는다.
- 카드에는 늘 그 툴의 짝을 한 줄로 보인다 — `런타임 연출 코어 7847bf63`.

---

## 8. 화면

창 하나. 위에서 아래로: 머리(이름 · 런처의 판 · 「처음이면 읽기 ↗」 · 「새로 고침」) → 툴 카드(`tools.json`의 차례) → 알림 줄.
「처음이면 읽기 ↗」는 `tools.json`의 `guide`를 브라우저로 연다(없으면 서지 않는다).

### 8.1 카드

```
┌────────────────────────────────────────────────────────────┐
│ Character Rig                                   [ 실행 ]   │
│ 캐릭터 모션과 이모지를 짓는다 — 애니메이터의 툴            │
│ 깔린 판 0.1.0 ▾   ·   새 판 0.2.0  [ 새 판 받기 ]          │
│ 런타임 연출 코어 7847bf63          릴리스 노트 ↗           │
└────────────────────────────────────────────────────────────┘
```

| 상태 | 보이는 것 | 단추 |
|---|---|---|
| 깔리지 않음 · 받을 판 있음 | "받을 판 0.1.0" | 「받기」 |
| 깔리지 않음 · 확인하지 못함 | "받을 판을 모른다 — 아직 확인하지 못했다"(처음 켰거나 닿지 못했다 — 까닭은 알림으로) | — |
| 깔리지 않음 · 확인했고 판이 없다 | "아직 낸 판이 없다" | — |
| 깔리지 않음 · 이 PC용이 없다 | "이 PC용이 없다" | — |
| 깔림 · 최신 | "깔린 판 0.1.0" | 「실행」 |
| 깔림 · 새 판 있음 | "깔린 판 0.1.0 · 새 판 0.2.0" | 「실행」 · 「새 판 받기」 |
| 받는 중 | 진행 막대 · 받은 크기 | 「취소」(깔려 있으면 「실행」도 그대로) |
| 목록을 못 읽음 | 깔린 판 + "새 판을 확인하지 못했다" | 깔려 있으면 「실행」 |

- 판을 고르는 칸(▾)은 깔린 판이 둘 이상일 때만 선다. 「이 판 지우기」는 깔려 있으면 늘 있다(작은 단추 — 고른 판을 지운다).
- 「쓰는 법 ↗」는 `tools.json`의 `guides`에 적힌 그 툴의 설명서를 연다 — 깔기 전에도 선다(적어 둔 툴에만).
- 「릴리스 노트 ↗」는 그 릴리스의 GitHub 쪽을 브라우저로 연다.
- 짝이 어긋난 카드는 짝의 줄이 경고색이고 까닭이 붙는다(§7).
- 이름 · 한 줄은 `release.json`에서 온다. 아직 아무 릴리스도 읽지 못한 툴은 저장소 이름으로 보인다.

### 8.2 알림 줄

한 줄 — 마지막 일의 결과나 잘못(§9). 런처 자신의 새 판이 있으면 여기에 "런처 새 판 0.2.0 ↗"(누르면 릴리스 쪽).

### 8.3 그 밖

- 글은 한국어. 영어 화면은 v1에 없다.
- 창을 닫으면 끝난다(트레이에 남지 않는다). 받는 중에 닫으면 받던 것은 버린다.
- 바탕은 Fluent의 어두운 테마 그대로(`PLAN.md` Q9).

---

## 9. 잘못될 때 — 조용히 넘기지 않는다

| 일 | 런처가 하는 것 |
|---|---|
| 네트워크가 안 된다 | 받아 둔 목록을 보이고 알림 줄에 적는다. 실행은 된다 |
| GitHub이 횟수를 막았다(403 · 429) | "잠시 뒤 다시 — ○시 ○분부터"(머리의 `X-RateLimit-Reset`) |
| `release.json`이 깨졌다 · 거절됐다 | 그 릴리스를 건너뛰고(그 앞 판이 최신이 된다) 알림 줄에 툴 · 판 · 까닭 |
| `format`이 런처보다 새것 | 그 툴의 카드에 "이 판을 읽으려면 런처를 새 판으로" |
| 받다가 끊겼다 · 취소 | `.part`를 지운다. 깔린 것은 그대로다 |
| 지문이 다르다 | zip을 지우고 "받은 파일이 릴리스의 것과 다르다" |
| zip이 폴더 밖을 가리킨다 · `run`이 없다 | `.partial`을 지우고 거절 |
| 디스크가 찼다 · 쓸 수 없다 | `.partial`을 지우고 까닭을 적는다 |
| 실행 파일이 사라졌다(사람이 지움) | "이 판이 망가졌다 — 판을 지우고 다시 받는다"고 알린다(지우는 것은 사람이 누른다) |

어느 것도 런처를 죽이지 않는다 — 한 툴의 잘못이 다른 카드를 막지 않는다.

---

## 10. 시험

네트워크와 진짜 `tools\`를 쓰는 시험은 없다 — 원천은 `FolderReleaseSource`와 지어낸 릴리스, 깔기는 임시 폴더.

| 단계 | 시험이 보는 것 |
|---|---|
| L1 | `release.json` — 바른 것 · 꼭 있어야 할 칸이 빠진 것 · `tool` · `version`이 어긋난 것 · 폴더 밖의 `run` · 새 `format` · 모르는 칸. 판 번호의 차례(0.9.0 < 0.10.0). 짝 — 같음 · 다름 · 부품이 다름 · 길이가 다른 커밋 · 깔리지 않은 툴 |
| L2 | 목록 — 초안 · 미리 내는 판 · `release.json` 없는 것을 버린다 · 깨진 것을 건너뛰고 까닭을 남긴다. 받아 둔 목록으로 돌아간다. GitHub의 답(JSON 본보기)을 읽는다 · 304 · 403 |
| L3 | 깔기 — 끝까지 · 지문이 다름 · 폴더 밖을 가리키는 zip · `run`이 없음 · 중간에 취소 · 남은 `.partial` 치우기 · 옛 판이 남는다 · 지우기와 고른 판 |
| L4 | 화면 — 상태 여섯의 카드(그림 `card-*`) · 짝의 경고 · 받는 중의 진행 · 알림 줄 |

L5는 사람이 한다 — 진짜 characterRig v0.1.0을 받아 실행하고, 서명하지 않은 exe가 런처로 받았을 때도 SmartScreen에 걸리는지 본다(걸리면 받기 뒤의 안내를 더한다).

---

## 11. 런처 자신의 릴리스

- 같은 약속을 지킨다 — `release.json`(`tool`: `ked-launcher` · `run`: `KedLauncher.exe` · `pins` 없음)을 붙인다. 자기 갱신은 v1에 없지만, 런처는 자기 저장소의 최신 판을 읽어 알림 줄에 보인다(§8.2).
- `release.yml` — `v*` 태그 → 빌드 · 시험 → `win-x64` self-contained 단일 exe → `tools.json`과 함께 zip → `release.json` · 릴리스 노트(`docs/releases/<태그>.md`).
- zip의 이름 `ked-launcher-v<판>-win-x64.zip`.
- `main`은 릴리스한 판, 일은 `dev`에서.
