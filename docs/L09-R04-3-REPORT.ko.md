# L09-R04-3 · Launcher 구현과 R04-5 왕복 검증

2026-12-27 · dev · 기준 `d903f56` · 구현 `39e98e06755e2ae05e580658ae311a80da3c7e93` · 검증 스크립트 `c7d6ac2`

공통 폴더의 갱신된 FINISH.ko.md에 따라 제작 현황, 배포 확인 및 두 앱의 왕복 검사까지 진행했다. 제품과 기본 테스트는 다른 저장소의 빌드에 의존하지 않는다. 푸시·릴리스는 하지 않았다.

## 결과

- Windows x64, .NET SDK 10.0.302에서 Release 빌드 경고 0, 오류 0. Core 451건과 App 84건이 통과했다. R04-1 관찰 1건을 포함한 수치다. 기본 실행되는 [파일별 판정 및 회귀 검사](../tests/Kl.Core.Tests/SourceHistoryTests.cs) 10건은 별도 단언으로 검증한다.
- C01~C13·C15 및 D01~D08을 검증했다. v1 기준 부재는 복사 후에도 미확인으로 유지된다. v2는 최초 기준과 마지막 반입 ID를 구분한다. D04 재포장 ID `9cdaabe11bd1`과 최초 ID `168e67743499`를 확인하고 공통 영수증과 JSON 내용을 대조했다. 원본 바이트를 복원하면 일치로 돌아왔다. 별도 배정 사본과 원고 본문도 파일별로 판독했다.
- 동일 ID의 상충하는 출처, 잘못된 영수증, 원본 기준 위조, 장부 중복, 실제 UTF-8 출력 8 MiB 초과 및 장부 교체 실패 시 기존 자료 보존을 확인했다. 이전 영수증의 마켓 수령 이력과 알려진 작품 내부의 낱개 자료를 확인하며, 신규 등록은 조건과 명시적 확인이 필요하다.
- [제작 현황](../src/Kl.App/MainWindow.Production.cs)에 원본 기록과 현재 파일을 구분했다. [배포 검토](../src/Kl.App/MainWindow.Distribution.cs)는 확인이 필요한 자료만 한 번에 묻는다. 미확인·취소 시 ZIP을 남기지 않고 파일, 포함 옵션, 장부 또는 조건이 바뀌면 다시 검사한다. 원본이 일치하고 조건이 모두 기록된 작품은 추가 확인 없이 진행한다.

## 실제 왕복

Launcher의 Prepare → Story Assets의 Edit → Launcher의 Verify가 각각 1건씩 통과했다. Assets의 준비 파일에 기록된 `be57fc0` 빌드로 추가 검사 ReadReappliedWithoutLibrary도 통과했다. 보관함과 분리한 두 사본에서 출처와 변경 상태를 다시 확인했다. Assets의 헤드리스 편집기가 실제 교체 경로와 미리보기를 사용했다. 장부는 편집 전후 동일했다. 다른 빈 작품으로 직접 복사한 결과와 재보관·재적용 결과의 장부 지문도 일치했다. 별도 사본은 `alternate`, 원고·배경·인물·설정이 있는 작품은 `project`, `direct`, `reapplied`다.

|경로|교체 후 판정과 ZIP 결과|
|---|---|
|assets/backgrounds/night.png|빨강 → 파랑, 변경 · 현재 이용 조건 미확정|
|assets/portraits/mina/a/01.png|빨강 유지, 원본 일치|
|assets/portraits/mina/a/02.png|파랑 → 빨강, 변경 · 현재 이용 조건 미확정|
|character.json 및 원고 목차|원본 일치|
|assets/backgrounds/spare.png|All에만 포함, 창작자와 이용 조건 미기록|

Used는 2건, All은 3건을 확인했다. 두 ZIP의 포함 파일 바이트 및 Credits.txt를 검토 결과와 비교했다. 원본 기여 ‘달빛 아래 · 나래’와 ‘개인 시험만 허용’은 원본 범위로 남겼다. 시험용 Classic 1.0.0과 시작 파일·Player 대역을 사용했다. 실제 Player 실행, R03 후속 통합, 별도 설치본 검사 3건(Workbench, Classic, Template Editor)과 Assets 전용 C14는 이번 Launcher 검사에서 제외했다.

