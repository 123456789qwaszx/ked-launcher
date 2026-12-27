# ked-presentation-runtime · 1차

README와 A~C를 읽고 현재 dev의 변경 사항부터 확인한다. 담당 Codex는 이 저장소에서만 작업하고 검증 후 자신이 담당한 변경 사항만 직접 커밋한다. 커밋 권한이 없는 경우에만 사유를 설명하고 사용자에게 커밋을 요청한다.

## 조사 시작점

ProjectPictures.cs, ProjectSounds.cs, PortraitResolver.cs, AudioCommandFactory.cs, PortraitKeyNormalizer

## 작업 범위

Unity에서 동일 DLL을 참조한다. 이미지와 소리 스캔에 실제 대소문자를 보존한다. Resolve가 인덱스를 사용하도록 하고 기존 audio/ 보정과 중복 키 선착순 처리를 없앤다. 재스캔과 캐시 무효화에도 같은 규칙을 적용한다.

## 완료 조건

EditMode와 Player에서 두 room 배경과 bell.wav를 확인한다. 1과 01이 같은 파일을 찾는다. 충돌 시 로그에 두 경로를 남긴다. 재스캔 전후 잘못된 이전 파일이 재사용되지 않는다.

기존 테스트와 새 규격 회귀 테스트를 실행하고 REPORT 양식으로 증거와 미실행 사유, 후속 저장소에 전달할 파일 및 재현 명령을 남긴다. 다른 저장소의 선행 산출물이 없으면 공통 견본으로 가능한 범위까지 진행하고 실물 검증을 구분한다.
