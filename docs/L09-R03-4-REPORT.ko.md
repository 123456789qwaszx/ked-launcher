# L09-R03-4 · Launcher 3차 검증 결과

2026-12-27 · ked-launcher · dev · 기준 `fde7121` · 시작 시 미커밋 변경 없음. R03-3 표시 이름은 `eeae88f`, 공통 자료는 `fde7121`에 반영된 상태였다. Windows x64, .NET 10, PowerShell 7을 사용했다.

## 입력과 구현

[공통 자료](R03/README.md), A~C, [Launcher 지시서](R03/tasks/ked-launcher.md)를 기준으로 작업했다. Tools·Presentation Runtime·Director·Motion Rig의 판독 및 키 규격, Assets의 사용처 인계, Classic·Cycle의 템플릿 선언과 최초 합성 문제, Template Editor의 PNG 및 확정본 규격을 각 저장소의 R03 보고서에서 확인했다. Workbench의 3차 보고서와 동봉 ZIP도 대조했다.

- `lib/R03`의 관리 DLL 5개는 `../ked-story-tools/artifacts/R03/cli` 사본이다. `Kl.Core.csproj`에서 각 SHA-256을 확인한다. 공통 Ked.AssetKeys.dll은 `DDDF8B7461A3942EADA58F76D7F54BA0BA4B3AD30D648BF899905B12FFE33D38`이다.
- ProjectAssets, ContentUnit, ContentImport, ContentPackage, LauncherSession.Library에서 폴더를 재귀 탐색하고 링크와 충돌을 거부한다. 기존 경로의 표기를 유지하고 새 키는 공통 모듈로 만든다. CastingPlan과 CastingDraft는 전체 키를 사용하며 동봉한 Tools로 합성한다. 배정과 출처 기록에는 파일의 실제 경로를 유지한다.
- ScriptReferences가 동봉한 StCli로 `assets <작품> --json`을 호출한다. st-assets/3의 성공 여부, 프로젝트 경로와 ID, 대본 수, 진행 파일과 재생본의 읽기 전후 SHA-256, 참조 종류와 키를 검사한다. DistributionStory의 진행 그래프 검사는 유지했다. 템플릿 설치 검사는 비공개 설치 사본에서 진행한다.
- DistributionStory, TemplatePackage, ClassicDistribution에서 템플릿 선언, 일정, 이모지 기본 sprite와 sprite 트랙의 keys[].s, 화면 전용 자료를 구분한다. 대화 화면은 현재 선택한 그림만 포함한다. DialogueData의 미리보기 PNG 확장자 비교는 대소문자를 무시한다. Starter 자료를 복사하지 않는 보관함 조합은 고유 참조를 빈 배열로 명시한다. 일정이 필요한 조합은 기존대로 거부한다.
- R04 출처 관리 및 R05~R07 화면 개편은 범위에서 제외했다. 다른 저장소, 원본 ZIP, 기존 `artifacts/template-feed`는 수정하지 않았다. 같은 버전의 구형 Classic이 있어 검증용 피드를 분리했다.

## 검사 결과

|항목|명령 및 입력|기대 결과|실제 결과와 근거|판정|
|---|---|---|---|---|
|Release|아래 빌드 및 테스트|기존 동작과 새 규격 유지|경고와 오류 0, Core 441건 및 App 84건 통과. 기본 실행에서 건너뛴 Editor와 Workbench는 별도 실행|통과|
|공통 검사|Test-R03.ps1과 동봉 DLL|견본 일치|정상 8, 거부 10, 충돌 3, 지시서 10|통과|
|보관함|R03RoundTripKeepsRelativePathsAndRejectsCollisions, NestedLibraryKeysComposeWithBundledTools|전체 키 구별 및 원경로 보존|8개 공통 경로의 보관·적용·직접 복사, school/room과 night/room 구분, 효과/bell 배정, 표정 01과 재합성 확인|통과|
|제목과 조합|SameTitleAfterRestartCanBeDistinguishedById, DamagedAssetLeavesNoPartialProject|동명 원고 식별, 실패 시 부분 생성 방지|재시작·검색·선택·조합 및 유효한 템플릿과 손상 자료로 검사|통과|
|판독과 복구|R03RejectsForeignStaleAndFailedReads, R03TemplateAndBothEmojiSourcesUseOriginalSpelling|오류 시 배포 중지|다른 작품, 오래된 지문, 판독 실패, 선언·그림 누락과 키 충돌 거부. 실제 프로젝트의 파일 제거, 1/01 중복, audio/ 접두사도 거부하고 복원 후 재검사|통과|
|Template Editor|InstalledEditorReturnsSavedMargin 및 실제 Kte.Core|변경값과 이미지 보존|별도 실제 창에서 아래 여백 46→47 저장 후 회수. 네 확정본은 EditSession.Open, Draft.Change, Save, Launcher 회수·확정으로 생성|통과|
|Workbench 연결|RemoteWorkbenchTests, 두 템플릿 × 두 시작 순서|작품 창, 종료 차단, 재연결|실제 Workbench·Director·Unity 프로세스와 헤드리스 Launcher. 작품 폴더명이 표시된 Director 창, 편집 중 도구 모음 종료 거부, Player 유지 및 Launcher 재시작 후 동일 PID 복원 4건 통과|검증용 Director 사본 사용|
|원본 Director|원본 Release 실행 폴더에서 작품 열기|작품 로드|시작 오류 창과 startup-error.log에 CharacterKey.Normalize의 Ked.AssetKeys FileNotFoundException 확인|Director 재빌드 필요|
|실제 설치 및 배포|L09.Integration --player --keep|두 ZIP 설치 후 Starter와 sample-project 모두 첫 합성 및 실행|아래 4건, 템플릿 제거와 재설치 후 복원까지 확인|통과|

