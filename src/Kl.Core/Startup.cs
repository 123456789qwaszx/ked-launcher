using System.Text.Json;

namespace Kl.Core;

public enum StartAction
{
    OpenProject, FindProject, RecoverState, RepairProject, PlaySample, ShowSample, ChooseSample, RepairInstall, Import
}

internal enum StartIntent { Launch, Manage, Display }

internal sealed record FirstTemplate(string Format, string TemplateId, string Version, string Fingerprint, bool AutoPlay);

// 판정에는 이미 읽은 정보만 사용한다. 창을 열거나 설치본을 복사하는 일은 호출자가 맡는다.
public sealed record StartPlan(StartAction Action, string Title, string Reason,
    ProjectView? Project = null, InstalledTemplate? Game = null)
{
    public string Command => Action switch
    {
        StartAction.OpenProject => "게임 열기",
        StartAction.FindProject => "작품 다시 찾기",
        StartAction.RecoverState => "작품 폴더 열기",
        StartAction.RepairProject or StartAction.RepairInstall => "설치 복구",
        StartAction.Import => "게임 가져오기",
        StartAction.ShowSample => "견본으로",
        _ => "견본 플레이"
    };

    public static StartPlan ForProject(ProjectView project, PlayerSelection selection) =>
        selection is { RequiresTemplate: true, Problem: { } error }
            ? new(StartAction.RepairProject, project.Name + " · 설치 복구 필요", error, project)
            : new(StartAction.OpenProject, project.Name, "게임 열기로 시작하세요.", project, selection.Package);

    public static StartPlan ForLibrary(IReadOnlyList<TemplateEntry> entries)
    {
        int count = entries.Count(e => e.Package != null);
        if (count > 0)
        {
            var hint = count == 1 ? "설치한 게임의 견본을 체험해 보세요." : $"설치한 게임 {count}개 중 하나를 선택하세요.";
            if (count < entries.Count) hint += $" 복구가 필요한 설치본이 {entries.Count - count}개 있습니다.";
            return new(StartAction.ChooseSample, "플레이할 견본 선택", hint);
        }
        return entries.Count > 0
            ? new(StartAction.RepairInstall, "설치 복구 필요", "손상된 설치를 확인하고 원래 폴더나 ZIP을 다시 가져오세요.")
            : new(StartAction.Import, "플레이할 게임이 없습니다", "게임 폴더나 ZIP을 가져오거나 작품 폴더를 여세요.");
    }

    internal static StartPlan Decide(StartIntent intent, ProjectRead? current, PlayerSelection? selection,
        bool damagedState, IReadOnlyList<TemplateEntry> entries, FirstTemplate? first, InstalledTemplate? active)
    {
        if (current?.Project is { } project) return ForProject(project, selection!);
        if (current != null)
            return new(StartAction.FindProject, "최근 작품을 열 수 없습니다", "프로젝트 목록에서 작품 폴더를 다시 찾으세요.");
        if (damagedState)
            return new(StartAction.RecoverState, "최근 작품 목록을 읽지 못했습니다", "state.json을 복구하거나 작품 폴더를 직접 여세요.");
        if (active != null)
            return new(StartAction.ShowSample, active.Manifest.Name + " · 견본", "견본 실행 중 · 최근 작품은 바뀌지 않습니다.", Game: active);
        if (intent == StartIntent.Launch && first is { AutoPlay: true })
        {
            var candidate = entries.FirstOrDefault(e => e.Id == first.TemplateId && e.Version == first.Version &&
                e.Package?.Fingerprint == first.Fingerprint);
            if (candidate?.Package is { } sample)
                return new(StartAction.PlaySample, sample.Manifest.Name + " · 견본", "견본 타이틀을 준비하고 있습니다.", Game: sample);
        }
        return ForLibrary(entries);
    }
}

public sealed partial class LauncherSession
{
    private string? _firstWarning;

    // 첫 실행 여부는 창을 열 때 한 번만 기록한다. 설치나 화면 갱신에서는 자동 실행을 요청할 수 없다.
    public StartPlan BeginStartup(bool manage) => Plan(manage ? StartIntent.Manage : StartIntent.Launch);
    public StartPlan Startup() => Plan(StartIntent.Display);

    private StartPlan Plan(StartIntent intent)
    {
        var current = Project();
        var selection = current?.Project is { } project ? SelectedPlayer(project) : null;
        var active = current == null ? ActiveSample : null;
        bool library = current == null && !_state.LoadFailed && active == null;
        FirstTemplate? first = null;
        if (intent != StartIntent.Display && library && WriteProblem == null && _state.BeginFirstRun() &&
            intent == StartIntent.Launch)
            first = ReadFirstTemplate();
        var entries = library ? TemplateList(refresh: intent != StartIntent.Display) : [];
        var plan = StartPlan.Decide(intent, current, selection, _state.LoadFailed, entries, first, active);
        if (first is { AutoPlay: true } && plan.Action != StartAction.PlaySample)
            _firstWarning = "지정한 첫 견본의 버전과 지문을 확인할 수 없습니다.";
        return library && _firstWarning != null ? plan with { Reason = _firstWarning + " " + plan.Reason } : plan;
    }

    private FirstTemplate? ReadFirstTemplate()
    {
        try
        {
            var path = ContentUnit.Resolve(_paths.Root, "studio/first-template.json");
            if (!File.Exists(path)) return null;
            ContentUnit.RejectLink(_paths.SamplesDirectory);
            if (Directory.Exists(_paths.SamplesDirectory) && Directory.EnumerateFileSystemEntries(_paths.SamplesDirectory).Any())
                return null;
            using var input = File.OpenRead(path);
            if (input.Length <= PlayerTemplate.Limit &&
                JsonSerializer.Deserialize<FirstTemplate>(input, PlayerTemplate.Json) is { Format: "ked-first-template/1" } first &&
                TemplateBinding.ValidId(first.TemplateId) && ToolVersion.TryParse(first.Version, out _) &&
                TemplateBinding.Digest(first.Fingerprint)) return first;
        }
        catch (Exception e) when (ContentError(e)) { }
        _firstWarning = "첫 견본 설정을 읽지 못했습니다.";
        return null;
    }
}
