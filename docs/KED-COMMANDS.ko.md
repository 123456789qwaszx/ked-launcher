# KED 연출 명령 전수 조사와 객체 문법 대응표

## 조사 범위

2026-12-30 기준 `ked-story-tools`의 `StageCommandSpecTable.Commands.cs`와 `ked-presentation-runtime`의 `CommandBridge.Table.cs`, `YarnCommandTextExtractor.ImmediateCommands`를 이름별로 맞춰 봤다. 비트에 속한 85개와 즉시 실행하는 대사창 명령 2개를 합쳐 **87개**다. 두 목록에 불일치는 없다. 객체 속성 창과 무대 미리보기는 이 중 일부만 지원한다.

기존 이름 기준으로 8개 유지, 65개 변경, 10개 통합, 4개 폐기다. 폐기는 새로 입력할 이름에서 제외한다는 뜻이다. 기존 대본의 동작과 기본 시간은 변환할 때 보존한다. 역할이 다른 연출을 삭제하지 않는다.

`s1`, `bg_main`, `stage01`은 예시 대상이다. 대상이 왼쪽으로 이동하면 그 뒤에 남은 인자를 원래 순서대로 쓴다. `camera`, `screen`, `stage`는 공통 제어 이름이다. `stage.dim`의 선택적 무대 인자는 원래처럼 끝에 쓴다.

## 진행 시간

| 기존 명령 | B안에서 입력할 형태 | 방침 | 역할 |
|---|---|---|---|
| `pause` | `pause` | 유지 | 같은 앵커의 뒤 커맨드를 늦춘다 |

## 슬롯·배역·초상·대사창

| 기존 명령 | B안에서 입력할 형태 | 방침 | 역할 |
|---|---|---|---|
| `actor` | `actor` | 유지 | 슬롯에 별칭을 붙인다 · 별칭, 실제 슬롯 순서 |
| `slot` | `s1.slot` | 변경 | 슬롯을 무대에 세운다(처음 깊이 생략 시 14) |
| `cast` | `s1.cast` | 변경 | 배역과 포즈·표정을 지정하고 기본 위치·누적 이동·초상 연기 변환을 초기화한다 |
| `bg_spawn` | `bg_main.spawn` | 변경 | 배경 슬롯을 세운다(처음 깊이 생략 시 0, fade 100%로 들인다) |
| `portrait` | `portrait.open` | 변경 | 대사창 초상의 인물을 세운다 |
| `portrait_close` | `portrait.close` | 변경 | 대사창 초상을 내린다 |
| `surface_layout` | `!surface.layout` | 변경 | 대사창의 배치를 바꾼다 |
| `surface_reset` | `!surface.reset` | 변경 | 대사창의 배치를 되돌린다 |

## 인물·표정·연기

| 기존 명령 | B안에서 입력할 형태 | 방침 | 역할 |
|---|---|---|---|
| `pose` | `s1.pose` | 변경 | 포즈를 바꾼다 |
| `face` | `s1.face` | 변경 | 표정을 바로 바꾼다 |
| `face_swap` | `s1.face_swap` | 변경 | 표정을 페이드로 바꾼다 |
| `motion` | `s1.motion` | 변경 | 모션 클립을 튼다(길이는 클립의 길이 × 길이 배율) |
| `emoji` | `s1.emoji` | 변경 | 이모지를 세운다 |
| `emoji_off` | `s1.emoji_off` | 변경 | 이모지를 내린다 |
| `char_move_to` | `s1.offset` | 변경 | 초상 연기 위치에 더한다(누적 · 음수는 0으로 처리) |
| `char_scale_to` | `s1.scale` | 통합 | 초상의 배율을 놓는다(연기 축) |
| `char_rotate_to` | `s1.rotate` | 변경 | 초상을 기울인다(연기 축) |

## 위치·크기·가시성·효과

