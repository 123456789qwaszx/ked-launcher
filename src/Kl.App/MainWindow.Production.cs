using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    internal Task CheckingProduction { get; private set; } = Task.CompletedTask;
    internal ProductionDialog? Production { get; private set; }

    private void OpenProduction(WorkbenchView bench)
    {
        if (!CheckingProduction.IsCompleted || Production != null || _session == null || bench.Current?.Manuscript == null) return;
        CheckingProduction = InspectProduction(_session, bench.Project.Folder, bench.Current.Name);
    }

    private async Task InspectProduction(LauncherSession session, string root, string story)
    {
        SetStatus("원고, 배정표와 재생 파일을 확인하고 있습니다…");
        var (report, problem) = await Task.Run(() => session.CheckProduction(root, story));
        if (!IsVisible || _screen is not (Screen.Workbench or Screen.Projects) || OwnedWindows.Count > 0 || session.Workbench() is not { } bench ||
            bench.Project.Folder != root || bench.Current?.Name != story) return;
        SetStatus(problem ?? "");
        if (report != null) ShowProduction(bench, report);
    }

    private async void ShowProduction(WorkbenchView bench, ProductionReport report)
    {
        Production = new ProductionDialog(bench, report);
        string? action = await Production.ShowDialog<string?>(this);
        Production = null;
        if (!IsVisible || action == null || _screen is not (Screen.Workbench or Screen.Projects) || _session!.Workbench() is not { } current ||
            current.Project.Folder != report.Plan.Project || current.Current?.Name != report.Plan.Story) return;
        switch (action)
        {
            case "다시 검사": OpenProduction(current); break;
            case "캐릭터·배경 설정": Go(Screen.Workbench); OpenCasting(current); break;
            case "미리보기": PlayStory(current, current.Current); break;
            case "자료 가져오기": Navigate(Screen.Library); break;
            case "도구 관리": Navigate(Screen.Tools); break;
            case "시나리오 편집" when current.Tools.FirstOrDefault(t => t.Role == ToolsFile.WriterRole) is { } tool:
                Go(Screen.Workbench); OpenTool(current, tool, null); break;
        }
    }
}

internal sealed class ProductionDialog : Window
{
    protected override Type StyleKeyOverride => typeof(Window);
    internal CardView Actions { get; } = new("production");
    internal ProductionDialog(WorkbenchView bench, ProductionReport report)
    {
        var plan = report.Plan;
        Title = "프로젝트 검사"; Width = 780; Height = 690; MinWidth = 600; MinHeight = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Look.Body;
        DockPanel page = new() { Margin = new Thickness(22) };
        Content = page;
        var top = new StackPanel { Spacing = 8, Margin = new Thickness(0, 0, 0, 14) };
        top.Children.Add(Actions.AddLine($"{Title} · {plan.Story}", Look.SectionTitle, Look.Text, FontWeight.Bold));
        top.Children.Add(Actions.AddLine(report.Next, Look.BodySize, report.ReadyToPreview ? Look.LinkText : Look.TodoText));
        DockPanel.SetDock(top, Dock.Top); page.Children.Add(top);
        var buttons = new WrapPanel { Margin = new Thickness(0, 12, 0, 0), HorizontalAlignment = HorizontalAlignment.Right };
        var writer = bench.Tools.FirstOrDefault(t => t.Role == ToolsFile.WriterRole);
        foreach (string name in new[] { "다시 검사", "도구 관리", "자료 가져오기", "시나리오 편집", "캐릭터·배경 설정", "미리보기", "닫기" })
        {
            var button = Actions.AddButton(name, () => Close(name == "닫기" ? (string?)null : name));
            button.Margin = new Thickness(3);
            button.IsEnabled = name switch
            {
                "시나리오 편집" => writer != null,
                "미리보기" => bench.Play.CanPlay && report.HasGameFiles && report.PlayerProblem == null && report.StoryProblem == null,
                _ => true
            };
            if (name == "미리보기" && report.StoryProblem != null)
            {
                ToolTip.SetShowOnDisabled(button, true);
                ToolTip.SetTip(button, report.StoryProblem);
            }
            buttons.Children.Add(button);
        }
        DockPanel.SetDock(buttons, Dock.Bottom); page.Children.Add(buttons);
        var list = new StackPanel { Spacing = 8 };
        void Line(string text, bool warn = false) => list.Children.Add(Actions.AddLine(text, Look.Detail, warn ? Look.TodoText : Look.Soft));
        void Section(string text)
        {
            var label = Actions.AddLine(text, Look.BodySize, Look.Text, FontWeight.SemiBold);
            label.Margin = new Thickness(0, 10, 0, 2); list.Children.Add(label);
        }
        Section("원고와 출력");
        Line("대사 내보내기 · " + (report.Exported ? "확인됨" : plan.HasDialogue ? "다시 확인" : "내보내기 필요") +
            "     /     연출 · " + report.Draft + "     /     재생 파일 · " + (report.HasGameFiles ? "있음" : "미완성"));
        Line("Story Director · " + (writer?.Installed == true ? "설치됨" : "설치 필요") + "     /     Story Tools 합성 · " +
            (plan.CanCompose ? "사용 가능" : "설치 또는 경로 확인") + "     /     Player · " + (report.PlayerProblem ?? "사용 가능"));
        if (report.StoryProblem is { } reason && reason != report.PlayerProblem && reason != report.Next) Line(reason, true);
        Section($"배정 {report.Materials.Count(m => m.State == MaterialState.Assigned)} / {report.Materials.Count}    ·    빈 칸은 선택 사항입니다");
        foreach (var m in report.Materials)
        {
            var f = m.Field;
            string title = f.Kind switch
            {
                CastingKind.Portrait => "배역 · " + f.Label,
                CastingKind.Background => $"{f.Detail} / {f.Label} · 배경",
                _ => $"{f.Detail} / {f.Label} · 음악"
            };
            string source = m.Credit?.Source is { } info ? "   (" + info.Creator + " · " + m.Credit.Id[..8] + ")" : "";
            Line($"{title}    {m.Detail}{source}", m.State is MaterialState.Invalid or MaterialState.Missing);
        }
        foreach (string note in plan.Warnings.Distinct().Where(w => w != report.Next)) Line(note, true);
        Section("작품에 가져온 자료 · 현재 이야기의 배정 기준");
        if (report.SourceProblem != null) Line(report.SourceProblem, true);
        else if (report.Sources.Count == 0) Line("기록된 출처가 없습니다.");
        foreach (var part in report.Sources)
        {
            string bound = part.Target == "stories/" + plan.Story ? "현재 원고" : report.Materials.Any(m => m.Credit == part) ? "배정됨" : "그 외";
            Line($"{bound} · {part.Target} · {part.Id[..8]}" + (part.Source is { } source ?
                $"\n{source.Title} · {source.Creator} · {source.Terms}" : " · 출처 기록 없음"));
        }
        page.Children.Add(new ScrollViewer { Content = list });
    }
}
