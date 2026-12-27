# B · R03-4 목표 계약

현행 st-assets/2는 아직 이 계약을 구현하지 않았다. 테스트 입력과 응답 형태는 fixtures의 JSON을 사용한다.

## Tools → Assets, Launcher

- 명령은 `st assets <제작 프로젝트 루트> --json`이다. stdout에 UTF-8 JSON 한 건, 진단은 stderr에 쓴다. 정상은 종료 0이다. JSON 파손, 판독 오류, 0 이외 종료, 계약·작품·지문 불일치는 검사 실패다.
- format은 st-assets/3이다. project는 정규 절대 경로, projectId는 ked-project.json의 projectId, scripts는 읽은 Yarn 수다. 예시의 project와 projectId는 시험용이다. 실제 경로와 ID로 대체한다.
- fingerprint는 game/script/index.json 및 목차가 지정한 진행 파일과 Yarn의 지문이다. 프로젝트 상대 경로를 /로 통일하고 대소문자를 유지해 Ordinal로 중복 제거·정렬한다. 각 행은 경로, 탭, 파일 바이트 SHA-256 소문자 64자리, LF 순서다. 전체를 UTF-8 무 BOM으로 인코딩한 뒤 SHA-256 소문자 64자리로 쓴다. 읽기 전후 불일치는 실패다.
- uses는 원문 순이다. catalog와 name은 기존 명령의 역할과 입력을 유지한다. resolved는 종류 kind와 정규 key의 쌍이다. pose, character 등 단독으로 그림을 결정하지 못하는 참조는 resolved를 null로 두고 character, pose, line, scene, file, command를 보존한다. 누락한 선택 인수는 null을 허용한다. 모션·이모지 정의는 별도 목록에서 확장한다. 참조를 확정하지 못하면 미사용 판정을 보류한다.
- problems는 file과 why를 가진 배열이다. 읽기 실패를 빈 사용처 성공으로 바꾸지 않는다. 실제 파일 누락은 판독이 성공해도 각 소비자가 인덱스로 검사한다.

## 템플릿 → 검사기

제작 프로젝트 game/template-assets.json에 ked-template-assets/1을 제공한다. templateId는 프로젝트가 고정한 템플릿 ID와 같아야 한다. assets는 kind와 key 쌍의 배열이다. 동적으로 쓰는 모든 후보를 포함한다. UI 전용 파일은 기존 UI 명세에서 수집한다. 선언이 없는 경우와 명시적 빈 배열을 구분한다. 미선언, 중복 키, 인덱스 누락 시 출시 검사와 미사용 확정을 중단한다.

## Launcher 보관함 제목

library/titles/<패키지 ID>.txt에 개인 표시 이름을 UTF-8로 저장한다. 공백을 포함한 1~80자, 줄바꿈 제외. 제목은 프로젝트 내부 경로나 크레디트로 내보내지 않는다. 출처 제목을 별도 보존한다. 제목이 없거나 손상되면 출처 제목, 원고와 ID 앞 8자리 순으로 표시한다.
