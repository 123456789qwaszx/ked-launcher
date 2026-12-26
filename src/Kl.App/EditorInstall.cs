using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

// 관리창과 워크스페이스가 같은 최초 설치 확인·취소 절차를 사용한다.
internal static class EditorInstall
{
    internal static async Task<bool> Ensure(Window owner, LauncherSession session, WorkbenchView bench,
        WorkbenchTool tool, Action<string> note, Func<bool> stillHere)
    {
        if (tool.Installed) return true;
        bool Current() => owner.IsVisible && stillHere() && session.Workbench() is { } current &&
            current.Project.Folder == bench.Project.Folder && current.Project.Manifest == bench.Project.Manifest &&
            current.Tools.Any(t => t.Role == tool.Role && t.Path == tool.Path);
        using var stop = new CancellationTokenSource();
        void Closed(object? sender, EventArgs e) => stop.Cancel();
        owner.Closed += Closed;
        try
        {
            note("설치할 버전을 확인하고 있습니다…");
            var card = await session.EditorReleaseAsync(tool.Tool, stop.Token);
            if (!Current()) return false;
            if (card.Picked != null) return true;
            if (card.Available is not { } version)
            {
                note($"{card.Title} · 설치본을 확인할 수 없습니다. 설정 → 도구 관리에서 새로 고침하세요.");
                return false;
            }
            var change = new ToolChange(tool.Tool, card.Title, null, version);
            var warnings = session.PreviewUpdates([change]);
            if (!session.AutoInstallEditors || warnings.Count != 0)
            {
                var buttons = new CardView("confirm");
                var lines = new StackPanel { Margin = new Thickness(20), Spacing = 12 };
                var dialog = Dialog("편집기 설치", lines);
                lines.Children.Add(buttons.AddLine($"{card.Title} {version} 설치", 16, Look.Text, FontWeight.SemiBold));
                lines.Children.Add(buttons.AddLine($"{bench.Project.Name}　/　{tool.Label}", 13, Look.Soft));
                foreach (var warning in warnings)
                {
                    var text = buttons.AddLine(warning, 13, Look.TodoText);
                    text.TextWrapping = TextWrapping.Wrap;
                    lines.Children.Add(text);
                }
                var cancel = buttons.AddButton("취소", () => dialog.Close(false));
                cancel.IsCancel = true;
                var ok = buttons.AddButton("설치 후 열기", () => dialog.Close(true), ButtonKind.Primary);
                ok.IsDefault = true;
                lines.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                    Spacing = 8, Children = { cancel, ok } });
                if (!await dialog.ShowDialog<bool>(owner))
                {
                    note("설치를 취소했습니다.");
                    return false;
                }
            }
            if (!Current()) return false;
            return await Download(owner, session, change, note) && Current();
        }
        catch (OperationCanceledException) { return false; }
        finally { owner.Closed -= Closed; }
    }

    internal static async Task<bool> Download(Window owner, LauncherSession session, ToolChange change, Action<string> note)
    {
        using var stop = new CancellationTokenSource();
        var lines = new StackPanel { Margin = new Thickness(20), Spacing = 12 };
        var dialog = Dialog("편집기 설치", lines);
        var label = Look.Label($"{change.Title} {change.Version} 설치 중…", 14, Look.Text);
        var bar = new ProgressBar { Minimum = 0, Maximum = 100, IsIndeterminate = true, Height = 5 };
        var cancel = Look.Paint(new Button { Content = "설치 취소", HorizontalAlignment = HorizontalAlignment.Right }, ButtonKind.Outline);
        cancel.Click += (_, _) => stop.Cancel();
        lines.Children.Add(label);
        lines.Children.Add(bar);
        lines.Children.Add(cancel);
        dialog.Closed += (_, _) => stop.Cancel();
        var closed = dialog.ShowDialog(owner);
        try
        {
            var progress = new Progress<DownloadProgress>(p =>
            {
                if (p.Total is > 0)
                {
                    bar.IsIndeterminate = false;
                    bar.Value = p.Received * 100d / p.Total.Value;
                }
            });
            var result = await session.InstallAsync(change.Tool, progress, stop.Token, change);
            if (!result.Ok)
                note(result.Outcome == InstallOutcome.Canceled ? "설치를 취소했습니다." : $"설치 실패 · {result.Reason}");
            return result.Ok && !stop.IsCancellationRequested;
        }
        finally
        {
            if (dialog.IsVisible) dialog.Close();
            await closed;
        }
    }

    private static Window Dialog(string title, StackPanel content) => new()
    {
        Title = title, Width = 400, CanResize = false, SizeToContent = SizeToContent.Height,
        WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Look.Panel, Content = content,
    };
}