### 실제 프로젝트와 Windows ZIP

두 0.7.2 패키지를 각기 설치했다. `CreateTemplateProject` 직후 다른 합성 없이 `story/staging/.composed.json`의 파일 수와 모든 Yarn SHA-256을 대조했다. 최초 연출 변경을 바로 합성할 수 있었다. `SeedTemplateOutputs`의 기존 동작을 유지했다. 재생본에 외부 수정을 넣으면 다음 합성이 거부되고 수정 바이트가 유지됐다. 복구 후 Director의 ProjectEditor와 DirectorSave, 실제 st.exe로 원고 변경을 다시 열고 재생본에서도 확인했다.

실제 PNG와 WAV를 별도 프로젝트에서 탐색했다. Starter는 8개를 패키지로 등록해 적용했고, sample-project는 같은 8개를 프로젝트 간 직접 복사했다. 두 경우 모두 대상 바이트를 대조했다. 첫 시험에서는 견본에서도 보관함에 중복 등록해 정상 거부됐고, 이후 직접 복사 경로를 분리했다. 같은 이름의 서로 다른 배경 School/Room.PNG와 Night/Room.png, Summer.wav, 효과/Bell.WAV, Mina/a/01.png는 명령으로 참조하고 ZIP에서 원래 경로와 바이트를 다시 비교했다. 팝업, 이모지, 컷인은 복사 대상으로 검사했다. 별도 자동 검사에서 이모지 정의와 트랙을 통해 그림을 포함하는지 확인했다.

|템플릿|입력|초기 Yarn|아래 여백 px|이미지 SHA-256 앞 12자리|에피소드 / 줄|실행|
|---|---|---:|---:|---|---|---|
|Classic|Starter|1|112|d5a0fc14d5e2|4 / 17|KedPlayer|
|Classic|sample-project|1|175|bf73c3f27f99|4 / 17|KedPlayer|
|Cycle|Starter|8|112|dd7cef0bb45a|11 / 36|KedCycle|
|Cycle|sample-project|8|175|078f86b31958|11 / 36|KedCycle|

네 건 모두 프로젝트와 압축 해제본에서 선택한 이미지 전체 지문과 여백을 비교했다. 후속 확정본 생성 후 기존 프로젝트도 다시 확인했다. 각기 다른 폴더에 압축을 풀고 작품명으로 바뀐 KedStart.exe를 실행했다. 종료 코드 0, 해당 배포 폴더의 Player 실행 경로와 창 응답, 해당 경로를 포함하는 Unity 로그의 KED_TITLE_READY 및 KED_START_REJECTED 부재를 확인했다. 전체 이야기 완주, 화면 픽셀 비교와 스피커 청취는 수행하지 않았다. 합성과 편집은 실제 모듈 및 CLI를 호출하고 별도 창 테스트를 병행했다.

## 동봉과 인계

- Workbench 구현 `c50dc6f`와 보고서를 포함하는 `dc2cca8`을 workbench.lock.json에 고정했다. protocol 2의 Control.cs 및 Contract.cs를 대조했다. `../ked-workbench/artifacts/R03/KedWorkbench-win-x64.zip`의 workbench 폴더를 그대로 사용했다.
- Director 원본에 DLL 파일은 있지만 StoryDirector.deps.json에 로드 항목이 없다. 오류 창도 종료 요청에 응답하므로 테스트를 실제 작품명이 표시될 때까지 기다리도록 수정했다. Launcher의 무시된 테스트용 `artifacts/R03/bundle` 사본에서만 Workbench 검증용 deps의 Ked.AssetKeys/1.0.0.0 항목을 targets와 libraries에 추가했다. Director 담당자가 깨끗한 빌드와 인계본으로 교체해야 한다. 원본을 쓴 성공으로 판정하지 않았다.
- 로컬 확인용 `artifacts/R03/Launcher`에는 단일 파일 Launcher, export/KedStart.exe, template-feed, workbench, tools/template-editor가 있다. 검증용 Director는 제외했다. Git에 포함하지 않았고 푸시와 릴리스는 하지 않았다. 보관 중인 로그는 `artifacts/R03-tests.log`, `artifacts/R03-wb.log`, `artifacts/R03-cycle.log`, `artifacts/R03-acceptance.log`다.

