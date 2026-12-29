# L09-R03 · 저장소별 전환 자료

2026-12-27 · 키 규격 1 · R03-3 원고 제목과 R03-4 배포 전환

> 이 자료는 당시 전환 절차와 JSON 예시를 기록한 문서입니다. Workbench 0.1.19의 합성과 사용처 검사는 [공용 라이브러리 안내](../DIRECTOR-COMPOSITION.ko.md)를 따릅니다.

## 당시 작업 지시

> 현재 저장소 dev에서 R03의 README, A~C, tasks 아래 해당 저장소 지시서를 읽고 구현과 검증을 진행하십시오. 자료가 외부 폴더라면 경로를 그대로 참조하십시오. 기존 변경을 보존하고 다른 저장소를 수정하지 마십시오. 각 Codex는 검증을 마친 뒤 자신이 담당한 변경 사항만 직접 커밋하십시오. 커밋 권한이 없는 경우에만 사유를 설명하고 사용자에게 커밋을 요청하십시오. REPORT에 변경 사항과 재현 절차, 통과 및 미실행 범위를 구분해 보고하십시오.

[A 규격](A-ASSET-KEYS.ko.md) · [B 통신](B-CONTRACTS.ko.md) · [C 검사](C-TESTS.ko.md) · [결과 양식](REPORT.ko.md)

## 순서

1차 Tools가 공통 DLL과 사용처 응답을 확정한다. Runtime은 해당 DLL로 컴파일한다. 2차는 Runtime 및 판독기를 받고 각 프로젝트에서 확인한다. 3차는 검사와 실제 편집 세션 및 ZIP을 검증한다. Launcher의 R03-3은 독립적으로 적용할 수 있다.

|차수|저장소|시작점|
|---|---|---|
|1|[ked-story-tools](tasks/ked-story-tools.md)|src/Ked.AssetKeys, St.Authoring/Reading/ProjectBook.cs, ScriptAssets.cs, St.Cli/StCli.Assets.cs|
|1|[ked-presentation-runtime](tasks/ked-presentation-runtime.md)|ProjectPictures.cs, ProjectSounds.cs, PortraitResolver.cs, AudioCommandFactory.cs, PortraitKeyNormalizer|
|1|[ked-story-director](tasks/ked-story-director.md)|Speaker.cs, CharacterKey.cs, ChapterSpeakerKeys.cs, ChapterExportService.cs|
|1|[ked-motion-tool-characterRig](tasks/ked-motion-tool-characterRig.md)|MotionNames.cs, MotionRules, 모션 내보내기와 이모지 정의|
|2|[ked-story-assets](tasks/ked-story-assets.md)|AssetLibrary.cs, AssetIntake.cs, AssetUsage.cs, ScriptMatch.cs, StScriptQuery.cs, AssetRemoval.cs|
|2|[ked-template-classic](tasks/ked-template-classic.md)|ClassicBootstrap.Project.cs, Starter, sample-project, UI와 배포 패키지 생성기|
|2|[ked-template-cycle](tasks/ked-template-cycle.md)|CycleBootstrap.Project.cs, CycleLandscape.cs, 일정·이벤트 데이터, Starter, sample-project|
|2|[ked-template-editor](tasks/ked-template-editor.md)|템플릿 이미지 선택 · 변경값 저장 · 확정본 출력|
|3|[ked-launcher](tasks/ked-launcher.md)|ContentUnit.cs, ContentPackage.cs, CastingPlan.cs, CastingDraft.cs, DistributionStory.cs, ProjectSources.cs|
|3|[ked-workbench](tasks/ked-workbench.md)|EditorTarget, WorkspaceSave, StorySync, Assets 실행 및 재연결|

## 전달 조건

이 자료는 여러 채팅이 공유하는 기준이다. 공통 자료는 ked-launcher의 docs/R03에 별도로 커밋하고 다른 작업 저장소에는 폴더 전체를 중복 커밋하지 않는다. 구형 명령을 자동으로 해석하지 않는다. 제작 중 샘플은 원본을 보존하고 새 패키지로 출력한다. 1차~3차 결과가 모두 확인되기 전에는 신구 제품을 섞어 출시하지 않는다.
