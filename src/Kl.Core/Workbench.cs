namespace Kl.Core;

/// <summary>
/// 작업대의 툴 줄의 단추 하나(docs/SPEC.md §8.4) — 지금 작업대의 프로젝트로 맡은 툴을 연다.
/// 넘기는 것은 명세 §6.2 그대로다(툴이 프로젝트 폴더를 받는 통일은 다음 일 — 계획 §8.8 U4).
/// </summary>
/// <param name="Role">맡은 일(<c>tools.json</c>의 <c>roles</c>) — <c>writer</c> · <c>assets</c> · <c>stager</c> · <c>rigger</c>.</param>
/// <param name="Label">단추의 이름 — 쓰기 · 재료 · 연출 · 몸짓.</param>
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
    public string Sub => Version is { } version ? $"{Title} · {version}" : $"{Title} · 받기 필요";
}

/// <summary>
/// 작업대의 「▶ 재생」(docs/SPEC.md §8.4) — 이야기가 하나면 그것, 여럿이면 마지막에 튼 이야기(처음이면 틀 수 있는 첫 이야기).
/// </summary>
/// <param name="Story">틀 이야기 — 이야기가 없으면 <c>null</c>.</param>
/// <param name="CanPlay">틀 것이 있다(<c>game/story/&lt;이야기&gt;</c>).</param>
/// <param name="Sub">단추 아래의 작은 글 — <c>플레이어 0.5.0 · dune_bazaar</c>, 틀 수 없으면 그 까닭.</param>
public sealed record WorkbenchPlay(string? Story, bool CanPlay, string Sub);

/// <summary>작업대 하나 — 프로젝트와 툴 줄(쓰기 · 재료 · 연출 · 몸짓)과 「▶ 재생」.</summary>
public sealed record WorkbenchView(ProjectView Project, IReadOnlyList<WorkbenchTool> Tools, WorkbenchPlay Play)
{
    /// <summary>툴 줄의 차례와 이름 — 대사를 쓰고, 재료를 갖추고, 연출을 붙이고, 몸짓을 다듬는다(계획 Q3).</summary>
    public static readonly IReadOnlyList<(string Role, string Label)> Order =
    [
        (ToolsFile.WriterRole, "쓰기"),
        (ToolsFile.AssetsRole, "재료"),
        (ToolsFile.StagerRole, "연출"),
        (ToolsFile.RiggerRole, "몸짓"),
    ];

    /// <summary>
    /// 툴 줄과 「▶ 재생」이 고르는 이야기 — 하나면 그것, 여럿이면 마지막에 튼 이야기(아직 있으면), 아니면 틀 수 있는 첫 이야기, 그도 없으면 첫 이야기.
    /// 이야기가 없으면 <c>null</c>.
    /// </summary>
    public static ProjectStory? FocusStory(ProjectView project, string? played)
        => project.Stories.Count switch
        {
            0 => null,
            1 => project.Stories[0],
            _ => project.Stories.FirstOrDefault(story => story.Name == played)
                ?? project.Stories.FirstOrDefault(story => story.HasGame)
                ?? project.Stories[0],
        };

    /// <summary>
    /// 그 일의 툴에 넘길 것(docs/SPEC.md §6.2 그대로) — 「쓰기」는 고른 이야기의 원고(꼭 하나일 때 · 아니면 이야기 폴더 · 이야기가 없으면 프로젝트 폴더),
    /// 「재료」는 프로젝트 폴더, 「연출」은 고른 이야기의 폴더(이야기가 없으면 열지 않는다), 「몸짓」은 첫 저작본(없으면 인자 없이 — 빈 문서로 뜬다).
    /// </summary>
    public static (string? Path, string What, string? Problem) Target(string role, ProjectView project, ProjectStory? focus)
        => role switch
        {
            ToolsFile.WriterRole => focus is null
                ? (project.Folder, project.Name, null)
                : (focus.Manuscript ?? focus.Folder, focus.Name, null),
            ToolsFile.StagerRole => focus is null
                ? (null, project.Name, "연출할 이야기가 아직 없다 — 「쓰기」에서 이야기를 만든다")
                : (focus.Folder, focus.Name, null),
            ToolsFile.RiggerRole => project.MotionFiles.Count > 0
                ? (project.MotionFiles[0], System.IO.Path.GetFileName(project.MotionFiles[0]), null)
                : (null, "새 저작본 — motions 폴더에 저장한다", null),
            _ => (project.Folder, project.Name, null),
        };
}
