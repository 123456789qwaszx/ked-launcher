# Workbench 중심의 편집과 동기화

이 문서가 KED-STUDIO-PLAN의 저장·재생·잠금 정책을 대체한다. 기존 파일 형식과 전문 편집기의 독립 편집은 유지한다. 이번 작업에서 Player의 자동 갱신 정책은 변경하지 않는다.

## 저장소별 순서와 통과 기준

| 단계 | 저장소 | 변경 및 검증 |
|---|---|---|
| 1. 재생 권한 정리 | ked-story-director, ked-story-tools, ked-workbench | 두 앱의 단축키와 실행·요청·실시간 Player 통신, st play와 Workbench의 수신 경로를 제거한다. 내부 타이밍 재생, 독립 편집과 Workbench의 줄 재생을 유지한다. 각 앱과 CLI의 회귀 검사를 실행한다. |
| 2. 원본 갱신과 편집권 | ked-story-director, ked-story-tools, ked-workbench | 잠금 도중 읽기 전용으로 변경 범위를 확인한 뒤 연결된 모든 도구가 최신 원본을 확인해야 잠금을 해제한다. 변경 없는 종료, 연출만 변경, 같은 크기·시각의 변경, 부분 실패와 재시도, 비정상 종료를 검사한다. |
| 3. 연출 자동 합성 | ked-story-tools, ked-workbench | 확정한 연출의 추가·삭제·이동·실행 취소를 감지하고 Studio가 검증된 사본을 합성한다. 미합성 작품을 다시 열어도 복구하고 외부 원고·출력 변경과 구분한다. Director의 작성 중 입력과 원고를 보호한다. |
| 4. 실시간 완본 | ked-story-director, ked-story-tools, ked-workbench | 미저장 대사와 유효한 편집 중 연출을 화면에 표시하고 원본에는 저장하지 않는다. 취소·저장·연결 종료 시 표시를 정리한다. 같은 줄의 대사와 연출을 조합하고 작업 위치를 보존한다. |
| 5. 편집 화면 | ked-workbench, ked-story-director, ked-story-tools | 직접 편집, 저장, 편집 완료와 반영 실패 복구를 구분한다. 잠금 중 열람·탐색·복사를 허용하고 쓰기는 차단한다. 검색, 선택, 편집 위치와 소재 사용처를 확인한다. |
| 6. 통합 인계 | ked-launcher, ked-workbench | 미합성 상태에서 연 작품도 복구 후 사용할 수 있게 한다. 호환 프로그램을 따로 묶고 Classic과 Cycle 사본에서 검증한 뒤 Workbench 커밋과 배포 정보를 고정한다. |

각 단계에서 관련 저장소의 검사와 변경 파일 검토 후 로컬 커밋한다. 사용 중인 프로젝트, 기존 설치본과 프리뷰는 교체하지 않는다.

## 편집 계약

- Director가 원고·구조를, Story Tools가 연출을 소유한다. Workbench는 LineId로 두 원본을 합성하고 전체 대본을 표시한다. 선택 위치 전달은 재생 요청을 만들지 않는다.
- 입력 중 화면과 저장된 작품을 구분한다. Director의 Ctrl+S와 연출 조작 확정은 독립적이다. 잘못된 입력이나 충돌은 마지막 정상 결과와 초안을 보존하고 원인을 표시한다.
- 완본 Ctrl+S는 검증 후 저장하며 편집권을 유지한다. 편집 완료 시 남은 내용을 처리하고 원본을 먼저 읽힌다. 닫힌 도구는 다음에 열 때 저장된 원본을 읽는다. 새로 읽은 내용은 사용자 입력으로 재전송하지 않는다.
- ked-story-assets는 사용처 갱신과 잠금 회귀 검증 대상이다. ked-template-classic과 ked-template-cycle은 게임용 결과를 점검한다. ked-presentation-runtime의 자동 갱신, ked-progression-runtime, ked-command-executor, ked-template-editor와 UIPresentationFlow에는 이번 편집 정책을 추가하지 않는다.
