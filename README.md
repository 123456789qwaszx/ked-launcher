# ked-launcher

ked의 툴 셋과 플레이어를 한 창에서 **받고 · 갈고 · 실행**하고, **만들고 있는 프로젝트의 이야기를 보이고 트는** 런처다(.NET 10 + Avalonia 12, Windows).

| 툴 | 저장소 | 누가 쓰나 |
|---|---|---|
| Story Director | [ked-story-director](https://github.com/123456789qwaszx/ked-story-director) | 작가 — 대사 · 분기 · 진행 |
| Story Tools | [ked-story-tools](https://github.com/123456789qwaszx/ked-story-tools) | 연출가 — 줄마다의 연출 |
| Character Rig | [ked-motion-tool-characterRig](https://github.com/123456789qwaszx/ked-motion-tool-characterRig) | 애니메이터 — 몸짓 · 이모지 |
| Player | [ked-presentation-runtime](https://github.com/123456789qwaszx/ked-presentation-runtime) | 모두 — 만든 것을 유니티 없이 본다(`KedPlayer.exe`) |
| Story Assets | [ked-story-assets](https://github.com/123456789qwaszx/ked-story-assets) | 모두 — 인물 · 그림 · 소리를 보고 점검한다(프로젝트 편집 화면의 「에셋 관리」) |

런처는 빌드하지 않는다. 툴 저장소의 CI/CD가 GitHub 릴리스에 올린 zip과 `release.json`을 받아 쓴다.
세 툴은 런타임([ked-presentation-runtime](https://github.com/123456789qwaszx/ked-presentation-runtime)) 코어의 사본을 들고 있어서, 서로 다른 판에 맞춰진 툴이 있으면 「도구」 화면에 알린다.

## 시작하기

1. [Releases](https://github.com/123456789qwaszx/ked-launcher/releases)에서 zip을 받아 쓸 수 있는 폴더에 푼다(`Program Files`는 아니다).
2. `KedLauncher.exe`를 연다.
3. 왼쪽 「도구」에서 Player와 필요한 편집기를 설치한다.
4. 「프로젝트」에서 「견본 열기」 → 프로젝트 편집 화면의 「미리보기」. 새 작품은 「새 프로젝트」 → 「첫 이야기 만들기」 → 이름 확인 → 「만들고 편집하기」. Story Director가 없으면 「설치 후 열기」를 누른다. 기존 작품은 「폴더 추가」로 연다.

프로젝트가 없어도 **마켓 → 마켓 등록**에서 PNG 그림, WAV 소리, Story Director 원고(`.vnproject.json`)를 등록할 수 있다. 개인용 파일은 **보관함 → 파일 가져오기**로 저장한다. Player 0.6.0을 설치했다면 **마켓 → 견본 추가**로 「모래 시장」의 원고와 에셋을 체험할 수 있다.

**마켓**에서 이 PC에 등록된 자료를 **보관함**에 담고 **새 작품 만들기**에서 원고와 에셋을 선택한다. **프로젝트 편집**에서 Player를 고른 뒤 **작품 내보내기**로 감상용 Windows ZIP을 만든다. 런처를 설치할 때 `export/KedStart.exe`도 함께 푼다.

[제작 과정](docs/PLATFORM.md) · [Player 템플릿](docs/PLAYER-TEMPLATE.md) · [배포용 ZIP 만들기](docs/DISTRIBUTION.md)

켜면 마지막 프로젝트 편집 화면과 선택한 이야기가 다시 보인다. 목록에서 다른 이야기를 재생해도 작업 대상은 그대로다.
설치된 도구는 런처 폴더의 `tools`에 저장된다. 「사용 버전」에서 이전 버전으로 전환할 수 있다. 불필요한 버전은 더보기 메뉴의 「이 버전 삭제…」로 삭제한다.
프로젝트 편집 화면의 **캐릭터·배경 설정**에서 화자별 인물과 장면별 배경·음악을 고른다. 보관함에서 에셋을 꺼내고 Story Tools로 연출 초안을 합성할 수 있다.

프로젝트는 뿌리에 `ked-project.json`이 있는 폴더다.

**처음이면 [`docs/GUIDE.md`](docs/GUIDE.md)** — 런처에서 무엇을 누르고, 무엇이 어디에 생기고, 어떻게 보는가.

## 짓기

```bash
dotnet build KedLauncher.sln -c Release
dotnet test KedLauncher.sln -c Release --no-build
```

진짜 릴리스 없이 돌려 보려면 폴더를 릴리스의 자리로 준다 — `KED_LAUNCHER_SOURCE=<폴더>`(`<폴더>/<tool>/v0.1.0/release.json`과 zip. `docs/SPEC.md` §4.3).

## 문서

- [`docs/GUIDE.md`](docs/GUIDE.md) — 처음 쓰는 사람의 안내(런처 · 프로젝트 · 플레이어)
- [`docs/PLAN.md`](docs/PLAN.md) — 무엇을 왜 · 정한 것 · 단계와 지금
- [`docs/SPEC.md`](docs/SPEC.md) — 릴리스의 약속(`release.json`) · 런처의 폴더 · 동작 · 화면 · 시험
