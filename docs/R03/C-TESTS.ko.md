# C · 검증 절차

## 1. 공통 검사

전달 ZIP을 풀고 R03 폴더에서 PowerShell 7로 실행한다.

```powershell
pwsh -NoProfile -File ./Test-R03.ps1
```

저장소의 docs/R03만 사용하는 경우에는 공통 모듈을 빌드한 뒤 다음 예처럼 DLL을 지정한다. 매번 새 PowerShell 프로세스를 사용한다.

```powershell
dotnet build ../../../ked-story-tools/src/Ked.AssetKeys -c Release
pwsh -NoProfile -File ./Test-R03.ps1 -Dll ../../../ked-story-tools/src/Ked.AssetKeys/bin/Release/netstandard2.1/Ked.AssetKeys.dll
```

정상 8, 거부 10, 충돌 3, 지시서 10과 DLL 지문을 확인한다. fixtures/keys.json은 종류, 프로젝트 상대 경로, 정규 키 순이다. 오류 행은 종류와 입력, 충돌 행은 종류와 두 경로다. 이 검사는 공통 DLL과 예시 키만 확인한다. usage.json의 0 지문은 실제 프로젝트에서 거부해야 한다.

## 2. 개별 저장소 자동 검사

각 저장소에서 같은 JSON을 읽어 실제 스캐너·출력·진단을 시험한다. 하위 폴더에 같은 이름의 서로 다른 파일을 만든다. 충돌 쌍은 정상 사례와 격리하고 대소문자만 다른 파일을 만들 수 없는 디스크에서는 메모리로 검사한다. 필수 검사는 tasks의 각 완료 조건을 따른다.

## 3. 실물 연동

- Classic 및 Cycle의 새 프로젝트와 견본 사본을 별도 폴더에 만든다. 8개 경로에 유효한 PNG와 WAV를 둔다. school과 night는 서로 다른 이미지로 구분한다. 대본에는 bg_spawn bg school/room, bg_sprite bg night/room, bgm summer 0.5s, cast s1 mina a 1을 각각 유효한 장면에 넣고 합성한다.
- 실제 st assets 응답을 수집한다. 기존 세션의 응답을 다른 프로젝트에 전달하거나 합성본을 변경하면 거부해야 한다. Cycle의 대본 외 참조가 미사용으로 분류되지 않아야 한다.
- 도구에서 그림을 교체하고 미리보기, 재시작, ZIP 압축 해제 후 Player에서 같은 자료가 재생되는지 확인한다. 원본 패키지의 SHA-256을 전후 대조한다.
- 별도 사본에서 파일 하나 제거, 중복 표정 추가, 구식 오디오 키 입력을 각각 재현한다. 잘못된 파일명을 추측하지 않고 배포를 중지해야 한다. 복구 후 정상 상태를 재검사한다.
