# ked-story-assets · 2차

[공통 지시](../README.md)와 [A](../A-PROJECT.ko.md), [B](../B-CONTRACTS.ko.md), [C](../C-TESTS.ko.md)를 읽고 이 저장소 범위만 진행한다. 현재 dev의 변경과 진입점을 먼저 대조한다. 공통 견본은 임시 복사본에서만 수정한다.

## 조사 시작점

AssetLibrary.cs, AssetUsage.cs, AssetRemoval.cs, MainWindow.Check.cs

## 구현 범위

루트 기준 변경 감지와 Tools 사용처 CLI를 연결한다. 장면·파일·줄 위치로 안내한다. 검사 실패를 미사용으로 해석하지 않는다.

## 완료 조건

classic 복사본에 실제 참조 자료와 미사용 자료를 추가한다. 사용 중 삭제 경고, CLI 장애 시 보호, 연출 도구 열기와 두 작품 간 캐시 분리를 확인한다.

기존 저장소 테스트와 해당 새 규격 회귀 테스트를 실행한다. 기존 Story 선택 경로·실행 별칭·자동 폴백이 남아 있는지 검색한다. Chapter·Episode·대사와 도구 이름까지 일괄 치환하지 않는다.

## 인계

Workbench에 사용처 검사 결과와 누락 도구 처리 전달. [결과 양식](../REPORT.ko.md)에 실측과 미검증 항목을 구분한다.
