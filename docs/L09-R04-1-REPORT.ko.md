# L09-R04-1 · Launcher 출처와 이용 조건 조사

2026-12-27 · ked-launcher dev · 기준 `102b422` · 시작 시 변경 없음

**같은 경로의 파일을 교체하면 과거 조건이 새 내용에 붙어 복사되고 ZIP에도 인쇄된다.** 작품 전체 복제는 이전 패키지 ID를 그대로 옮긴다. 단위 복사와 재보관은 현재 파일로 ID를 다시 만들고 이전 제목·창작자·조건을 붙인다. 어느 쪽에도 변경 여부와 원본의 관계가 없다. 반대로 내용이 같아도 별도 사본의 경로만으로 ID가 바뀐다.

이 조사는 R03 후속 통합과 독립적이다. `../ked-story-tools/artifacts/R04/`의 README.md, AUDIT.ko.md, cases.csv, tasks/ked-launcher.md를 참조했다. Launcher 및 공동 담당 14건을 다뤘다. C14는 Assets 담당이다. 제품 코드·규격·정책은 변경하지 않았다.

## 재현과 판정 범위

Windows x64, .NET SDK 10.0.302, net10.0 Release로 빌드했다. Kl.Core.dll SHA-256은 `17DE6AABE24C0DFCC56CB053F9AAA17C64201AA8BC3C7FD03B5692C8BA1F4CFA`이다. 저장소 루트에서 의존성 복원 후 다음을 실행한다.

```powershell
$env:KED_R04_AUDIT='1'
dotnet test tests/Kl.Core.Tests -c Release --no-restore --filter "FullyQualifiedName~R04Audit|FullyQualifiedName~MarketTests|FullyQualifiedName~CastingTests|FullyQualifiedName~DistributionTests" --logger "console;verbosity=detailed"
```

[관찰용 테스트](../tests/Kl.Core.Tests/R04Audit.cs)와 [마켓 대조군](../tests/Kl.Core.Tests/MarketTests.cs), [배정](../tests/Kl.Core.Tests/CastingTests.cs), [배포](../tests/Kl.Core.Tests/DistributionTests.cs) 총 54건 통과. 관찰값은 상세 로그로 출력한다. 통과 수는 CSV 제안의 충족 수와 다르다. 결함을 향후 정답으로 단정하지 않았다. 기본 실행에서는 관찰용 테스트를 건너뛴다.

임시 작품과 매번 비운 대상, 격리한 보관함·로컬 마켓을 사용했다. 원본 마켓의 content.kedpack 및 listing.json을 InspectPackage와 CopyPackage로 작품 A에 넣었다. 단위별로 별도 빈 작품에 CopyProjectContent를 실행하고 새 보관함에 StoreContent한 뒤 다시 다른 환경에서 ImportPackage와 ApplyContent를 수행했다. 실제 파일·장부·StudioContents·배포 ZIP을 읽었다. 제작 현황은 배정 가능한 원고를 둔 별도 작품에서 같은 경로와 바이트로 CheckProduction을 호출했다. 배포는 Classic 1.0.0 테스트 견본과 대역 시작 파일을 사용해 실제 검토와 ZIP 생성을 수행했다. 이번에는 Player 실행이나 GUI 픽셀, 실제 외부 마켓을 검사하지 않았다.

### 입력과 표기

파일 지문과 패키지 ID는 SHA-256 앞 12자리다. 상세 로그에는 전체 입력 지문과 패키지 ID가 나온다. M은 ‘달빛 아래 · 나래 · 개인 시험만 허용’, S는 ‘파도 · 바다 · 조건 B’다. A에는 M만 적용했다. 별도로 S의 배경과 인물은 A의 교체 후 내용과 의도적으로 똑같이 만들었다.

