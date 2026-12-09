# ked-launcher

ked의 툴 셋을 한 창에서 **받고 · 갈고 · 실행**하는 런처다(.NET 10 + Avalonia 12, Windows).

| 카드 | 툴 | 누가 쓰나 |
|---|---|---|
| Story Director | [ked-story-director](https://github.com/123456789qwaszx/ked-story-director) | 작가 — 대사 · 분기 · 진행 |
| Story Tools | [ked-story-tools](https://github.com/123456789qwaszx/ked-story-tools) | 연출가 — 줄마다의 연출 |
| Character Rig | [ked-motion-tool-characterRig](https://github.com/123456789qwaszx/ked-motion-tool-characterRig) | 애니메이터 — 몸짓 · 이모지 |

런처는 빌드하지 않는다. 툴 저장소의 CI/CD가 GitHub 릴리스에 올린 zip과 `release.json`을 받아 쓴다.
세 툴은 런타임([ked-presentation-runtime](https://github.com/123456789qwaszx/ked-presentation-runtime)) 코어의 사본을 들고 있어서, 서로 다른 판에 맞춰진 툴이 있으면 카드에 알린다.

## 쓰기

1. [Releases](https://github.com/123456789qwaszx/ked-launcher/releases)에서 zip을 받아 쓸 수 있는 폴더에 푼다(`Program Files`는 아니다).
2. `KedLauncher.exe`를 연다.
3. 카드의 「받기」 → 「실행」.

받은 툴은 런처 폴더의 `tools\`에 깔린다. 새 판을 받아도 옛 판은 남는다 — 카드에서 판을 골라 열고, 필요 없으면 「이 판 지우기」.

**처음이면 [`docs/GUIDE.md`](docs/GUIDE.md)** — 툴들이 어떻게 이어지고, 무엇이 어디에 생기고, 유니티에 어떻게 들어가는가.

## 짓기

```bash
dotnet build KedLauncher.sln -c Release
dotnet test KedLauncher.sln -c Release --no-build
```

진짜 릴리스 없이 돌려 보려면 폴더를 릴리스의 자리로 준다 — `KED_LAUNCHER_SOURCE=<폴더>`(`<폴더>/<tool>/v0.1.0/release.json`과 zip. `docs/SPEC.md` §4.3).

## 문서

- [`docs/GUIDE.md`](docs/GUIDE.md) — 처음 쓰는 사람의 안내(툴 셋과 유니티)
- [`docs/PLAN.md`](docs/PLAN.md) — 무엇을 왜 · 정한 것 · 단계와 지금
- [`docs/SPEC.md`](docs/SPEC.md) — 릴리스의 약속(`release.json`) · 런처의 폴더 · 동작 · 화면 · 시험
