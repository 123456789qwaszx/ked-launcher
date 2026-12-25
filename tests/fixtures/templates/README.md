# L03 소비자 공통 벡터

classic과 cycle의 ked-template.json은 정상 명세이고 selection.json은 해당 manifest 바이트에 고정한 선택 예다. 디렉터리 자체를 설치하지 않는다. 두 예의 ID는 시험 상수다. 서로 다른 실제 작품에는 각각 새 UUID를 발급한다.

시험 임시 폴더의 루트에 manifest를 그대로 놓고 content를 sample-project와 Starter로 각각 복사한다. 다음 파일은 UTF-8 BOM 없이 표의 바이트로 시험 시점에만 만든다. 개행은 Notices.txt 마지막 LF 하나뿐이다.

| 상대 경로 | 내용 |
|---|---|
| Player/KedPlayer.exe | test-player |
| Player/UnityPlayer.dll | unity |
| Player/GameAssembly.dll | il2cpp |
| Player/KedPlayer_Data/globalgamemanagers | classic 또는 cycle |
| Player/Notices.txt | Test only 뒤 LF |

invalid-path.json과 invalid-selection.json은 거절해야 한다. 실제 게임 및 Director에서 열 수 있는 완성 원고가 아니다. 그래프 참조와 Launcher 복사·배포 경계만 검사한다. 실행 파일명과 바이트가 일치해도 제품별 데이터와 manifest 지문은 달라야 한다.