|입력|원본 파일 지문|변경 파일 지문|
|---|---|---|
|story/project.vnproject.json| `{"files":[]}` · 602e35a92eec | `{"files":[],"name":"modified"}` · 357e572259b2 |
|assets/backgrounds/night.png|빨강 R · 9ba3d63896d8|파랑 B · 1e89bf03df0a|
|assets/portraits/mina/a/01.png, 02.png|R, B|교체 시 B, B|
|같은 인물의 character.json| `{}` · 44136fa355b3 | `{"x":1}` · 5041bf1f713d |

## 실행 결과

### 원본과 사본, 재보관본

다음 표의 마지막 열은 직접 복사한 작품의 장부, 새 보관함의 ID와 출처, 재가져와 적용한 작품의 장부에서 공통으로 확인한 값이다. 인물 변경은 매번 이전 조작을 원복한 뒤 독립적으로 수행했다. 담당 함수는 [ContentUnit.SourceFiles](../src/Kl.Core/ContentUnit.cs), [PackFiles·Read](../src/Kl.Core/ContentPackage.cs), [SourceFor·CopyProjectContent·StoreContent·Register](../src/Kl.Core/LauncherSession.Library.cs), [TrackImports](../src/Kl.Core/ProjectSources.cs)다.

|사례와 조작|A의 원본 패키지 ID|직접 복사·재보관·재가져오기|
|---|---|---|
|C01 배경 R 유지|168e67743499|168e67743499 · M|
|C02 원고 유지 → 목차 편집|b3a5bc616bc9|유지 b3a5bc616bc9 → 편집 1222728119b0 · 모두 M|
|C03·C06 배경 R → B, 길이·수정 시각 동일|168e67743499|9cdaabe11bd1 · M|
|C04 인물 유지 → 01만 B로 교체|f7294f8dc394|유지 f7294f8dc394 → 교체 d19d102585fb · 모두 M|
|C05 설정만 변경, 표정 R·B 유지|f7294f8dc394|0cd953414497 · M|
|C07 배경을 원본 R로 복원|168e67743499|168e67743499 · M|
|C15 03.png R 추가|f7294f8dc394|2d5818bdf7c0 · M|
|C15 02.png 삭제|f7294f8dc394|604bac3759c0 · M|

- **C02** 총괄 조사와 같은 ID 두 개가 나왔다. 위 모든 재보관본은 [ListLocally](../src/Kl.Core/LauncherSession.Market.cs)에서 ‘마켓에서 받은 자료는 다시 등록할 수 없습니다.’로 거절됐다. 별도 보관함에서 수정 목차를 [ImportContent](../src/Kl.Core/ContentImport.cs)로 낱개 등록하면 같은 1222728119b0이 S로 로컬 마켓에 등록됐다. 이 경로는 상위 작품의 장부를 조회하지 않는다.
- **C03·C04** S의 정식 시험 항목도 각각 9cdaabe11bd1, d19d102585fb다. 서로 다른 환경에서 동일 ID가 M과 S 어느 쪽으로도 기록됐다. ID만으로 어느 조건이 적용되는지 판별할 수 없다.
- **C01~C04 전체 복제** [SaveProjectCopy·CopyInventory](../src/Kl.Core/LauncherSession.ProjectCopy.cs)는 수정 전후 모두 장부를 바이트 단위로 보존했다. 수정 후 사본은 원고 357e572259b2, 배경 B, 표정 B·B였지만 세 ID는 b3a5bc616bc9, 168e67743499, f7294f8dc394였다. 새 작품 ID는 생성해도 복제 시점의 패키지 ID를 다시 계산하지 않는다.

### 실제 경로와 제작 현황

- **C08** 같은 대상의 S 패키지를 보관함에서 선택해 [SaveCasting](../src/Kl.Core/LauncherSession.Casting.cs)으로 배정만 저장했다. [Alternate](../src/Kl.Core/CastingCompatibility.cs)가 ID 앞 8자리를 붙였다. 아래 네 장부 항목은 전체 복제 후에도 같았다. 사본의 원래 그림 R과 별도 그림 B를 대조했다.

