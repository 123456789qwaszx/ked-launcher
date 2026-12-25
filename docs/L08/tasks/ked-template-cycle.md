# ked-template-cycle · 2차

[공통 지시](../README.md)와 [A](../A-PROJECT.ko.md), [B](../B-CONTRACTS.ko.md), [C](../C-TESTS.ko.md)를 읽고 이 저장소 범위만 진행한다. 현재 dev의 변경과 진입점을 먼저 대조한다. 공통 견본은 임시 복사본에서만 수정한다.

## 조사 시작점

CycleBootstrap.Project.cs, CycleBootstrap.Request.cs, 일정 판독·회차 복원과 견본

## 구현 범위

고정 Story 이름 검사를 제거한다. schedule 기능과 game/cycle/schedule.json을 연결한다. 일정의 ChapterId로 진입한다. 실제 시작 자료와 견본을 바꾸고 Windows Player를 다시 빌드한다.

## 완료 조건

cycle 일정 9개 참조 검사와 누락 챕터 거부. 실제 견본에서 날짜·일정·회차 저장 복원 및 미리보기 후 상태 유지 확인. 지원하지 않는 previewStart를 선언하지 않는다.

기존 저장소 테스트와 해당 새 규격 회귀 테스트를 실행한다. 기존 Story 선택 경로·실행 별칭·자동 폴백이 남아 있는지 검색한다. Chapter·Episode·대사와 도구 이름까지 일괄 치환하지 않는다.

## 인계

Launcher에 패키지 경로·버전·지문과 일정 검사 결과 전달. [결과 양식](../REPORT.ko.md)에 실측과 미검증 항목을 구분한다.
