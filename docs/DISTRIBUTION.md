# Windows 작품 내보내기

## 런처에서 검사하기

프로젝트 목록에서 작품을 선택하고 **검사 및 배포…**를 연다. 프로젝트에 고정된 템플릿과 하나의 재생본을 검사한다.

- 원고가 있으면 먼저 대사 출력, 연출 초안, 재생 파일, 자료 배정을 확인한다. 미리보기 가능 여부와 배포 가능 여부는 따로 판정한다. **Windows ZIP 배포…**를 눌러 실제 포함 파일과 Player를 검사한다.
- 원고가 없으면 바로 배포 검사로 들어간다. 재생 데이터가 없거나 필수 파일이 빠지면 ZIP을 저장할 수 없다.
- **프로젝트 검사**로 돌아가거나 같은 런처에서 같은 작품을 다시 열면 입력한 이름과 추가 에셋 선택을 유지한다. 배포 검사를 다시 할 때마다 포함 파일과 이용 조건을 새로 확인한다.

## 자료 키와 템플릿 선언

- 명령에는 자료 종류 폴더 아래의 전체 키를 쓴다. `assets/backgrounds/School/Room.PNG`는 `school/room`, `assets/audio/night/Bell.wav`는 `night/bell`이다. ZIP은 원래 경로와 대소문자를 보존한다. 표정 `1.png`와 `01.png`는 같은 키라서 한 폴더에 함께 둘 수 없다.
- Launcher에 동봉한 Story Tools 판독기가 합성된 대본을 읽는다. 대본을 수정한 뒤에는 다시 합성한다. `audio/` 접두사를 붙인 구형 명령은 원본 연출에서 수정한다.
- `game/template-assets.json`은 템플릿 고유 참조를 선언한다. 고유 참조가 없어도 명시적인 빈 배열이 필요하다. 이모지의 기본 그림과 애니메이션의 모든 그림, 대화 화면의 현재 변경값과 선택한 이미지를 별도로 확인한다. 편집기의 미리보기나 변경 이력만으로는 배포 대상이 되지 않는다.

## 만드는 사람

1. 시나리오와 연출을 저장하고 합성한 다음 게임에서 마지막 결과를 확인한다.
2. **검사 및 배포…**에서 작품 이름을 입력한다. 파일명으로 쓸 수 있는 80자 이내의 이름을 사용한다. 프로젝트의 원래 이름과 ID는 유지된다.
3. 정적 참조로 찾지 못하는 자료가 있으면 추가 에셋 포함을 선택한다. 포함 파일과 이용 조건을 검토하고, 출처가 빠진 자료와 창작자 표기 및 개인정보를 확인한다.
4. 확인란을 선택하고 **ZIP 저장 위치…**로 프로젝트 밖의 폴더를 지정한다. 기존 ZIP은 덮어쓰지 않는다. 압축 중에는 **압축 취소**를 사용할 수 있다.

## 감상하는 사람

압축을 쓰기 가능한 짧은 경로(예: `C:\Games\작품`)에 모두 풀고 최상단의 작품 이름과 같은 실행 파일을 연다. Player 폴더, Content 폴더, start.json을 함께 유지한다. 창작자와 이용 조건은 Credits.txt와 Player/Notices.txt에서 확인한다.

## 무엇을 묶는가

- [시작 명세](L08/examples/start.json)는 `ked-start/3`이다. 배포마다 새 edition을 발급하고 Player 파일 이름과 SHA-256을 기록한다. 시작 프로그램은 지문과 배포 표시를 확인하고 `--project <Content/edition의 절대 경로> --ked-launch distributionHome`으로 실행한다.
- [작품 명세](L08/examples/distribution.json)는 `Content/<edition>/ked-project.json`에 둔다. `ked-project/2`의 projectId와 template을 유지하고, 배포 이름과 `distribution: true`를 기록한다. 제작용 런처에서 이 폴더를 열 수 없다.
- 템플릿 명세에 등록된 Player 파일, `game/script/index.json`, 진행 JSON, 합성된 Yarn, 필요한 모션과 에셋을 포함한다. Cycle은 일정과 연결된 챕터도 확인한다. 대본과 재생 자료는 추출할 수 있다.
- `story/`, 편집용 원본, `.ked/`, 보관함과 세이브는 제외한다. 사용한 자료의 출처와 이용 조건을 `ked-sources.json`에서 찾아 Credits.txt에 기록한다.
- 배포 게임의 저장 위치는 projectId, templateId, saveVersion으로 구분한다. 작품 이름, 경로, edition은 저장 키에 들어가지 않는다. 제작용 저장과 감상용 저장은 분리한다. 저장한 에피소드나 게임 상태가 바뀌면 복원이 불가능할 수 있다.

## 점검 범위

- 목차와 실제 진행 파일, 시작 챕터와 에피소드, 분기 연결, Yarn 제목, jump와 detour의 정적 대상, 줄 ID 중복, 리소스와 템플릿 지문을 검사한다. 조건식에 따른 모든 경로나 동적 참조는 실제 게임에서 확인한다.
- 참조 파일이 없으면 키를 복사하고 **리소스 열기**로 이동한다. 복구 후 프로젝트에서 **검사 및 배포…**를 다시 연다.
- 검토 후 원고나 포함 파일이 바뀌면 새로 검사한다. 임시 ZIP에 파일을 쓰면서 SHA-256을 재검사하고 성공한 경우에만 최종 이름으로 바꾼다. 지문 대조는 실행 파일 서명이나 배포 후 위변조 방지 수단이 아니다.

## 빌드와 별도 PC 확인

런처 폴더에 export/KedStart.exe가 있어야 한다. 릴리스 워크플로에서 함께 만든다. 수동 빌드 시 아래 명령의 출력 위치를 런처 옆으로 지정한다.

```powershell
dotnet publish src/Kl.Start/Kl.Start.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:PublishTrimmed=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish/export
```

별도 PC에서 압축 해제, 홈 진입, 저장 후 재시작과 불러오기, 동일 작품 재배포 시 저장 유지, 다른 프로젝트 사본과의 저장 분리를 확인한다. Player 등록 경고가 표시되는 경우 제작 PC의 기존 Player 연결이 바뀌지 않는지도 확인한다.
