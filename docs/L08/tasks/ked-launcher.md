# ked-launcher · 3차

[공통 지시](../README.md)와 [A](../A-PROJECT.ko.md), [B](../B-CONTRACTS.ko.md), [C](../C-TESTS.ko.md)를 읽고 이 저장소 범위만 진행한다. 현재 dev의 변경과 진입점을 먼저 대조한다. 공통 견본은 임시 복사본에서만 수정한다.

## 조사 시작점

Kl.Core/KedProject.cs, LauncherState.cs, TemplatePackage.cs, LauncherSession.* 및 Workbench 계약, StorySync.cs, ReadingChannel.cs, Kl.App, KedStart

## 구현 범위

생성·견본·사본·보관함·배정 경로를 단일화한다. Story 선택·비교·검색을 제거하고 프로젝트 목록과 최초 원고 작성은 유지한다. 확정본·설치 복구·세션 v2·실행·검사·배포를 연결한다. Workbench 고정 버전과 지문을 갱신한다.

## 완료 조건

새 작품·사본 ID 분리와 이름 변경·템플릿 적용 시 ID 유지, 기존 원고 덮어쓰기 차단, 통합 편집 및 패키지 복구 확인. ZIP에 저작본이 없고 별도 환경에서 저장·재시작·불러오기가 되는지 확인한다.

기존 저장소 테스트와 해당 새 규격 회귀 테스트를 실행한다. 기존 Story 선택 경로·실행 별칭·자동 폴백이 남아 있는지 검색한다. Chapter·Episode·대사와 도구 이름까지 일괄 치환하지 않는다.

## 인계

마지막 통합 검증 담당. 두 실물 패키지와 Workbench의 버전·지문 및 배포 검사 결과 기록. [결과 양식](../REPORT.ko.md)에 실측과 미검증 항목을 구분한다.
