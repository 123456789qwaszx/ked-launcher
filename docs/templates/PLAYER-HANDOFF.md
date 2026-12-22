# Player 담당자 인수인계 · L03 → L07/L08

기준은 Launcher dev 72d9cdb, Classic 0b5553c, Cycle 9365973, Presentation 2c156a3(세 곳의 feat/t04-02b-4d-save-controls), UIPresentationFlow 273aa92, Progression 6157c86, Executor 6093130이다. 실제 판독 기준은 [CONTRACT](CONTRACT.md)와 [시험 벡터](../../tests/fixtures/templates/README.md)다. 이 문서의 요청은 Player 측 구현 대기다.

## 두 빌드에서 받을 것

1. 제품별 빈 폴더에 Player/KedPlayer.exe와 Unity 출력 전체, sample-project, Starter, Notices.txt, 선택 Cover.png를 넣는다. 각 원본에는 ked-project/1, stories/대상/원고와 편집 자료, game/story/대상/진행 JSON 및 Yarn, 참조 자료가 필요하다. 개발 PC의 절대 경로, 플레이 기록, 요청과 로그를 제거한다. Cycle은 두 원본 모두 game/cycle/schedule.json과 일정의 모든 Chapter를 보낸다.
2. 루트 ked-template.json에 실물 파일 전부의 SHA-256을 적는다. 게임별 templateId와 실제 버전, 지원하는 기능만 선언한다. 루트 그대로 폴더 또는 ZIP과 manifest 원문 SHA-256을 별도 전달한다. 같은 판을 새 바이트로 재사용하지 않는다. 기존 release.json은 유지한다.
3. SampleBootstrap 또는 Cycle 진입점에서 다음 인수를 먼저 처리한다. --target-story는 대상 선택이다. 홈 진입에서는 FollowStartRequest의 일반 이야기 시작, StartAtAsync, 새 게임, 슬롯 쓰기를 호출하지 않는다. Cycle은 첫 Chapter로 우회하지 않는다.

```text
--project <폴더> --ked-launch studioHome --project-id <32hex> --target-id <32hex> --template-id ked-template-classic --template-version 1.0.0 --target-story classic --content-version 1 --save-version 1
```

4. 배포는 distributionHome으로 바꿔 열고 KED_PLAYER_SKIP_REGISTRATION=1을 지킨다. 편집 통신 없이 오류를 게임에 표시한다. Studio에서는 player.lock, KED_STUDIO_READING, 표시 보고 v=2와 pid, home 완료 보고를 구현한다. [실제 필드와 예](CONTRACT.md#56-실행-및-응답)를 따른다. 미지원이면 features에서 빼고 잘못 들어온 요청은 mode=error로 거절한다. 지난 studioRequest는 다시 소비하지 않는다. 종료 후 이전 요청을 재생하지 않는다.
5. previewLine·seek·stand는 진행 세션과 분리한다. 현재 줄의 문구 교체 결과는 동일 revision, edit+1과 applied/rejected로 보고한다. 주기적 표시 보고와 원고 저장 결과를 구분한다.
6. 영구 저장 공간을 templateId/projectId/targetId로 분리한다. 이전 경로 기반 저장과 다른 콘텐츠 세대는 보관하고 복구 방법을 안내한다. CycleSession.Resume, Poll과 보상 1회 조건을 지킨다.

## 실물 수락 시험

첫 두 명령은 Classic, 세 번째는 Cycle, 마지막 두 명령은 Launcher 루트에서 실행한다.

```powershell
dotnet test tests/PlayerRuntime -c Release
dotnet run --project tests/SaveLifecycle -c Release
dotnet run --project tests/CycleSmoke -c Release
dotnet test tests/Kl.Core.Tests -c Release --filter FullyQualifiedName~Template
dotnet run --project tests/TemplateCheck -c Release -- $package $manifestSha256 $kedStart
```

$package는 폴더 또는 ZIP, $manifestSha256은 공급자가 전달한 소문자 manifest 원문 지문, $kedStart는 [Windows 게시 명령](../DISTRIBUTION.md)으로 만든 새 KedStart.exe 경로다. TemplateCheck는 임시 위치에서 설치·견본·시작 작품·두 ZIP을 검사하고 지운다. 프로세스를 실행하지 않는다. 이용 조건 경고는 별도 검토한다. 저장소에서 복사할 때 .gitignore, .gitattributes는 제외하고 .delivered.json, .composed.json은 유지한다.

- L07에서 두 게임을 병렬 설치한다. 견본과 Starter로 별도 작품을 만든다. 같은 EXE 이름에서 선택한 게임의 홈과 실제 PID를 확인한다. 대사 한 줄을 저장·합성하고 같은 줄의 preview 표시와 교체 응답을 채집한다. 보호 요청 전후에 활성 회차, 슬롯, 해금, 읽음, 일정과 호감도를 대조한다.
- V01에서 배포 ZIP을 별도 Windows PC에서 오프라인으로 실행한다. 선택 후 수동 저장하고 종료한다. 재실행한 홈에서 15초 대기하고 설정을 연 뒤 새 게임을 취소한다. 이어하기와 슬롯에서 같은 줄·선택·스탯을 확인한다.
- V02에서 이동, 재배포와 다른 작품 설치를 구분한다. Cycle은 이벤트 도중과 완료 직후 각각 강제 종료하고 복구 지점과 보상 횟수를 기록한다. 공용 player.txt 전후 값과 결과, 두 ZIP 지문, 실제 응답 표본을 보내 준다.

## 독립 도구 담당자에게

Director a89193f, Tools 3e91cfa, Assets 0659655에서 programs/player.txt에 A를 두고 /2로 B를 고정한 작품의 게임을 닫는다. 각 도구 자체의 줄 이동·시간 미리보기·인물 확인을 실행한다. A를 열거나 세션 없는 player-request.json을 쓰면 실패다. 각 PlayerLink에서 /2를 감지하면 해당 Studio에 위임하고 위임할 수 없으면 이유를 표시해 중단한다. 공용 파일을 B로 덮어쓰지 않는다. Launcher 안에서만 설치본을 해석한다. game/ui와 game/theme은 작품을 저장할 때 보존한다.
