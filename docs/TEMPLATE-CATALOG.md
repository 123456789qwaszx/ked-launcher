# 템플릿 탐색 정보

## 런처에 템플릿 동봉하기

현재 런처는 실행 파일 옆의 `template-feed/`에서 원본을 읽습니다. 일반 도구의 업데이트 설정과 독립적이며 템플릿을 찾으러 GitHub에 접속하지 않습니다. 사용자가 카탈로그에서 **추가**를 누르거나 동봉 템플릿으로 새 프로젝트를 만들면 ZIP과 명세의 지문, 템플릿 ID와 버전, 호환성, 내부 파일을 확인하고 `templates/<id>/<버전>/`에 설치합니다. **제거**는 해당 설치본만 지웁니다. 원본과 작품은 유지되며 기존 작품을 다시 실행하려면 같은 버전과 지문의 패키지가 필요합니다.

배포 전에는 Classic과 Cycle을 함께 넣은 폴더의 절대 경로를 `KL_TEST_TEMPLATE_FEED` 환경 변수로 지정하고 `dotnet test tests/Kl.App.Tests -c Release --filter FullyQualifiedName~BundledProjectOnFirstUse`를 실행하세요. 임시 런처 폴더에서 각 템플릿의 동봉 상태와 설치 상태 모두 기본 자료로 프로젝트를 생성하고 작업 공간 열기를 시도하는지 확인합니다.

1. 빌드 전에 `artifacts/template-feed/ked-template-classic/v0.7.2/`처럼 템플릿 ID와 버전별 폴더를 만듭니다. 버전 폴더에 아래 세 파일을 넣습니다.
2. 새 종류라면 `artifacts/template-feed/<id>/catalog.json`에 아래 예시의 `catalog` 객체 안쪽 내용만 저장합니다. 추가 전에도 스크린샷을 보여주려면 같은 위치에 `screenshots/`를 둡니다. 추가 후에는 ZIP 내부의 설명과 이미지를 사용합니다. Classic과 Cycle은 기본 설명이 있으며 패키지가 없으면 **준비 중**으로 표시됩니다.
3. 다른 견본과 분리할 때는 `-p:TemplateFeed=<전용 폴더 절대 경로>`로 원본 폴더를 지정할 수 있습니다. 빌드 및 publish 시 이 폴더가 출력의 `template-feed/`로 복사됩니다. 이 자료는 Git 추적 대상에서 제외되므로 새 PC나 CI에서 빌드할 때도 별도로 준비합니다. 배포할 때는 빈 출력 폴더를 사용하고 원본을 함께 포함하세요.

| 버전 폴더에 넣는 파일 | 내용 |
|---|---|
| `release.json` | `ked-release/1` 형식. `tool`은 템플릿 ID, `version`은 v를 뺀 버전입니다. `packages.win-x64`에 ZIP 파일명, 실행 경로, ZIP의 SHA-256을 지정합니다. |
| `ked-template.sha256` | ZIP 루트에 든 `ked-template.json` 원본의 SHA-256을 64자리 16진수로 적습니다. |
| 템플릿 ZIP | 템플릿 명세와 명세가 가리키는 파일을 담습니다. |

여러 버전이 있으면 공급 파일이 갖춰진 가장 높은 버전부터 선택합니다. 기존 작품에 고정된 버전은 자동으로 변경하지 않습니다.

### Yuzu 동봉본 재현

Windows 릴리스는 v0.11.0의 Yuzu 1.2.0 ZIP을 사용합니다. 로컬에서는 릴리스에서 제공하는 `ked-template-yuzu-v1.2.0-win-x64.zip`을 받은 다음 PowerShell 7에서 아래 명령을 실행하세요. 새 출력 폴더를 지정합니다.

```powershell
./Prepare-Yuzu.ps1 -Source ./ked-template-yuzu-v1.2.0-win-x64.zip -Destination ./artifacts/yuzu-feed
dotnet publish src/Kl.App/Kl.App.csproj -c Release -r win-x64 -p:TemplateFeed="$(Resolve-Path ./artifacts/yuzu-feed)"
```

스크립트는 고정된 SHA-256을 확인한 뒤 ZIP에서 카탈로그, 미리보기와 명세 지문을 만듭니다. 전체 런처에는 Workbench와 KedStart도 필요하므로 정식 배포에는 `release.yml`을 사용하세요.

## 설치와 복구

