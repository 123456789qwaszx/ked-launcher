using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

internal sealed partial class GameEditorPage
{
    private readonly StackPanel _dialoguePanel = new() { Spacing = 2 }, _datePanel = new() { Spacing = 2 };
    private readonly Control _preview;
    private readonly StackPanel _rules = new() { Margin = new Thickness(32, 26), Spacing = 16, MaxWidth = 990 };
    private readonly Dictionary<Part, Button> _sections = [];
    private readonly ScrollViewer _ruleScroll = new() { IsVisible = false };
    private Part _section = Part.Bottom;
    private bool DateMode => _section == Part.Date;
    private bool RuleMode => _section == Part.Rule;

    private static string Timing(DialogueRange range) => range.Apply switch
    {
        "newGame" => "새 회차", "nextScene" => "다음 장면", _ => "즉시",
    };

    private static TextBlock Detail(string content) => new()
    {
        Text = content, Foreground = Look.Soft, FontSize = 13, TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(15, 8), LineHeight = 21,
    };

    private Control Sections()
    {
        var items = Row();
        void Add(Part part, string name)
        {
            var button = Command(name, () => SwitchSection(part));
            _sections.Add(part, button);
            items.Children.Add(button);
        }
        Add(Part.Bottom, "대화 화면");
        if (Spec.DateTop != null) Add(Part.Date, "날짜 표시");
        if (Spec.InitialRapport != null) Add(Part.Rule, "새 회차 규칙");
        return Strip(items, Text(""), 40);
    }

    private void SwitchSection(Part part)
    {
        if (_pointer != null || !CommitInputs()) return;
        _section = part is Part.Rule or Part.Date ? part : Part.Bottom;
        _selected = part;
        if (RuleMode) _compare = false;
        ArrangeColumns();
        Refresh();
    }

    private void RefreshSections()
    {
        foreach (var (part, button) in _sections)
            Look.Paint(button, part == _section ? ButtonKind.Primary : ButtonKind.Text);
        _preview.IsVisible = !RuleMode;
        _ruleScroll.IsVisible = RuleMode;
        _datePanel.IsVisible = DateMode;
        _dialoguePanel.IsVisible = !DateMode;
        _screenName.Text = DateMode ? "날짜 표시" : "대화 화면";
        _reset.Content = DateMode ? "날짜 위치 복원" : "이 화면 기본값 복원";
        if (RuleMode) _previewLine.IsVisible = false;
    }

    private Control Rules(DialogueRange range)
    {
        Control TableRow(Control first, Control second, Control last, bool header)
        {
            var grid = new Grid { ColumnDefinitions = new("*,264,*"), Background = header ? Look.PanelHead : Look.Panel };
            int col = 0;
            foreach (var item in new[] { first, second, last })
            {
                var cell = new Border { BorderBrush = Look.Line, BorderThickness = new Thickness(col == 0 ? 1 : 0, header ? 1 : 0, 1, 1),
                    Padding = new Thickness(16, header ? 11 : 8), Child = item };
                item.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(cell, col++);
                grid.Children.Add(cell);
            }
            return grid;
        }

        var value = Number(Part.Rule, "시작 호감도", _rule, range);
        var timing = new StackPanel { Spacing = 5, Children = { Text(Timing(range), Look.Accent, 15, true), Text("이어하기 · 슬롯 불러오기 제외", Look.Dim, 12) } };
        _rules.Children.Add(Text("새 회차 규칙", Look.Text, 18, true));
        _rules.Children.Add(new StackPanel { Children =
        {
            TableRow(Text("항목"), Text("초기값"), Text("적용 시점"), true),
            TableRow(new StackPanel { Spacing = 6, Children =
            {
                Text("시작 호감도", Look.Text, 15, true), Text($"범위 {range.Min}–{range.Max}   ·   기본값 {range.Default}", Look.Dim)
            } }, value, timing, false)
        } });
        _rules.Children.Add(Detail("새 게임을 시작할 때 초기값을 한 번 적용합니다. 이어서 플레이하면 저장된 호감도와 보상을 유지합니다.\n선택에 따른 증가량은 해당 이벤트에서 편집할 수 있습니다."));
        _ruleScroll.Content = _rules;
        return _ruleScroll;
    }
}
