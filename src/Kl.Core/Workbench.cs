namespace Kl.Core;

/// <summary>
/// 작업대의 툴 줄의 단추 하나(docs/SPEC.md §8.4) — 지금 작업대의 프로젝트로 맡은 툴을 연다.
/// </summary>
/// <param name="Role">맡은 일(<c>tools.json</c>의 <c>roles</c>) — <c>writer</c> · <c>assets</c> · <c>stager</c>.</param>
/// <param name="Label">단추의 이름 — 시나리오 편집 · 에셋 관리 · 연출 편집.</param>
/// <param name="Tool">맡은 툴(저장소 이름).</param>
/// <param name="Title">툴의 이름 — 깔린 판 · 받을 판의 것, 모르면 저장소 이름.</param>
/// <param name="Version">깔린 판(고른 판) — 깔리지 않았으면 <c>null</c>.</param>
/// <param name="Path">툴에 넘길 열 것 — <c>null</c>이면 인자 없이 연다.</param>
/// <param name="What">알림 줄에 적을 연 것의 이름(이야기 · 프로젝트 · 저작본).</param>
/// <param name="Problem">열지 않는 까닭(예: 연출할 이야기가 없다) — 열 수 있으면 <c>null</c>.</param>
public sealed record WorkbenchTool(string Role, string Label, string Tool, string Title, ToolVersion? Version, string? Path, string What, string? Problem)
{
    public bool Installed => Version is not null;

    /// <summary>단추 아래의 작은 글 — <c>Story Director · 0.8.1</c>, 깔리지 않았으면 받으러 가라는 말.</summary>
    public string Sub => Version is { } version ? $"{Title} · {version}" : $"{Title} · 설치 필요";
}

/// <summary>
/// 작업 중인 이야기의 재생 데이터와 안내 문구.
/// </summary>
/// <param name="Story">틀 이야기 — 이야기가 없으면 <c>null</c>.</param>
/// <param name="CanPlay">틀 것이 있다(<c>game/script/</c>).</param>
/// <param name="Sub">단추 아래의 작은 글 — <c>플레이어 0.5.0 · dune_bazaar</c>, 틀 수 없으면 그 까닭.</param>
public sealed record WorkbenchPlay(string? Story, bool CanPlay, string Sub);

/// <summary>작업대 하나 — 프로젝트와 툴 줄(시나리오 편집 · 에셋 관리 · 연출 편집)과 「미리보기」.</summary>
public sealed record WorkbenchView(ProjectView Project, IReadOnlyList<WorkbenchTool> Tools, ProjectStory? Current, WorkbenchPlay Play)
{


    /// <summary>제작 도구의 표시 순서와 이름. 화면에서는 이야기와 프로젝트로 나누어 배치한다.</summary>
    public static readonly IReadOnlyList<(string Role, string Label)> Order =
    [
        (ToolsFile.WriterRole, "시나리오 편집"),
        (ToolsFile.AssetsRole, "에셋 관리"),
        (ToolsFile.StagerRole, "연출 편집"),
    ];

    public static (string? Path, string What, string? Problem) Target(string role, ProjectView project, ProjectStory? focus)
        => role switch
        {
            ToolsFile.WriterRole => (focus?.Manuscript, project.Name, null),
            ToolsFile.StagerRole when focus is null => (null, project.Name, "시나리오 편집에서 원고를 먼저 만드세요."),
            ToolsFile.StagerRole when !focus.CanStage => (null, project.Name, "시나리오 편집에서 대사를 먼저 내보내세요."),
            ToolsFile.StagerRole => (Path.Combine(focus.Folder, "staging"), project.Name, null),
            _ => (project.Folder, project.Name, null),
        };
}