## 검증 경로와 재현

구현 커밋의 `src/Kl.App/bin/Release/net10.0/` 및 최종 시험 폴더의 SHA-256이다.

|대상|SHA-256|
|---|---|
|KedLauncher.exe|334B3C239CB9C11FA349B788EB8629D0D399329A302AD2F2629F6F8CB5288527|
|KedLauncher.dll|F40617FF725563FEC5A7CC78DCDB097EF89F725F4FDD02809E03E28556834B62|
|Kl.Core.dll|51D661C700858712507CDAA7FB0CEE9FAEDE8E355410CF631A6F56512C40D783|
|project/ked-sources.json|5686B622C96D7E8CD63AE6C9DA16DE0AF81A01FB17ED783F557CC4F9F4E0FB99|
|alternate/ked-sources.json|1830B631217D7116F2B0589A6455377780212A5C8E3ABD748324A40D69BC9E10|
|direct 및 reapplied의 ked-sources.json|F67C2E995F6965BEA4438ED512FC76B61C9EDFC91602328A08807A8B95818A63|
|Used.zip|53E736E36DC5A3697EE966850EF20A9F7567826992C4A95FEFE06AEDE3E6EDBC|
|All.zip|68F43296151C6470CB559AEADEB8467E70AF8AA083581C3A9C4B40FCB0415B19|
|재검증 Used.zip|77C040DEA252A056812B4305F89E1817C9FB7FC695B080F7BA4B8EC0993D4CEB|
|재검증 All.zip|FBBEDF3CBF0580D03A1CF6E49B252F4309A5F0692B2425E408E68CFAD94EA992|

두 READY.txt의 빌드 지문을 확인하고 새 폴더 `artifacts/R04/roundtrip-7ee5b7d65bf543e5849004342464b0f3`에서 왕복 3건과 Assets 재판독 1건을 다시 통과했다. 네 작품의 장부 지문은 첫 실행과 같았다. 같은 이름의 .log에 실행 결과를 남겼다. Release 회귀 재검사도 535건 통과, 3건 제외, 실패 0건이었다(`artifacts/R04-recheck.log`).

첫 실행의 로컬 검증 자료는 `artifacts/R04/roundtrip-3d9405a2550f4eaba6b10a802d71411f` 및 같은 이름의 .log, 전체 회귀 결과는 `artifacts/R04-verified.log`에 있다. 독립 재현본은 `artifacts/R04/verified`에 있다. ZIP은 매번 새 edition을 부여한다. 시험용 PowerShell 진입점은 `artifacts/R04/READY.txt`와 [테스트 폴더](../tests/R04)에 남겼다.

```powershell
dotnet build KedLauncher.sln -c Release -m:1 -p:UseSharedCompilation=false
$env:KED_R04_AUDIT='1'
dotnet test KedLauncher.sln -c Release --no-build
$root = Join-Path $PWD ('artifacts/R04/roundtrip-' + [guid]::NewGuid().ToString('N'))
./tests/R04/Prepare.ps1 -Root $root
../ked-story-assets/artifacts/R04/Edit.ps1 -Root $root
./tests/R04/Verify.ps1 -Root $root
$env:SA_R04_REVIEW_ROOT = $root
try {
    dotnet vstest ../ked-story-assets/tests/Sa.App.Tests/bin/Release/net10.0/Sa.App.Tests.dll '--TestCaseFilter:FullyQualifiedName=Sa.App.Tests.OriginWindowTests.ReadReappliedWithoutLibrary'
    if ($LASTEXITCODE -ne 0) { throw 'Assets readback failed' }
} finally { $env:SA_R04_REVIEW_ROOT = $null }
```

초기 검사에서 시험 설치 루트를 생성하기 전에 세션을 열어 실패했다. 루트 생성 순서를 고쳐 재검증했다. 최종 실패는 없다. 임의로 작품 밖에 복사된 파일의 이력과 이용 권리의 진위는 지문으로 확인할 수 없다.
