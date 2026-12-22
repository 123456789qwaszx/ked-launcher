using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

internal sealed partial class CompanionWindow
{
    internal static readonly IBrush TemplateWarning = Look.Brush("#F2CE55");
    private readonly TextBlock _templateName = Look.Label("", 13, Look.Text);
    private readonly Avalonia.Controls.Shapes.Ellipse _light = Look.Dot(TemplateWarning, 9);
    private readonly StackPanel _template = new()
    {
        Orientation = Orientation.Horizontal, Spacing = 7,
        Margin = new Thickness(7, 0), MinHeight = 31
    };
    private sealed record TemplateDisplay(string Name, IBrush Color, string Detail, string? Project = null);
    private TemplateDisplay? _display;

    private void AddTemplate()
    {
        _templateName.MaxWidth = 132;
        _templateName.TextTrimming = TextTrimming.CharacterEllipsis;
        _template.Children.Add(_light);
        _template.Children.Add(_templateName);
        _commands.Children.Add(_template);
    }

    // 작품명과 실행할 템플릿은 별개다. 기본 Player도 실제 실행에 사용하는 방식으로 해석한다.
    private TemplateDisplay DescribeTemplate(ProjectRead? read)
    {
        const string empty = "템플릿 미선택";
        if (read?.Project is not { } project)
            return read?.Problem is { } error ? new(empty, Look.Blocked, error)
                : new(empty, TemplateWarning, "게임 구성에서 견본이나 기존 작품을 여세요.");
        var status = _session.PlaybackStatus(project);
        if (status.Package is { } game) return new(game.Manifest.Name, Look.Ok, game.Label);
        if (status.Problem != null && _session.SelectedPlayer(project) is { RequiresTemplate: true } selected)
            return new(selected.Binding is { } pin ? TemplateLabel.Missing(pin) : "선택 확인 필요",
                Look.Blocked, "게임 구성 → 설치 복구 · " + status.Problem);
        var name = status.Template switch
        {
            { Id: PlayerTemplate.BuiltIn } => "정통 비주얼 노벨",
            { } custom => custom.Id,
            _ => empty
        };
        if (status.Problem is { } problem) return new(name, Look.Blocked, problem);
        if (status.Template == null) return new(empty, TemplateWarning, "게임 구성에서 Player 템플릿을 연결하세요.");
        return new(name, Look.Ok, $"Player {status.Template.Version} · 호환성 및 필수 파일 확인");
    }

    private bool UpdateTemplate(ProjectRead? read)
    {
        var next = DescribeTemplate(read) with { Project = read?.Project?.Name };
        if (next == _display && read?.Project?.Folder == _folder) return false;
        _display = next;
        _templateName.Text = next.Name;
        _light.Fill = next.Color;
        var text = next.Name + " · " + next.Detail;
        if (next.Project != null) text += "\n작품 · " + next.Project;
        ToolTip.SetTip(_template, text);
        AutomationProperties.SetName(_template, text);
        return true;
    }
}
