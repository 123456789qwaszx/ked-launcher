using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    internal void HandleInspectionAction(WorkbenchView current, string action)
    {
        switch (action)
        {
            case "리소스 열기":
                if (current.Tools.FirstOrDefault(t => t.Role == ToolsFile.AssetsRole) is { } assets)
                    OpenTool(current, assets);
                else SetStatus("리소스 도구 설치를 확인하세요.");
                break;
            case "캐릭터·배경 설정": OpenCasting(current); break;
            case "미리보기": RequestWorkspace(current.Project); break;
            case "프로젝트 리소스": OpenResources(current); break;
            case "도구 관리": Navigate(Screen.Tools); break;
            case "시나리오 편집": OpenStoryEditor(current); break;
        }
    }
}

internal sealed partial class DistributionDialog
{
    internal CardView ProjectActions { get; private set; } = new("production");

    private void LeaveFor(string action)
    {
        NextAction = action;
        Close();
    }

    internal void InspectProject()
    {
        if (_busy || _bench.Current?.Manuscript == null) return;
        _review = null;
        Confirm.IsChecked = false;
        Update();
        Operation = CheckProjectAsync();
    }

    private async Task CheckProjectAsync()
    {
        _busy = true;
        var view = ProjectActions = new CardView("production");
        var page = new DockPanel { Margin = new Thickness(22) };
        Content = page;
        var top = new StackPanel { Spacing = 8, Margin = new Thickness(0, 0, 0, 14) };
        top.Children.Add(view.AddLine("프로젝트 검사", Look.SectionTitle, Look.Text, FontWeight.Bold));
        top.Children.Add(view.AddLine(_project.Name, Look.Detail, Look.Soft));
        var status = view.AddLine("원고와 배정, 재생 파일을 확인하고 있습니다…", Look.BodySize, Look.Soft);
        top.Children.Add(status);
        DockPanel.SetDock(top, Dock.Top);
        page.Children.Add(top);
        ProductionReport? report;
        string? problem;
        try
        {
            (report, problem) = await Task.Run(() => _session.CheckProduction(_project.Folder));
        }
        finally { _busy = false; }

        // 현재 재생본을 열 수 있는지와 새 배정이 초안에 반영됐는지는 별개다.
        bool canPreview = _bench.Play.CanPlay && report is { HasGameFiles: true, PlayerProblem: null, StoryProblem: null };
        status.Text = canPreview ? "현재 재생 파일로 미리볼 수 있습니다."
            : problem ?? report?.PlayerProblem ?? report?.StoryProblem
              ?? (!_bench.Play.CanPlay ? _bench.Play.Sub : "재생할 장면이 없거나 비어 있습니다.");
        status.Foreground = canPreview ? Look.LinkText : Look.TodoText;
        top.Children.Add(view.AddLine("‘Windows ZIP 배포’에서 누락 파일과 이용 조건을 별도로 검사합니다.", Look.Detail, Look.Soft));
        var buttons = new WrapPanel { Margin = new Thickness(0, 12, 0, 0), HorizontalAlignment = HorizontalAlignment.Right };
        void Add(string label, Action action, ButtonKind kind = ButtonKind.Outline)
        {
            var button = view.AddButton(label, action, kind);
            button.Margin = new Thickness(3);
            buttons.Children.Add(button);
        }
        Add("다시 검사", InspectProject);
        Add("닫기", () => Close());
        Add("Windows ZIP 배포…", Inspect, ButtonKind.Primary);
        DockPanel.SetDock(buttons, Dock.Bottom);
        page.Children.Add(buttons);

        var list = new StackPanel { Spacing = 8 };
        page.Children.Add(new ScrollViewer { Content = list });
        var writer = _bench.Tools.FirstOrDefault(t => t.Role == ToolsFile.WriterRole);
        var tools = new WrapPanel();
        foreach (string name in new[] { "도구 관리", "프로젝트 리소스", "시나리오 편집", "캐릭터·배경 설정", "미리보기" })
        {
            var button = view.AddButton(name, () => LeaveFor(name), ButtonKind.Text);
            button.IsEnabled = name switch
            {
                "시나리오 편집" => writer != null,
                "캐릭터·배경 설정" => report != null,
                "미리보기" => canPreview,
                _ => true
            };
            if (name == "미리보기" && !button.IsEnabled)
            {
                ToolTip.SetShowOnDisabled(button, true);
                ToolTip.SetTip(button, status.Text);
            }
            tools.Children.Add(button);
        }
        list.Children.Add(tools);
        if (report == null) return;
        var plan = report.Plan;
        void Line(string text, bool warn = false) => list.Children.Add(view.AddLine(text, Look.Detail, warn ? Look.TodoText : Look.Soft));
        void Section(string text)
        {
            var label = view.AddLine(text, Look.BodySize, Look.Text, FontWeight.SemiBold);
            label.Margin = new Thickness(0, 10, 0, 2); list.Children.Add(label);
        }
        void Field(string name, string value, bool warning = false)
        {
            var row = new DockPanel();
            var label = view.AddLine(name, Look.Detail, Look.Dim);
            label.Width = 140;
            DockPanel.SetDock(label, Dock.Left);
            row.Children.Add(label);
            row.Children.Add(view.AddLine(value, Look.Detail, warning ? Look.TodoText : Look.Soft));
            list.Children.Add(row);
        }
        Section("원고와 재생 준비");
        if ((!report.Exported || plan.NeedsReview || report.HasBrokenBindings ||
            plan.State is DraftState.Changed or DraftState.Unknown or DraftState.Pending) && report.Next != status.Text)
            Line(report.Next, true);
        Field("대사", report.Exported ? "내보내기 완료" : plan.HasDialogue ? "다시 확인" : "내보내기 필요", !report.Exported);
        if (plan.State != DraftState.None) Field("연출", report.Draft);
        Field("재생 파일", report.HasGameFiles ? "있음" : "미완성", !report.HasGameFiles);
        Field("Player", report.PlayerProblem ?? "사용 가능", report.PlayerProblem != null);
        if (report.StoryProblem is { } reason && reason != status.Text) Line(reason, true);
        Section("인물·배경·음악 배정");
        Line("배정은 선택 사항입니다. 미배정 항목은 배포를 막지 않습니다.");
        var optional = new StackPanel { Spacing = 6 };
        foreach (var m in report.Materials)
        {
            var f = m.Field;
            string title = f.Kind switch
            {
                CastingKind.Portrait => "배역 · " + f.Label,
                CastingKind.Background => $"{f.Detail} / {f.Label} · 배경",
                _ => $"{f.Detail} / {f.Label} · 음악"
            };
            string source = m.Credit?.Source is { } info ? "   (원본 기록 · " + info.Creator + " · " + m.Credit.Id[..8] + ")" : "";
            if (m.State == MaterialState.Unassigned)
                optional.Children.Add(view.AddLine($"{title}    {m.Detail}", Look.Detail, Look.Dim));
            else
                Line($"{title}    {m.Detail}{source}", m.State is MaterialState.Invalid or MaterialState.Missing);
        }
        if (optional.Children.Count > 0)
            list.Children.Add(new Expander { Header = "배정하지 않은 항목 보기", Content = optional, HorizontalAlignment = HorizontalAlignment.Stretch });
        foreach (string note in plan.Warnings.Distinct().Where(w => w != report.Next)) Line(note, true);
        Section("편집 도구");
        Field("Story Director", writer?.Installed == true ? "설치됨" : "미설치");
        Field("Story Tools 합성", plan.CanCompose ? "사용 가능" : "설치 또는 경로 확인");
        Section("작품에 가져온 자료 · 프로젝트의 배정 기준");
        if (report.SourceProblem != null) Line(report.SourceProblem, true);
        else if (report.Sources.Count == 0) Line("기록된 출처가 없습니다.");
        foreach (var part in report.Sources)
        {
            string bound = part.Target == KedProject.StoryFolderName ? "현재 원고" : report.Materials.Any(m => m.Credit == part) ? "배정됨" : "그 외";
            Line($"{bound} · {part.Target} · {part.Id[..8]}" + (part.Source is { } source ?
                $"\n원본 기록 · {source.Title} · {source.Creator} · {source.Terms}" : " · 조건 미기록"));
            var comparison = report.Comparisons.First(c => c.Target == part.Target);
            Line(comparison.Summary);
            if (comparison.Problem != null) Line(comparison.Problem, true);
            foreach (var file in comparison.Files)
                Line($"{file.Path} · {file.Description}", file.State != SourceState.Same);
        }
    }
}
