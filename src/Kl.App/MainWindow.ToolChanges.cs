using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private sealed record ChangePlan(IReadOnlyList<ToolChange> Items, bool Cleanup, IReadOnlyList<string> Warnings);

    private ChangePlan? _pending;
    private bool _applying;
    private bool _stopUpdates;
    private string? _changeResult;
    private CardView _toolsHead = new("tools");

    internal CardView ToolsHead => _toolsHead;
    private bool CanInstall => !_refreshing && !_applying && _pending is null;
    private bool CanChange => CanInstall && _downloads.Count == 0;

    private void ReviewChanges(IReadOnlyList<ToolChange> items, bool cleanup = false)
    {
        if (_session is null || !CanChange || items.Count == 0)
        {
            return;
        }

        _confirmRemove = null;
        _changeResult = null;
        _pending = new ChangePlan(items, cleanup, cleanup ? [] : _session.PreviewUpdates(items));
        Rebuild();
    }

    private void CancelReview()
    {
        _pending = null;
        Rebuild();
    }

    private Control BuildReview(ChangePlan plan)
    {
        StackPanel lines = new() { Spacing = 8 };
        lines.Children.Add(_toolsHead.AddLine(plan.Cleanup ? "이전 버전 정리" : "업데이트 확인", Look.SectionTitle, Look.Text, FontWeight.SemiBold));
        foreach (ToolChange item in plan.Items)
        {
            string word = plan.Cleanup ? $"{item.Version} 삭제" : $"{item.Picked}  →  {item.Version}";
            lines.Children.Add(_toolsHead.AddLine($"{item.Title}    {word}", Look.BodySize, Look.Text));
        }
        lines.Children.Add(_toolsHead.AddLine(plan.Cleanup
            ? "선택한 버전과 가장 높은 설치 버전은 유지합니다. 위 버전의 설치 폴더를 삭제합니다."
            : "업데이트한 버전이 선택됩니다. 기존 버전은 설치된 상태로 남습니다.", Look.Detail, Look.Soft));
        foreach (string warning in plan.Warnings)
        {
            lines.Children.Add(_toolsHead.AddLine(warning, Look.Detail, Look.TodoText));
        }
        StackPanel buttons = Across(8);
        buttons.Children.Add(_toolsHead.AddButton(plan.Cleanup ? "목록의 버전 삭제" : "업데이트 시작",
            async () => await ApplyChangesAsync(), plan.Cleanup ? ButtonKind.Danger : ButtonKind.Primary));
        buttons.Children.Add(_toolsHead.AddButton("취소", CancelReview, ButtonKind.Outline));
        lines.Children.Add(buttons);
        Border box = new() { Child = lines, Padding = new Thickness(16), Background = Look.Tile };
        box.Loaded += (_, _) => box.BringIntoView();
        return box;
    }

    internal async Task ApplyChangesAsync()
    {
        if (_pending is not { } plan || _session is null || _applying || _downloads.Count != 0)
        {
            return;
        }

        _pending = null;
        _applying = true;
        _stopUpdates = false;
        int done = 0;
        List<string> problems = [];
        try
        {
            // 한 툴의 실패나 개별 취소는 나머지 툴에 영향을 주지 않는다.
            foreach (ToolChange item in plan.Items)
            {
                if (_stopUpdates)
                {
                    break;
                }

                if (plan.Cleanup)
                {
                    RemoveResult removed = _session.RemoveOldVersion(item);
                    if (removed.Ok)
                    {
                        done++;
                    }
                    else
                    {
                        problems.Add($"{item.Title} {item.Version} · {removed.Reason}");
                    }
                }
                else
                {
                    InstallResult result = await InstallAsync(item.Tool, item);
                    if (result.Ok)
                    {
                        done++;
                    }
                    else
                    {
                        problems.Add($"{item.Title} · {(result.Outcome == InstallOutcome.Canceled ? "취소됨" : result.Reason)}");
                    }
                }
            }
        }
        finally
        {
            _applying = false;
            string action = plan.Cleanup ? "정리" : "업데이트";
            _changeResult = $"{action} {done}/{plan.Items.Count}개 완료" + (_stopUpdates ? " · 중단됨" : "");
            SetStatus(_changeResult);
            if (problems.Count > 0)
            {
                _changeResult += "\n" + string.Join("\n", problems);
            }
            Rebuild();
        }
    }

}