| 기존 명령 | B안에서 입력할 형태 | 방침 | 역할 |
|---|---|---|---|
| `place` | `s1.place` | 변경 | 슬롯의 본래 자리를 놓는다(절대값) |
| `left` | `s1.left` | 변경 | 슬롯을 왼쪽으로 민다(상대값 — 쌓인다) |
| `right` | `s1.right` | 변경 | 슬롯을 오른쪽으로 민다(상대값 — 쌓인다) |
| `up` | `s1.up` | 변경 | 슬롯을 위로 민다(상대값 — 쌓인다) |
| `down` | `s1.down` | 변경 | 슬롯을 아래로 민다(상대값 — 쌓인다) |
| `move_reset` | `s1.move_reset` | 변경 | 쌓인 움직임(left · right · up · down)을 걷는다 — 본래 자리는 그대로 |
| `rotate_by` | `s1.rotate_by` | 변경 | 슬롯을 지금 각도에서 기울인다(상대값) |
| `rotate_reset` | `s1.rotate_reset` | 변경 | 슬롯의 기울기를 0으로 |
| `fade_in` | `s1.fade 100%` | 폐기 | 나타난다 · 생략 시 18fr |
| `fade_out` | `s1.fade 0%` | 폐기 | 사라진다 · 생략 시 18fr |
| `fade` | `s1.fade` | 통합 | 인물·배경의 목표 불투명도를 0%부터 100%까지 지정한다 |
| `focus_move` | `s1.focus_move` | 변경 | 본래 배치 위에 구도 보정 위치를 지정한다(절대값 · 0 0으로 복귀) |
| `focus_rotate` | `s1.focus_rotate` | 변경 | 발밑 기준 구도 보정 각도를 지정한다(절대값 · 0으로 복귀) |
| `focus_scale` | `s1.focus_scale` | 변경 | 발밑 기준 구도 보정 배율을 지정한다(절대값 · 1로 복귀) |
| `focus_reset` | `s1.focus_reset` | 변경 | 포커스의 자리 · 기울기 · 배율을 함께 걷는다 |
| `depth` | `s1.depth` | 변경 | 그 사람의 깊이 — 크기 · Y · 앞뒤 차례가 따라온다 |
| `mirror` | `s1.mirror` | 변경 | 보는 방향을 뒤집는다 |
| `char_visual` | `s1.visual` | 통합 | 캐릭터 비주얼 프리셋을 건다 |
| `char_visual_focus` | `s1.visual focus` | 통합 | 말하는 사람을 밝게 · 생략 시 13fr |
| `char_visual_defocus` | `s1.visual defocus` | 통합 | 듣는 사람을 물린다 · 생략 시 21fr |
| `char_visual_dim` | `s1.visual dim` | 통합 | 어둡게 |
| `char_visual_silhouette` | `s1.visual silhouette` | 통합 | 실루엣으로 |
| `char_visual_inner_rim` | `s1.visual inner_rim` | 통합 | 안쪽 테두리 빛 |
| `char_visual_outer_rim` | `s1.visual outer_rim` | 통합 | 바깥 테두리 빛 |
| `char_visual_clear` | `s1.visual_clear` | 변경 | 캐릭터 비주얼을 걷는다 |

## 카메라

| 기존 명령 | B안에서 입력할 형태 | 방침 | 역할 |
|---|---|---|---|
| `shot_zoom` | `camera.zoom` | 변경 | 렌즈의 줌 |
| `shot_pan` | `camera.pan` | 변경 | 렌즈의 팬 |
| `shot_focus` | `camera.focus` | 변경 | 렌즈의 초점(무대 좌표) |
| `shot_track` | `camera.track` | 변경 | 카메라 몸의 트랙 |
| `shot_dolly` | `camera.dolly` | 변경 | 카메라 몸의 달리 |
| `shot_roll` | `camera.roll` | 변경 | 카메라 헤드의 롤 |
| `shot_reset` | `camera.reset` | 변경 | 렌즈(줌 · 팬 · 초점)를 되돌린다 |
| `shot_reset_all` | `camera.reset_all` | 변경 | 카메라를 통째로 되돌린다 |
| `shot_shake` | `camera.shake` | 변경 | 화면 흔들림 클립을 튼다(길이는 클립이 안다) |

## 배경·무대·덮는 화면·화면 효과

| 기존 명령 | B안에서 입력할 형태 | 방침 | 역할 |
|---|---|---|---|
| `bg_sprite` | `bg_main.sprite` | 변경 | 배경 그림을 바꾼다 |
| `bg_fade_in` | `bg_main.fade 100%` | 폐기 | 배경이 나타난다 · 생략 시 13fr |
| `bg_fade_out` | `bg_main.fade 0%` | 폐기 | 배경이 사라진다 · 생략 시 13fr |
| `bg_move` | `bg_main.move` | 변경 | 배경을 지금 자리에서 옮긴다 |
| `bg_scale` | `bg_main.scale` | 통합 | 배경의 배율을 놓는다 |
| `stage_mask` | `stage.mask` | 변경 | 무대의 마스크를 움직인다 |
| `stage_mask_reset` | `stage.mask_reset` | 변경 | 모든 무대의 마스크를 걷는다 |
| `insert_open` | `stage01.insert_open` | 변경 | 덮는 화면을 마스크 전환으로 연다(판 없이) |
| `insert_close` | `stage01.insert_close` | 변경 | 덮는 화면을 마스크 전환으로 닫는다(안의 슬롯이 함께 사라진다) |
| `stage_dim` | `stage.dim` | 변경 | 그 무대에 선 것을 모두 어둡게 한다 |
| `stage_dim_reset` | `stage.dim_reset` | 변경 | 어둡게 한 것을 모두 걷는다(무대 · 슬롯) |
| `dim` | `s1.dim` | 변경 | 그 슬롯을 어둡게 한다(검정을 곱한다) — 배경만 어둡게는 배경 슬롯에 |
| `cutin_open` | `stage01.cutin_open` | 변경 | 덮는 화면을 판 모양으로 연다(슬롯은 이 줄 앞에서 세운다) |
| `cutin_close` | `stage01.cutin_close` | 변경 | 컷인을 닫는다(판과 안의 슬롯이 함께 사라진다) |
| `cutin_panel` | `stage01.cutin_panel` | 변경 | 열린 컷인의 판 그림만 바꾼다(창 · 자리 · 배율은 그대로) |
| `bigcard_open` | `stage01.bigcard_open` | 변경 | 덮는 화면을 큰 카드로 연다(슬롯은 이 줄 앞에서 세운다) |
| `bigcard_close` | `stage01.bigcard_close` | 변경 | 큰 카드를 닫는다(흐려진다 — 안의 슬롯이 함께 사라진다) |
| `popup` | `stage01.popup` | 변경 | 화면 위에 그림을 띄운다(뒤가 어두워진다) |
| `popup_close` | `stage01.popup_close` | 변경 | 그림 팝업을 닫는다 |
| `screen_cover` | `screen.cover` | 변경 | 화면을 덮는다(다 덮일 때까지 뒤 커맨드를 붙잡는다) |
| `screen_cover_clear` | `screen.cover_clear` | 변경 | 덮개를 걷는다 |
| `screen_bars` | `screen.bars` | 변경 | 화면 위아래에 검은 띠를 세운다 |
| `screen_bars_clear` | `screen.bars_clear` | 변경 | 띠를 걷는다 |
| `screen_flash` | `screen.flash` | 변경 | 화면 섬광 |
| `screen_flash_clear` | `screen.flash_clear` | 변경 | 섬광을 걷는다 |
| `screen_vignette` | `screen.vignette` | 변경 | 화면 비네트 |
| `screen_vignette_clear` | `screen.vignette_clear` | 변경 | 비네트를 걷는다 |
| `screen_noise` | `screen.noise` | 변경 | 화면 노이즈 |
| `screen_noise_clear` | `screen.noise_clear` | 변경 | 노이즈를 걷는다 |

