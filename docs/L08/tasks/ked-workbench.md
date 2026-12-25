# ked-workbench · 3차

[공통 지시](../README.md)와 [A](../A-PROJECT.ko.md), [B](../B-CONTRACTS.ko.md), [C](../C-TESTS.ko.md)를 읽고 이 저장소 범위만 진행한다. 현재 dev의 변경과 진입점을 먼저 대조한다. 공통 견본은 임시 복사본에서만 수정한다.

## 조사 시작점

Kwb.Protocol/Contract.cs, KedProject.cs, EditorTarget.cs, Playback.cs, WorkspaceSave.cs, StorySync.cs, ReadingChannel.cs, CompanionWindow

## 구현 범위

Launcher와 v2 시작 및 양방향 명령을 대조한다. 한 세션이 도구와 Player를 제어한다. 저장·합성 직렬화, 미저장 전환, 응답 무효화, 누락 도구 복구를 처리한다.

## 완료 조건

세션 파일 만료·재사용·변조 거부, dialogue→classic 전환 중 demo_001 지연 응답 거부, 중복 실행 방지, 합성 실패 후 복구, Player 없이 편집 확인.

기존 저장소 테스트와 해당 새 규격 회귀 테스트를 실행한다. 기존 Story 선택 경로·실행 별칭·자동 폴백이 남아 있는지 검색한다. Chapter·Episode·대사와 도구 이름까지 일괄 치환하지 않는다.

## 인계

Launcher에 양방향 메시지 예, 재패키징한 Workbench 버전과 해시 전달. [결과 양식](../REPORT.ko.md)에 실측과 미검증 항목을 구분한다.