|입력 또는 산출물|SHA-256|
|---|---|
|Classic 설치 ZIP 전후|38F8AD388EBF73E04D813B2B03D8F43B8F9EDE3E80E903DAB172A88B5A1503AB|
|Cycle 설치 ZIP 전후|969F706645C8E7F33DB9C27C9336F66B7948A648DE531C5F115297925EAA5357|
|Workbench ZIP|7CC3393BC167045F20AAB1297F13CD53493740A4C433B5DE739A805660633A4F|
|KedWorkbench.exe|53A5F68529060395C89BEE8091F54696E9BDCA09A79758D79F60EEB740AF6DF7|
|KedLauncher.exe|08AEA2DDCF04CB8C31763801DF11B5D02E4D9D22804DE5595938478EBFE5083A|
|KedStart.exe|43EAF1DF62C3EB3548C15C48075C6DCEF9B4CD7784D92841E214E02DFB9E87D8|

## 재현

Launcher 루트에서 실행한다. Tools의 artifacts/R03/cli, Director의 Vn.Authoring Release 출력, Template Editor의 artifacts/R03/EditorPublish, 두 템플릿의 Builds/R03/templates/<id>/0.7.2가 필요하다. 설치용 피드는 각 버전 폴더의 ZIP, release.json, ked-template.sha256을 artifacts/R03/feed/<id>/v0.7.2 아래에 복사했다.

```powershell
pwsh -NoProfile -File docs/R03/Test-R03.ps1 -Dll lib/R03/Ked.AssetKeys.dll
dotnet publish src/Kl.Start -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:PublishTrimmed=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o artifacts/R03/export
$env:KED_TE_CLASSIC=(Resolve-Path ../ked-template-classic/Builds/R03/templates/*/*/template).Path
$env:KED_TE_START=(Resolve-Path artifacts/R03/export/KedStart.exe).Path
$env:KED_TE_OUTPUT=(New-Item -ItemType Directory -Path ("artifacts/R03/Editor-"+[guid]::NewGuid().ToString('N'))).FullName
dotnet build KedLauncher.sln -c Release -m:1
dotnet test KedLauncher.sln -c Release --no-build
dotnet run --project tests/L09.Integration -c Release -- --player --keep
dotnet publish src/Kl.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:NuGetAudit=false "-p:TemplateFeed=$((Resolve-Path artifacts/R03/feed).Path)" -o artifacts/R03/bundle
Expand-Archive ../ked-workbench/artifacts/R03/KedWorkbench-win-x64.zip artifacts/R03/bundle -Force
```

실제 편집기 단독 검사는 빈 Launcher 루트에 Install-TemplateEditor.ps1로 EditorPublish를 설치하고 KED_TE_INTERACTIVE를 그 절대 경로로 지정한다. `dotnet test tests/Kl.Core.Tests -c Release --no-build --filter FullyQualifiedName~InstalledEditorReturnsSavedMargin` 실행 중 여백을 바꿔 저장하고 창을 닫는다.

Workbench 검증용 bundle의 templates/<id>/0.7.2에는 설치본의 template 내용을, tools/<도구 ID>/0.0.0에는 Director·Tools·Assets의 Release 실행 폴더와 로컬 release.json을 둔다. Tools에는 CLI와 St.App을 함께 둔다. Director 의존성은 위 인계 사항을 확인한다. 이 검사는 임시 루트로 복사한 실행 파일을 사용한다.

```powershell
$env:KWB_TEST_BUNDLE=(Resolve-Path artifacts/R03/bundle).Path
$env:KWB_TEST_EXE=(Resolve-Path artifacts/R03/bundle/workbench/KedWorkbench.exe).Path
foreach ($id in 'ked-template-classic','ked-template-cycle') {
    $env:KWB_TEST_TEMPLATE=$id
    dotnet test tests/Kl.App.Tests -c Release --no-build --filter FullyQualifiedName~RemoteWorkbenchTests
}
```

최종 검증 자료는 Launcher의 artifacts 아래 Classic `L09-e0c83513cfd242da99b1944949fc30ee`, Cycle `L09-d1134d5fc2c548fb8c74871db07b5c55`에 남겼다. ZIP 크기는 각각 Starter와 견본 순으로 Classic 98,659,326 및 99,186,876바이트, Cycle 102,794,448 및 102,980,096바이트다.

구현 커밋은 `271ff8cac342ad019e2f2c6790b0d4a3a286cd7e` · L09-R03-4 Launcher의 자료 키와 배포 판독을 공통 규격으로 전환한다. 보고서 커밋은 `git log -1 -- docs/L09-R03-4-REPORT.ko.md`로 확인한다.