|기존 M 경로|S의 실제 경로|배정·전체 복제의 S ID|별도 경로를 단위 복사·재보관·재가져온 ID|
|---|---|---|---|
|assets/backgrounds/night.png|assets/backgrounds/night_9cdaabe1.png|9cdaabe11bd1|ba0260994981 · S|
|assets/portraits/mina|assets/portraits/mina_d19d1025|d19d102585fb|199fb5c26a9a · S|

인물 사본의 a/01.png와 a/02.png는 B, 설정은 44136fa355b3이었다. 제작 현황의 배정 항목 두 개는 S로 표시됐다. 원래 두 항목은 M으로 유지됐다. 새 단위의 경로가 달라진 이유와 원래 패키지 내부 경로는 재보관본에 남지 않았다.

- **C09** [Collect·Assemble](../src/Kl.Core/LauncherSession.Market.cs)로 받은 뒤 원본 마켓을 삭제했다. 새 조합의 story, night.png, mina는 모두 원래 대상·ID·M을 유지했다. 별도 작품에 [ApplyContent](../src/Kl.Core/LauncherSession.Library.cs)로 배경과 인물을 적용하고 빈 보관함을 쓰는 새 LauncherSession으로 열어도 두 항목에 M이 남았다. 작품만으로 과거 조건은 읽히지만 최초 파일별 일치 여부는 판독할 수 없다.
- **C03~C07·C15** [CheckProduction](../src/Kl.Core/ProductionReport.cs)의 배정 표정 01과 배경은 교체 후에도 Assigned와 이전 ID·M을 유지했다. 두 PNG 모두 72바이트이며 배경은 수정 시각까지 원래 UTC 값으로 돌렸다. 같은 세션의 재선택 및 새 세션에서 같았다. 원본 복원 전후 구별이나 이력도 없었다. 설정만 변경하거나 03을 추가해도 같았다. 03 추가 시 [Matches](../src/Kl.Core/CastingCompatibility.cs)는 명세에 있는 경로만 검사해 기존 인물 패키지를 다시 제안하지 않았다. 배정된 01 삭제 시 Missing으로 바뀌지만 원래 인물의 ID·M은 남았다. 미배정 02·03에 독립 출처 행은 없다. 화면 표시 근거는 [MainWindow.Production](../src/Kl.App/MainWindow.Production.cs)의 창작자·ID 앞 8자리 및 출처 목록이다.

### 장부와 외부 파일

**C10** [ReadSources](../src/Kl.Core/ProjectSources.cs), [LoadCasting](../src/Kl.Core/LauncherSession.Casting.cs), [CheckProduction](../src/Kl.Core/ProductionReport.cs), [CheckDistribution](../src/Kl.Core/LauncherSession.Distribution.cs)을 비교했다. 세 경우 모두 작품 열기와 유효한 그림의 Assigned 상태가 유지됐고 출처 연결은 비었다.

|ked-sources.json 조작|제작 현황|단위 복사·재보관·배포 검토|
|---|---|---|
|파일 제거|SourceProblem 없음|복사·보관 성공. 검토 가능하며 night.png, mina, story에 직접 확인 경고|
|`{}`로 대체|format, credits 필수 속성 누락 오류|세 작업 거절, 새 대상에 PNG 없음|
|동일 target 항목 복제|패키지 번호와 중복 경로 확인 오류|세 작업 거절, 새 대상에 PNG 없음|

**C11** [ImportedCredit·ImportPackage·CopyPackage](../src/Kl.Core/LauncherSession.Library.cs), [ReadCredit·SaveCollected](../src/Kl.Core/LauncherSession.Market.cs)를 사용했다. 168e67743499 패키지를 빈 환경마다 따로 가져왔다.

|입력|실제 처리와 남은 파일|
|---|---|
|정상 ID.source.json|M으로 성공, 패키지와 출처 파일 각 1개. 다시 등록 거절|
|일반 패키지만 제공|출처 없이 성공, 패키지 1개. 로컬 마켓에 S로 등록 가능|
|출처 파일 내부 ID만 다른 패키지 값|‘등록 정보와 패키지 번호가 다릅니다.’로 거절, 잔여 파일 0|
|64자리 ID 폴더의 content.kedpack에서 listing.json 제거|파일 없음으로 거절, 잔여 파일 0|
|선택 뒤 listing의 조건만 변경|CopyPackage가 재선택 요청, 대상 PNG와 장부 모두 없음|
|작품 내 R을 CopyFileContent로 외부 낱개처럼 복사|같은 ID와 대상이 기록되지만 source는 null|

