# KED Studio · L08-4A~D 공통 개발 자료

2026-12-25 · 규격 1.0 · 구현 착수용

한 프로젝트는 하나의 게임과 하나의 원고를 소유한다. 원고는 루트의 `story/`, 재생본은 `game/script/`에 둔다. L08-3의 임시 경로 제안은 폐기한다. 구형 작품 마이그레이션과 호환 분기를 만들지 않는다.

| 구분 | 공통 기준 |
|---|---|
| A | [작품 구조·책임·저장과 배포](A-PROJECT.ko.md) |
| B | [JSON 스키마·실행·세션·출력 계약](B-CONTRACTS.ko.md) |
| C | [공통 견본·자동 검사·제품 검증 절차](C-TESTS.ko.md) · [검증 스크립트](Test-L08.ps1) |
| D | 아래 저장소별 작업 지시서와 [완료 보고 양식](REPORT.ko.md) |

## 각 Codex 채팅에 전달할 내용

> 현재 저장소의 dev에서 L08 공통 자료 README와 A~C, tasks 폴더의 현재 저장소 이름과 일치하는 지시서를 읽어 주십시오. 현재 코드와 로컬 변경을 먼저 확인하고, 담당 범위를 구현한 다음 기존 테스트와 새 규격 테스트를 실행해 주십시오. 자료 원본과 다른 저장소는 수정하지 마십시오. 공통 계약이 맞지 않으면 임의로 변형하지 말고 충돌 지점과 필요한 결정을 보고하십시오. REPORT 양식으로 변경 파일, 실행 증거, 미확인 사항과 다음 담당자에게 전달할 내용을 정리해 주십시오.

자료는 ked-launcher의 docs/L08 전체를 참조하거나 ZIP을 풀어 사용한다. 새 브랜치를 만들지 않는다. dev가 아니면 현재 작업을 보존하고 상태를 보고한다. 기존 로컬 변경을 섞지 않는다. 커밋은 담당 변경 단위로 구분하고 Git 쓰기가 제한되면 추천 커밋 메시지와 미커밋 상태를 기록한다. 개별 작업 중 릴리스하거나 고정 버전을 임의로 올리지 않는다.

## D · 작업 순서

| 차수 | 저장소별 지시서 | 다음 단계에 필요한 결과 |
|---|---|---|
| 1 | [ked-story-director](tasks/ked-story-director.md) | Tools와 Workbench에 실제 출력 목록, 저장 요청 방식 및 종료 결과 전달 |
| 1 | [ked-story-tools](tasks/ked-story-tools.md) | Director와 Assets에 합성 기록 및 사용처 CLI 결과 전달 |
| 1 | [ked-presentation-runtime](tasks/ked-presentation-runtime.md) | 두 Unity 템플릿에 로컬 패키지 버전과 빌드·패키징 명령 전달 |
| 2 | [ked-story-assets](tasks/ked-story-assets.md) | Workbench에 사용처 검사 결과와 누락 도구 처리 전달 |
| 2 | [ked-motion-tool-characterRig](tasks/ked-motion-tool-characterRig.md) | Tools와 Runtime에 실제 출력 파일명 및 키 예 전달 |
| 2 | [ked-template-classic](tasks/ked-template-classic.md) | Launcher에 패키지 경로·버전·지문과 지원 기능 전달 |
| 2 | [ked-template-cycle](tasks/ked-template-cycle.md) | Launcher에 패키지 경로·버전·지문과 일정 검사 결과 전달 |
| 3 | [ked-workbench](tasks/ked-workbench.md) | Launcher에 양방향 메시지 예, 재패키징한 Workbench 버전과 해시 전달 |
| 3 | [ked-launcher](tasks/ked-launcher.md) | 마지막 통합 검증 담당. 두 실물 패키지와 Workbench의 버전·지문 및 배포 검사 결과 기록 |
| 4 | [ked-template-editor](tasks/ked-template-editor.md) | 변경이 없어도 검증 결과 기록. 계약 불일치가 있으면 담당 저장소와 재현 입력 명시 |

1. Director, Tools, Runtime을 별도 채팅에서 동시에 시작한다. Director와 Tools는 같은 classic 복사본에서 순서대로 저장·합성을 확인한다.
2. Tools의 사용처 출력이 정해지면 Assets를, 공통 런타임이 준비되면 Classic과 Cycle을 연결한다. 샷 모션 경로 작업은 독립 진행할 수 있다.
3. Launcher와 Workbench는 시작 파일과 명령 왕복 테스트를 먼저 맞춘다. Workbench 패키지와 두 Player를 새로 빌드한 후 Launcher에서 실물로 연결한다.
4. Template Editor 적용 검증과 Launcher 배포 검증을 마친다. 저장소별 빌드 성공만으로 전체 전환을 완료 처리하지 않는다.

공통 자료의 수정은 Launcher에서 한 번만 하고 변경된 규격과 영향을 받는 테스트를 함께 전달한다. 이전 제작 파이프라인과 실험용 Unity Lab은 범위에서 제외한다.
