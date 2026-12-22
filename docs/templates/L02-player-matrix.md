# L02 · 실제 공급 상태

두 템플릿과 공통 Presentation은 feat/t04-02b-4d-save-controls의 별도 조사 사본이다. 원격 dev는 각각 559825d, cecc9ce, 053aab9다. 같은 부모의 UIPresentationFlow는 feat/t04-02b-1-novel-ui 273aa92, ked-progression-runtime은 dev 6157c86, ked-command-executor는 dev 6093130이다. 조사 사본에서 KED-T02-Template-Contract.md, 동시 작업 지시서, ked-template/1 산출물과 Windows 실행 파일을 찾지 못했다. 기존 배포 Player 0.7.0 및 과거 이관본의 실기 결과를 제외했다.

| 조사 항목 | Classic 0b5553c | Cycle 9365973 |
|---|---|---|
| 패키지·버전 | release.json은 ked-release/1, tool=ked-presentation-runtime, version=0.0.0 자리표시자다. PlayerPackager가 Builds/Player/KedPlayer에 EXE와 sample-project를 두고 ZIP과 지문을 만든다. 검사본은 Builds/PreviewCheck 아래다. | 동일한 포장기·release.json·제품 버전 미제공 |
| 견본·Starter | sample-project/ked-project.json은 /1, player 0.6이다. stories/dune_bazaar 원고, exported, staging, game, assets, motions와 art-src가 있다. 별도 Starter 미제공 | game/cycle/schedule.json 9행과 game/story/cycle 그래프 8개가 있다. 작품 파일, stories 원고, 합성 Yarn, Starter 미제공 |
| 화면과 자산 | Assets/KedUI/Screens 및 Common/Fonts, Play의 UltraWide_HudInBoard Variant가 있다. 독립 패키지용 표지·아이콘·외부 편집 명세 미제공 | 플레이 가능한 씬과 게임 UI, 표지·아이콘·편집 명세 미제공 |
| 시작·응답 | SampleBootstrap이 GoToTitle 후 FollowStartRequest를 실행한다. --story → 첫 Chapter → GoTo → ProgressionLauncher.StartAtAsync 경로에서 새 회차가 생길 수 있다. --line, --preview-line, --at-us, --stand 및 요청 파일, StudioConnection의 표시 통보 소스가 있다. /2 홈 응답 미제공 | CycleFlow와 CycleSession이 일정을 소유한다. 홈·창·편집 요청 및 응답 미제공 |
| 저장 | SampleBootstrap.Project.ProjectSaveRoot는 persistentDataPath/saves-project/폴더명-경로해시8자다. PlayerRegistration은 등록 생략 환경 변수를 읽는다. | CycleSave가 날짜·시간대·호감도·완료 이력·실행 일정 ID·엔딩을 기록한다. 영구 대상별 실제 저장 루트와 등록 생략 확인 필요 |
| 검증 | PlayerRuntime 50건, SaveLifecycle 20건 통과. 최신 Windows 빌드·Unity 실기 미실시 | CycleSmoke 37경로 일치(함께 12, 혼자 25), 중간 복원·슬롯·보상 1회·쓰기 실패 재시도 통과. UI와 선택 입력은 대역이다. Windows·Unity 실기 미실시 |

## 구현 경계와 이름 대응

- 기존 tool은 Launcher 도구 역할이다. 새 templateId는 게임 종류, version은 제품 판, projectVersion은 ked-project.player 호환, contentVersion은 콘텐츠 세대다. 기존 packages.win-x64.run은 새 executable, sample-start.txt는 story, release의 ZIP 해시와 새 manifest 원문 해시는 서로 다른 바이트를 가리킨다. 동일 KedPlayer.exe로 식별할 수 없다.
- 실제 Unity 폴더에는 EXE와 같은 이름의 _Data/globalgamemanagers, UnityPlayer.dll, MonoBleedingEdge와 Managed/Assembly-CSharp.dll 또는 IL2CPP GameAssembly.dll이 필요하다. 생성된 D3D12, Plugins, StreamingAssets, 보조 DLL·충돌 처리기 및 고지도 열거한다. 기존 외부판은 ked-runtime-files.json으로 추가한다. 새 패키지는 Player/ 전체를 명시한다. 실제 파일별 지문은 아직 받지 못했다.
- Classic의 상태 표시와 요청은 Assets/Samples/Scripts/Bootstrap의 SampleBootstrap.Request, .Studio, StudioConnection을 참조한다. 공통 Presentation 2c156a3의 Documentation~/T04-02B-4D-Saves.md에서 EnterScene, LineDisplayed, CommitScene의 기록 경계를 확인했다. 타이틀 진입과 보호된 미리보기에서 이 쓰기 경로를 막아야 한다.
- Cycle은 자동 시간에 Begin(), 자유 시간에 Begin(library 또는 cafe)을 호출한다. 최종 장면 확정 후 Poll이 한 번만 소비한다. Interrupted에서는 완료 처리하지 않는다. Resume은 진행 중이면 대사와 경로를, 완료했으면 일정이나 엔딩을 복원한다. 서로 다른 일정 두 개가 ch_break를 공유한다. Launcher는 Chapter 참조의 존재만 확인한다.
- ked-story-director dev a89193f, ked-story-tools dev 3e91cfa, ked-story-assets dev 0659655의 각 PlayerLink와 Outside 구현은 자체 재생에서 player.txt 또는 열린 작품의 요청 파일을 쓴다. 공용 Player A를 등록하고 B를 고정한 작품에서 게임을 닫고 독립 도구의 재생 버튼을 누르면 A가 선택될 수 있다. 이 경로는 통합 미합격이다. 실제 Windows 재현과 수정 요청은 [인수인계](PLAYER-HANDOFF.md)에 둔다.