따라서 미기록과 손상은 이미 일부 구분된다. 출처 파일이 선택적인 일반 패키지는 원래부터 정보가 없었는지 중간에 빠졌는지 알 수 없다.

### 출시 검토와 ZIP

**C12** [InspectIndexed](../src/Kl.Core/DistributionStory.cs)와 [DistributionCredits·ExportDistribution](../src/Kl.Core/LauncherSession.Distribution.cs)을 실행했다. 대본에 `bg_spawn bg night stage00`과 `cast s1 mina a 1`을 넣고 배경과 01을 B로 교체했다. 02는 B 유지, 03은 R 추가, 미사용 spare.png는 R이며 출처가 없다.

|검토 옵션|ZIP 내부 assets 파일과 지문 기호|이용 조건 직접 확인 경고|Credits.txt SHA-256 앞 12자리|
|---|---|---|---|
|사용 자료만 · Used|night B, 01 B, 02 B, 03 R|story|5e862ddcfa52|
|미사용 포함 · All|위 4개와 spare R|story, assets/backgrounds/spare.png|dfeea4042830|

두 ZIP에서 night.png와 인물 폴더에는 각각 ‘달빛 아래 · 나래’와 ‘개인 시험만 허용’이 출력됐다. 02와 새 03도 사용 인물 단위로 포함됐다. 교체·추가 경고나 표정별 크레디트는 없었다. story 및 포함된 spare에는 ‘창작자와 이용 조건 미기록’이 출력됐다. 견본 원고에 화자 또는 장면이 없어 두 검토 모두 별도 원고 확인 경고도 나왔다. 제작 현황용 작품과 배포용 작품은 입력을 맞춘 별도 사본이다.

**C13** 검토 완료 후 night.png를 B에서 R로 다시 바꾸고 수정 시각을 복구했다. ‘검토 후 파일이 바뀌었습니다. 다시 검사하세요.’로 거절하고 빈 출력 폴더에 ZIP이나 임시 파일이 남지 않았다. [PrepareDistribution·ExportDistribution](../src/Kl.Core/LauncherSession.Distribution.cs)은 검토 시점의 파일 지문·표기·경고 등을 다시 비교하며 쓰는 중에도 지문을 검사한다. 검토 전에 이미 교체된 파일의 과거 출처까지 확인해 주지는 않는다.

## 정적 추적과 R04-2 검토안

아래 내용은 구현 검토와 제안이다. 새 형식이나 작업별 허용 정책은 확정하지 않았다.

