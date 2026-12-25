# ked-motion-tool-characterRig · 2차

[공통 지시](../README.md)와 [A](../A-PROJECT.ko.md), [B](../B-CONTRACTS.ko.md), [C](../C-TESTS.ko.md)를 읽고 이 저장소 범위만 진행한다. 현재 dev의 변경과 진입점을 먼저 대조한다. 공통 견본은 임시 복사본에서만 수정한다.

## 조사 시작점

ProjectFolder.cs와 샷 모션 내보내기

## 구현 범위

story/shots의 장면 저작본을 game/script의 해당 motions.json으로 출력한다. 공용 motions/와 game/motions.json 경로는 유지한다.

## 완료 조건

classic 사본에 샷 1개와 공용 모션 1개를 추가한다. 각각 저장·재열기 후 다른 모션과 Yarn이 그대로인지 확인한다. 상위 경로 출력을 거부한다.

기존 저장소 테스트와 해당 새 규격 회귀 테스트를 실행한다. 기존 Story 선택 경로·실행 별칭·자동 폴백이 남아 있는지 검색한다. Chapter·Episode·대사와 도구 이름까지 일괄 치환하지 않는다.

## 인계

Tools와 Runtime에 실제 출력 파일명 및 키 예 전달. [결과 양식](../REPORT.ko.md)에 실측과 미검증 항목을 구분한다.
