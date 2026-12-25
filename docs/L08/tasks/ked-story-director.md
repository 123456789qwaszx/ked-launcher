# ked-story-director · 1차

[공통 지시](../README.md)와 [A](../A-PROJECT.ko.md), [B](../B-CONTRACTS.ko.md), [C](../C-TESTS.ko.md)를 읽고 이 저장소 범위만 진행한다. 현재 dev의 변경과 진입점을 먼저 대조한다. 공통 견본은 임시 복사본에서만 수정한다.

## 조사 시작점

KedProject.cs, WorkspaceSave.cs, ExportDestinations.cs, ExportDelivery.cs

## 구현 범위

story/project.vnproject.json과 chapters/만 열고 명시적 최초 생성과 안전 저장 사본에 같은 검사를 적용한다. 외부 출력 대상 설정을 제거한다. 원고 순서로 목차·진행·대사 층을 내보내고 연출 유무에 따라 최종 Yarn 소유권을 넘긴다.

## 완료 조건

empty 조회 시 무변경과 최초 작성, dialogue 저장·재열기, classic의 z_depart 시작과 연출 보존, cycle 8개 챕터 내보내기. 실패를 주입해 원본과 직전 출력 보존 확인.

기존 저장소 테스트와 해당 새 규격 회귀 테스트를 실행한다. 기존 Story 선택 경로·실행 별칭·자동 폴백이 남아 있는지 검색한다. Chapter·Episode·대사와 도구 이름까지 일괄 치환하지 않는다.

## 인계

Tools와 Workbench에 실제 출력 목록, 저장 요청 방식 및 종료 결과 전달. [결과 양식](../REPORT.ko.md)에 실측과 미검증 항목을 구분한다.