1. **수집 시점** [ContentPackage.Read](../src/Kl.Core/ContentPackage.cs)의 paths에는 내부 경로와 선언 SHA-256이 들어간다. 추가 시점은 본문 검증 전이다. 목록 조회와 InspectPackage의 verify=false 결과로 기준을 만들면 안 된다. 각 호출에 새 사전을 쓰고 verify=true가 끝까지 성공한 결과만 사용하면 별도 파일 재읽기 없이 지문을 전달할 수 있다. 크기는 manifest에 있지만 현재 paths에는 없다. 패키지 ID는 역직렬화 후 다시 직렬화한 manifest의 해시이며 제목·창작자·조건은 외부 파일에 있다.
2. **쓰기 경로** [PackCopy·CopyPackage·StageContent](../src/Kl.Core/LauncherSession.Library.cs)와 [WriteCasting](../src/Kl.Core/LauncherSession.Casting.cs)의 검증 결과를 [TrackImports](../src/Kl.Core/ProjectSources.cs)까지 전달할 수 있다. 현재는 대상과 LibraryItem, 직접 복사 시 StudioPart만 전달한다. 신규 조합은 이 경로를 거치지 않으므로 StageContent 결과를 모아 [Assemble의 SourceBytes 호출](../src/Kl.Core/LauncherSession.Market.cs)에도 전달해야 한다. 전체 복제는 CopyInventory 허용 목록, 재보관은 Register·SaveCollected, 낱개 등록은 ImportContent를 별도로 점검해야 한다. 추가로 확인된 쓰기 경로들은 모두 Launcher 소관이다.
3. **대응과 변경 단위** 단일 파일은 내부 경로와 실제 목적지를 쌍으로 둔다. 폴더는 원래 target 뒤의 상대 경로를 실제 target에 붙인다. C08처럼 디렉터리와 파일 이름이 모두 바뀔 수 있다. 원고는 목차와 그 안에 지정한 chapters 본문, 인물은 개별 PNG와 character.json을 구분한다. 현재 집합과 기준 집합의 양방향 차이로 추가·누락을 찾고 교집합은 바이트 지문으로 비교한다. 기존 ID·조건과 새 포장 ID, 현재 비교 결과, 사용자의 확인은 분리한다. C07의 원본 일치만으로 과거 변경 이력이나 이용 허락을 추론하지 않는다.
4. **한도와 호환성** 패키지당 4,096개, 목차 2 MiB, 본문 합계 1 GiB, 압축 파일 1 GiB + 16 MiB다. 단위 경로는 768자 이하, 등록 정보는 8,192바이트, 작품 장부는 8 MiB다. 예를 들어 파일당 200바이트라면 4,096개짜리 10개만으로 약 7.81 MiB다. 실제 UTF-8 직렬화 길이와 이스케이프, 경로 중복, 기존 항목까지 쓰기 전에 계산해야 한다. MarketJson은 알 수 없는 속성을 거부하므로 기존 파일에 임의 필드 추가도 호환되지 않는다.
5. **동시 수정과 복구** [CastingBatch.Commit](../src/Kl.Core/CastingBatch.cs)은 pending.json을 먼저 기록하고 기존 대상의 종전 지문을 확인하며 실패 시 역순으로 복구한다. 복구 실패 시 자료를 보존한다. 합성 실패와 마지막 교체 실패 회귀 테스트를 실행했다. 조합은 임시 작품에서 장부까지 쓴 뒤 폴더를 이동한다. SaveCollected는 출처 파일을 먼저 옮기고 패키지 이동 실패 시 이를 제거한다. 장부의 종전 지문 검사는 모든 원본 파일의 동시 스냅샷을 보장하지 않는다. 복사 직전 원본 집합과 조건을 재확인하고, 검증한 사본과 장부를 함께 확정하는 방안을 권한다. 강제 종료·복구 자체 실패·한도 초과와 실제 다중 프로세스 경합은 주입하지 않았다. C11·C13은 호출 사이에 변경을 넣은 검사다.

|대안|이점|비용과 위험|
|---|---|---|
|기존 장부 유지, 별도 근거 파일|기존 도구가 현 장부를 계속 읽을 수 있음|복제 허용 목록과 패키지 인계, 두 파일의 일괄 저장·복구 필요. 구버전이 한쪽만 갱신한 경우 판별 필요|
|버전을 구분한 장부에 기준 통합|대상·원본·파일 지문을 함께 검증하고 갱신 가능|Launcher와 Assets 판독 전환, 과거 기록 호환, 장부 크기 관리와 재보관 인계 작업 필요|

**권장안**은 버전을 구분한 장부를 우선 검토하고, 이전 기록은 과거 표기만 유지하는 것이다. 보관함이 사라진 경우 현재 파일로 과거 기준을 임의 생성하지 않는다. 원본 패키지를 다시 찾더라도 C03·C04처럼 ID와 조건이 일대일로 대응하지 않을 수 있다. R04-2에서 미확인 자료의 로컬 편집·재보관·재등록·배포를 각각 어떻게 처리할지 결정해야 한다.
