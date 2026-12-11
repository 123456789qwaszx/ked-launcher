# ked-launcher

ked의 툴 셋(ked-story-director · ked-story-tools · ked-motion-tool-characterRig · ked-story-assets)과 플레이어(ked-presentation-runtime의 `KedPlayer.exe`)를 받고 · 갈고 · 실행하고, 프로젝트 폴더의 이야기를 보이고 트는 런처(.NET 10 + Avalonia 12, Windows). 빌드하지 않는다 — 저장소의 릴리스에 붙은 zip과 `release.json`을 받아 쓴다.

- **먼저 읽을 것**: `docs/PLAN.md`(무엇을 왜 · 정한 것 · 단계와 지금 — 머리의 상태 줄 · v1은 §6.4 · v2는 §7 · v3(화면 셋 — 런처 v0.3.0)은 §8) → `docs/SPEC.md`(릴리스의 약속 · 폴더 · 동작 · 화면 · 시험). 단계가 끝날 때마다 계획서에 결정과 상태를 적는다. 동작을 바꾸면 명세를 같이 고친다.
- 일은 `dev`에서 한다. `main`은 릴리스한 판이다 — 릴리스할 때 `dev`로 fast-forward하고 태그(`v*`)를 단다.
- 릴리스의 약속(`release.json` — `ked-release/1`, `docs/SPEC.md` §1)은 **툴 저장소 셋과 함께 지키는 것**이다. 칸을 더하는 것은 괜찮다(옛 런처는 모르는 칸을 무시한다). 뜻을 바꾸려면 `format`의 수를 올리고 툴 저장소의 워크플로를 함께 고친다.

## 구조

`Kl.Core`(도메인 — 화면도 Avalonia도 모른다. 패키지를 쓰지 않는다) → `Kl.App`(Avalonia 화면 — 실행 파일은 `KedLauncher`).
화면이 부르는 것은 `LauncherSession` 하나다. 바깥은 인터페이스 뒤에 있다 — 릴리스의 자리 `IReleaseSource`(`GitHubReleaseSource` · `FolderReleaseSource`), 프로세스 `IProcessStarter`.
창은 코드로 짓는다(XAML은 `App.axaml`뿐) — `MainWindow.cs`(셸 — 왼쪽 길잡이 · 본문 · 알림 줄) · 화면마다 `MainWindow.Projects.cs`(프로젝트 목록) · `MainWindow.Workbench.cs`(작업대 — 프로젝트 하나) · `MainWindow.Tools.cs`(툴 — 깔기 · 판) · `MainWindow.Actions.cs`(툴 화면을 누른 뒤의 일). 빛깔과 모양은 `Look.cs`, 시험의 손잡이는 `CardView.cs`.
프로젝트(`docs/SPEC.md` §8.4 · §8.5): `KedProject`(폴더 읽기 · 틀 · 견본 복사 — 견본의 자리는 런처 폴더의 `samples\`, 차례는 `LauncherSession.OpenSample` · `RenewSample`) · `PlayerLink`(「재생」의 차례 — **ked-story-tools · ked-story-director에도 같은 차례가 따로 있다. 플레이어의 약속(런타임 `docs/PLAN_player.md` §5)이 바뀌면 셋을 함께 고친다**) · `PlayerMatch`. 런처는 프로젝트를 읽기만 한다 — 이야기 · 원고의 꼴은 툴의 것이다.
테스트: `tests/Kl.Core.Tests`(xunit) · `tests/Kl.App.Tests`(xunit — 화면은 `HeadlessUi.Run`).

## 명령

```bash
dotnet build KedLauncher.sln -c Release
```

```bash
dotnet test KedLauncher.sln -c Release --no-build
```

화면을 그림으로 뽑는다(헤드리스가 Skia로 실제 렌더 — 고친 화면은 눈으로 확인한다). `KL_RENDER_DIR`이 있을 때만 켜진다:

```bash
KL_RENDER_DIR=<폴더> dotnet test tests/Kl.App.Tests -c Release
```

진짜 릴리스 없이 돌려 본다 — 폴더를 릴리스의 자리로(`docs/SPEC.md` §4.3):

```bash
KED_LAUNCHER_SOURCE=<폴더> dotnet run --project src/Kl.App
```

## 관습

- 코드 주석 · 문서 · 커밋 메시지는 **한국어**(문서 · 커밋은 한다체), 대화는 합니다체. 커밋은 "무엇을 왜" 한 줄 + 본문.
- 소유자가 정하고 Claude가 분석 · 구현한다 — 제안과 결정을 구분해 적는다(`docs/PLAN.md` §2 · §3).
- **한 번에 하나.** 단계마다 전체 테스트가 통과한 채로 커밋한다. `TreatWarningsAsErrors`.
 프로젝트도 지어낸 폴더(`FakeProject`)이고, 플레이어가 켜져 있음은 시험이 잠금 파일을 쥐어 만든다.
- **던지지 않고 결과로 답한다** — 목록 · 받기 · 깔기 · 지우기 · 실행은 상태나 까닭을 돌려주고, 화면은 그것을 알림 줄에 적는다. 한 툴의 잘못이 다른 카드를 막지 않는다. 잘못을 조용히 넘기지 않는다(`docs/SPEC.md` §9).
- **런처가 쓰는 것은 런처 폴더 안뿐이다**(`tools\` · `cache\` · `downloads\` · `samples\` · `state.json`). 툴의 설정(`%APPDATA%`)을 읽거나 고치지 않는다. 깔린 것의 진실은 폴더다 — 따로 적는 목록을 두지 않는다.
  예외는 PC의 자리 파일 둘뿐이다(`%LOCALAPPDATA%\Ked\programs\player.txt` · `st.txt` — `docs/SPEC.md` §6.1). **시험은 이 PC의 진짜 자리를 고치지 않는다** — `LauncherSession`에 `ProgramLocations`를 주지 않으면 적지 않고, 시험은 임시 폴더의 것을 준다.
- **받은 것을 믿지 않는다** — `release.json`은 붙어 있던 자리(저장소 · 태그)와 맞아야 하고, zip의 항목과 여는 파일은 푼 폴더 밖을 가리킬 수 없다.
- 화면의 기능에는 테스트 손잡이(`CardView` · `internal`)와 헤드리스 테스트를 붙인다. 카드가 보일 것을 정하는 일은 `Kl.Core`의 `ToolCard`에 둔다 — 화면 없이 시험한다.
- 안 쓰는 기능은 흔적 없이 지운다 — 코드 · 주석 · 문서 · 테스트까지.
- PR은 요청받았을 때만 만든다.
