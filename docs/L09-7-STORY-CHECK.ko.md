# L09-7 단일 Story 저장 및 합성 검증

2026-12-26 · 런처 dev 03d67a0과 로컬 수정본. Director dev d0075fd0, Tools dev 3070f53의 작업 보고서를 확인했다. 실제 사용한 Vn.Authoring.dll의 SHA-256은 Director 보고서의 5F3E18CD…659D, St.Authoring.dll은 Tools 보고서의 1B4E7218…EE66과 일치했다.

## 대상과 절차

Classic은 Builds/L08-final, Cycle은 Builds/L08의 0.7.2 패키지를 사용했다. 각 패키지의 Starter와 sample-project에서 런처가 임시 프로젝트를 각각 생성했다. 원본과 사용자 작업 폴더는 수정하지 않았다.

1. LauncherSession으로 패키지를 추가하고 CreateTemplateProject로 새 프로젝트와 견본 사본을 만든다. 프로젝트 ID가 중복되지 않고 고정된 템플릿 지문이 일치하는지 확인한다.
2. DescribeWorkbench로 만든 v2 시작 정보를 직렬화하고 다시 읽는다. 이 단계는 실제 프로세스 통신을 포함하지 않는다.
3. Director의 ProjectStore로 story/project.vnproject.json을 읽는다. 변경 없는 저장과 첫 대사에 프로젝트별 식별 문구를 추가한 저장을 서로 다른 사본에서 실행한다.
4. DirectorSave.Save에 실제 st.exe를 지정하고 저장 후 st compose를 story/staging에 다시 실행한다. 편집한 경우 원고를 재개방하고 game/script의 Yarn에도 같은 문구가 포함되는지 검사한다.
5. 런처에서 프로젝트 ID를 확인하고 CheckDistribution을 실행한다. 검사 대상에 game/script/index.json이 있고 story/ 아래 저작 파일이 없어야 한다. 템플릿 제거 및 복구 후 연결을 다시 확인한다.

| 프로젝트 | 에피소드 | 대사 | 변경 없이 저장 | 편집 후 저장·합성·배포 검사 |
|---|---:|---:|---|---|
| Classic 시작 자료 | 4 | 17 | 통과 | 통과 |
| Classic 견본 사본 | 4 | 17 | 통과 | 통과 |
| Cycle 시작 자료 | 11 | 36 | 통과 | 통과 |
| Cycle 견본 사본 | 11 | 36 | 통과 | 통과 |

## 남은 범위

- 보관용 *.retired.yarn은 활성 연출 판정에서 제외한다. game/script에 있으면 파일을 보존하고 실행 및 배포를 차단한다.
- Workbench 저장 기록이 있는 프로젝트를 Director 단독으로 수정한 경우는 별도 검증이 필요하다. Director 보고상 기존 동기화 기록과 달라져 재저장 전까지 차단된다. 기록을 무시하거나 삭제하지 않는다.
- Tools가 참조 검증하는 jump를 Runtime이 실행할 수 있는지는 별개다. 이번 Cycle 패키지는 detour를 사용한다.
- 실제 Workbench 창, Windows 파이프 연결, Unity Player 화면 재생, 배포본 실행은 위 표의 통과 범위에 포함하지 않는다.
