# L09-R03-3 Launcher 원고 표시 이름 검증

2026-12-27 · dev 23fd9c4 · 적용 전 변경 없음 · Windows · .NET SDK 10.0.302 · PowerShell 7.6.9

원본 `C:\workspace\Launcher-R03.patch`를 보존했다. 적용 전 `git apply --check`와 적용 후 `git apply --reverse --check`가 통과했다. 공통 자료는 R03 README에 따라 중복 커밋하지 않는다.

## 결과

|항목|입력 및 기대 동작|결과|
|---|---|---|
|Release 빌드|KedLauncher.sln|성공, 경고 0개, 오류 0개|
|전체 테스트|Core 및 App|Core 434개, App 83개 통과. 실패 0개, 건너뜀 3개|
|공통 규격|Ked.AssetKeys Release DLL과 R03 fixtures|정상 8건, 거부 10건, 충돌 3건, 지시서 10개 통과|
|보관함|StoryTitlesPersistWithoutChangingIdentity|서로 다른 원고 A와 B를 새 세션에서 조회했다. 공백 이름 거부 후 동명으로 변경하고 A를 조합해 본문을 확인했다.|
|화면|StoryTitleSearchRenameAndAssembly|헤드리스 UI에서 원고 한 편을 검색하고 이름을 변경한 뒤 조합 목록에서 확인했다.|
|출처|StoryTitleDoesNotReplaceAttribution|개인 제목 변경 후에도 출처 정보와 항목이 유지됐다.|

## 재현

Launcher 루트에서 실행한다. 공통 검사는 패치의 docs/R03 자료와 인접 Tools 저장소의 기존 Release DLL을 사용했다.

```powershell
dotnet build KedLauncher.sln -c Release
dotnet test KedLauncher.sln -c Release --no-build
pwsh -NoProfile -File docs/R03/Test-R03.ps1 -Dll ../ked-story-tools/src/Ked.AssetKeys/bin/Release/netstandard2.1/Ked.AssetKeys.dll
```

DLL SHA-256 `DDDF8B7461A3942EADA58F76D7F54BA0BA4B3AD30D648BF899905B12FFE33D38`

## 인계와 미실행 범위

- Core의 ContentImport, LauncherSession.Library, LauncherSession.StoryTitles가 개인 제목을 library/titles 아래 패키지 ID별로 저장한다. App의 ContentRegistration, MainWindow.Library, MainWindow.Studio가 등록과 검색, 이름 변경, 조합 표시를 담당한다. 관련 테스트는 ContentImportTests, MarketTests, ManagerTests에 있다.
- 실물 Classic 패키지 환경, 별도 설치한 편집기와 수동 저장, Workbench 실행 파일과 Classic 번들이 필요한 테스트 3개는 실행 조건을 충족하지 않아 건너뛰었다.
- 동명 원고 두 편을 실제 앱 재시작 후 검색하고 조합하는 전체 흐름은 수동 검증하지 않았다. 위 자동 검사는 저장과 화면 동작을 나누어 확인했다.
- 중첩 PNG·WAV, 손상 패키지 배포 차단 및 Classic·Cycle ZIP 재실행은 R03-4 전환 시 별도 검증한다.