- 폴더와 ZIP은 같은 절차로 검사합니다. `ked-template/2` 명세, `ked-launch/2` 실행 규격, 필수 Unity 파일, `Player/Notices.txt`, 파일별 SHA-256을 확인합니다.
- `Starter/`와 `sample-project/` 양쪽에서 원고와 챕터 목록, `game/script/index.json`과 진행 파일, Yarn 연결을 검사합니다. 일정 기능을 선언한 패키지에서는 일정의 챕터 참조도 확인합니다. 제작 프로젝트의 `ked-project.json`과 숨김 작업 기록은 패키지에서 제외합니다.
- 프로젝트에 기록된 버전과 명세 지문이 동봉본과 같으면 **설치 복구 → 동봉본으로 복구**를 사용할 수 있습니다. 직접 가져올 때도 프로젝트에 고정된 지문을 확인합니다. 같은 버전이 다른 지문으로 설치되어 있다면 해당 설치본을 사용하는 다른 작품을 확인한 뒤 먼저 제거하세요.
- 복구 중에는 검사한 임시 폴더와 이전 설치본을 교체합니다. 교체 도중 런처가 종료되면 다음 시작 때 설치 위치가 비어 있는 경우 이전 설치본을 되돌립니다. 프로젝트 원고와 확정한 화면 설정은 유지됩니다.

## 공급처 확장

`ITemplateSource`는 목록, 미리보기 이미지, 검증할 로컬 ZIP과 지문을 제공합니다. 현재 구현은 `BundledTemplateSource`입니다. 온라인 공급처를 추가할 때는 목록과 이미지는 로컬 캐시에서 읽고 `ResolveAsync`에서 필요한 ZIP을 준비할 수 있습니다. 설치 검증, 제거, 작품 연결은 기존 `LauncherSession`과 `TemplateStore`에서 처리합니다.

## 템플릿 설명

런처는 설치본의 `ked-template.json`에서 `catalog` 객체를 읽습니다. 목록에는 이름, 용도, 태그만 표시합니다. 행을 선택한 뒤 상세 설명을 읽고 설치된 버전을 고를 수 있습니다. 예시에서는 아래 객체를 기존 명세에 추가합니다.

```json
{
  "catalog": {
    "name": "Radio",
    "purpose": "청취자와의 대화로 방송을 진행하는 이야기",
    "tags": ["대화", "선택지"],
    "suitableFor": "방송 중 어떤 전화를 받을지 고르는 단편에 어울립니다.",
    "flow": "선택한 통화마다 다른 장면을 열고 방송실로 돌아옵니다.",
    "considerations": "날짜에 따라 편성표를 관리하려면 Cycle을 살펴보세요.",
    "editing": "대화창 그림, 본문 크기, 아래 여백",
    "screenshots": [
      { "title": "타이틀", "path": "Editor/screenshots/title.png" },
      { "title": "선택지", "path": "Editor/screenshots/choice.webp" }
    ]
  }
}
```

- `screenshots` 이외의 항목은 필수입니다. 앞뒤 공백, 제어 문자와 빈 값을 허용하지 않습니다. 이름은 48자, 용도는 96자, 각 설명은 320자, 편집 항목은 160자까지입니다. 태그는 한 개당 16자까지이고 대소문자 중복 없이 1~5개를 적습니다.
- 최상위 `name`은 견본 작품명입니다. `catalog.name`은 목록에 보일 템플릿 이름입니다. 두 이름은 다를 수 있습니다. 설명을 바꾸면 명세의 지문이 바뀌므로 이미 배포한 버전을 덮어쓰지 마세요.
- `templateId`는 `ked-template-radio`처럼 `ked-template-`에 영문 소문자와 숫자, 단일 하이픈으로 구성한 이름을 붙입니다. 마지막 하이픈은 허용하지 않으며 전체는 최대 64자입니다. Classic과 Cycle에는 기본 설명이 있어 `catalog`를 생략할 수 있습니다. 새 ID에는 설명을 포함해야 합니다.
- 동일 ID의 정상 설치본은 목록 한 줄로 묶습니다. 최신 버전의 소개를 표시하며, 상세에서 선택한 버전의 설명과 견본, 시작 자료를 사용합니다. 기존 프로젝트는 버전 관리에서 직접 바꾸기 전까지 원래 버전과 지문을 유지합니다.
- Classic의 기본 예시는 런처에 포함됩니다. 선택한 버전의 스크린샷이 있으면 그 목록이 우선합니다. 이미지가 없으면 빈 칸을 표시하지 않습니다. **견본 실행**은 설치된 패키지의 `sample-project/`를 임시로 복사해 실행합니다. 설치와 프로젝트 생성은 별도 단계입니다.
- 설명은 텍스트만 받습니다. 별도 스크립트나 실행 경로를 설정하지 않습니다. 일정 기능을 쓰는 템플릿은 `features`에 `schedule`을 선언합니다.

## 스크린샷 준비

실제 게임 화면을 표시할 순서대로 최대 12장 등록합니다. 제목은 32자 이내입니다. 설치 패키지는 `Editor/screenshots/` 바로 아래에 PNG, JPG 또는 WebP 파일을 장당 8 MiB 이하로 넣으세요. `files`에도 동일한 상대 경로와 SHA-256 값을 적어야 합니다. 설치 전 공급용 `catalog.json`에는 `screenshots/title.png`처럼 `screenshots/` 기준 경로를 씁니다. 외부 주소는 지원하지 않습니다. 이 파일들은 새 프로젝트에 복사되지 않습니다.