## 소리

| 기존 명령 | B안에서 입력할 형태 | 방침 | 역할 |
|---|---|---|---|
| `bgm` | `bgm` | 유지 | BGM을 튼다 |
| `stop_bgm` | `stop_bgm` | 유지 | BGM을 멈춘다 |
| `sfx` | `sfx` | 유지 | 효과음을 튼다 |
| `stop_all_sfx` | `stop_all_sfx` | 유지 | 효과음을 모두 멈춘다 |
| `voice` | `voice` | 유지 | 보이스를 튼다 |
| `stop_voice` | `stop_voice` | 유지 | 보이스를 멈춘다 |

## 명령표 밖의 시간·구조 문법

| 기존 표기 | B안 | 동작 |
|---|---|---|
| `<<at 이름 명령 …>>` | `@이름` 아래에 들여쓴 명령 또는 `@이름 명령 …` | 같은 비트 안에서 원문 순서를 유지한다. |
| `<<gap 이름 길이>>` | 해당 비트의 `gap 길이` | 다음 비트에 대한 최소 간격이다. `pause`와 구분한다. |
| `[beat=in/]` | 맨 앞의 기본 비트는 `@in`으로 추론 | 문장 중간의 in, 여러 앞 비트와 무언 대사는 위치와 순서를 보존한다. |
| `[beat=a/]` | `[@a]` | 글자와 연출 시점을 연결한다. `start`와 `end`는 예약된 시점이다. |
| `<<detour …>>`, `<<if …>>`, `<<endif>>` | `!detour …`, `!if …`, `!endif` | Director가 관리하는 에피소드 호출과 조건 경계다. |
| `title:`, `---`, `===`, 태그, 주석 | 유지 | 노드 구분, 대사 ID, 카드 출처와 표시 설정을 보존한다. |

일반 Yarn의 `jump`, `else`, `elseif`, `return`, `stop`, `once`, `endonce`, `set`, `declare`, `call`, `wait`, `enum`은 현재 공개 연출 명령에 포함되지 않는다. 이미 제거된 `slide_in`, `slide_out`, `move_by`, `bg_size` 등도 새 별칭으로 복원하지 않는다.

## 설계 판단

- `place`는 슬롯 절대 위치, 방향 명령은 슬롯 누적 이동, `offset`은 초상 연기 축, 배경의 `move`는 배경 상대 이동이다. 같은 숫자를 써도 적용되는 축이 달라 구분한다.
- `rotate`는 초상을 기울이고 `rotate_by`는 슬롯 각도에 더한다. 발밑 기준 보정은 `focus_rotate`로 남긴다. `camera.reset`은 렌즈, `camera.reset_all`은 카메라 전체다.
- 배역 재지정은 변환을 초기화할 수 있다. `slot`과 `cast`의 자동 합치기, 비트별 강제 재정렬, 중복 명령 삭제는 하지 않는다.
- 프리셋 여섯 종류는 `visual 효과명`으로 묶고, 효과 해제는 강도 인자가 없는 `visual_clear`로 구분한다. `dim`과 `visual dim`은 처리하는 효과가 다르다.
- 화면 덮개처럼 대기를 포함하는 명령, 클립 길이가 정해진 모션, 대사창에 즉시 적용되는 설정은 기존 실행 규칙을 유지한다.
