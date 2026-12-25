# ked-story-tools · 1차

[공통 지시](../README.md)와 [A](../A-PROJECT.ko.md), [B](../B-CONTRACTS.ko.md), [C](../C-TESTS.ko.md)를 읽고 이 저장소 범위만 진행한다. 현재 dev의 변경과 진입점을 먼저 대조한다. 공통 견본은 임시 복사본에서만 수정한다.

## 조사 시작점

ProjectFolder.cs, StoryLink.cs, ComposeFolder.cs, ScriptAssets.cs, StCli.Assets.cs

## 구현 범위

staging과 exported/yarn을 읽고 game/script로 합성한다. CLI와 UI가 동일한 루트 검사를 사용한다. 사용처 계산은 유효한 재생 대상을 기준으로 한다.

## 완료 조건

classic에서 z_depart의 명령 2개와 a_arrive의 대사 보존, 원고 대사만 고쳐 재합성, 없는 줄 참조·외부 변경 거부. 연출을 모두 제거하면 Director로 반환. dialogue에 빈 staging을 만들어도 합성하지 않는다.

기존 저장소 테스트와 해당 새 규격 회귀 테스트를 실행한다. 기존 Story 선택 경로·실행 별칭·자동 폴백이 남아 있는지 검색한다. Chapter·Episode·대사와 도구 이름까지 일괄 치환하지 않는다.

## 인계

Director와 Assets에 합성 기록 및 사용처 CLI 결과 전달. [결과 양식](../REPORT.ko.md)에 실측과 미검증 항목을 구분한다.
