# ked-presentation-runtime · 1차

[공통 지시](../README.md)와 [A](../A-PROJECT.ko.md), [B](../B-CONTRACTS.ko.md), [C](../C-TESTS.ko.md)를 읽고 이 저장소 범위만 진행한다. 현재 dev의 변경과 진입점을 먼저 대조한다. 공통 견본은 임시 복사본에서만 수정한다.

## 조사 시작점

TemplateLaunch.cs, StudioDisplay.cs, scripts/template_bundle.py

## 구현 범위

명세·인수·기능·배포 구분과 목차 판독을 공통화한다. 화면 응답에서 Story를 제거한다. 패키징은 명시적 기능을 사용하고 임시 작품으로 Starter와 견본을 검사한다.

## 완료 조건

CLI 17건과 표시 9건을 실제 구현에 연결한다. 원고 제거 후 재생, 잘못된 버전과 일정 참조 거부, 세이브 분리, 제작 전용 통신 차단을 확인한다.

기존 저장소 테스트와 해당 새 규격 회귀 테스트를 실행한다. 기존 Story 선택 경로·실행 별칭·자동 폴백이 남아 있는지 검색한다. Chapter·Episode·대사와 도구 이름까지 일괄 치환하지 않는다.

## 인계

두 Unity 템플릿에 로컬 패키지 버전과 빌드·패키징 명령 전달. [결과 양식](../REPORT.ko.md)에 실측과 미검증 항목을 구분한다.
