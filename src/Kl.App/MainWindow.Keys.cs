using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Kl.Core;

namespace Kl.App;

/// <summary>단축키 하나 — 누르는 것 · 하는 일 · 어느 화면에서. 표는 <see cref="MainWindow.Shortcuts"/> 하나다(안내서 docs/GUIDE.md에도 같은 표).</summary>
internal sealed record Shortcut(string Keys, string Does, string Where);

// 키보드(docs/SPEC.md §8.3) — 단축키는 아래 표 하나에 모은다. 창이 먼저 받는다(찾기 칸에 글을 치는 중에도 Ctrl · Alt · F5는 단축키다).
public sealed partial class MainWindow
{
    /// <summary>단축키의 표 — 화면이 하는 일과 안내서의 표가 이것을 따른다.</summary>
    internal static readonly IReadOnlyList<Shortcut> Shortcuts =
    [
        new("Ctrl+N", "새 프로젝트", "어디서나"),
        new("Ctrl+O", "폴더 추가(이미 있는 프로젝트)", "어디서나"),
        new("Alt+←", "프로젝트 목록으로", "어디서나"),
        new("F5", "새로 고침 — 툴의 새 판을 묻고 폴더를 다시 읽는다", "어디서나"),
        new("↑ · ↓", "줄 고르기", "프로젝트 목록"),
        new("Enter", "고른 줄 열기(찾기 칸에서는 맞는 첫 줄)", "프로젝트 목록"),
        new("Ctrl+F", "찾기 칸으로", "프로젝트 목록"),
        new("Esc", "찾기 칸 비우기 · 지우기를 그만두기", "프로젝트 목록 · 툴"),
        new("Ctrl+1 ~ 4", "쓰기 · 재료 · 연출 · 몸짓", "작업대"),
        new("Ctrl+5", "배역 · 장면 배정", "작업대"),
        new("Ctrl+R", "▶ 재생", "작업대"),
    ];

    private void WireKeys() => AddHandler(KeyDownEvent, (_, e) => e.Handled = OnKey(e.Key, e.KeyModifiers), RoutingStrategies.Tunnel);

    /// <summary>키 하나를 받는다 — 단축키면 그 일을 하고 <c>true</c>. 시험이 부른다.</summary>
    internal bool OnKey(Key key, KeyModifiers modifiers)
    {
        if (_session is null)
        {
            return false;
        }

        bool ctrl = modifiers == KeyModifiers.Control;
        bool alt = modifiers == KeyModifiers.Alt;
        bool none = modifiers == KeyModifiers.None;

        switch (key)
        {
            case Key.N when ctrl:
                PickNewProject();
                return true;
            case Key.O when ctrl:
                AddFolder();
                return true;
            case Key.Left when alt:
                Navigate(Screen.Projects);
                return true;
            case Key.F5 when none:
                _ = RefreshAsync();
                return true;
        }

        return _screen switch
        {
            Screen.Projects => OnProjectsKey(key, ctrl, none),
            Screen.Workbench => OnWorkbenchKey(key, ctrl),
            Screen.Library or Screen.Market or Screen.Studio => false,
            _ => OnToolsKey(key, none),
        };
    }

    private bool OnProjectsKey(Key key, bool ctrl, bool none)
    {
        switch (key)
        {
            case Key.F when ctrl && _rowsHost is not null:
                _search.Focus();
                _search.SelectAll();
                return true;
            case Key.Down when none:
                return MoveSelection(+1);
            case Key.Up when none:
                return MoveSelection(-1);
            case Key.Enter when none:
                // 단추 · 다른 칸에 놓인 Enter는 그것의 것이다.
                if (FocusManager?.GetFocusedElement() is Button or ComboBox || (FocusManager?.GetFocusedElement() is TextBox box && box != _search))
                {
                    return false;
                }

                CardView? target = _selectedRow ?? (_search.IsFocused ? _projectRows.FirstOrDefault(row => row.Primary is not null) : null);

                if (target?.Primary is null)
                {
                    return false;
                }

                target.Open();
                return true;
            case Key.Escape when none && !string.IsNullOrEmpty(_search.Text):
                _search.Text = string.Empty;
                return true;
            default:
                return false;
        }
    }

    /// <summary>↑ · ↓ — 열 수 있는 줄 사이를 옮겨 고른다.</summary>
    private bool MoveSelection(int step)
    {
        List<CardView> openable = _projectRows.Where(row => row.Primary is not null).ToList();

        if (openable.Count == 0)
        {
            return false;
        }

        int index = _selectedRow is null ? (step > 0 ? 0 : openable.Count - 1) : Math.Clamp(openable.IndexOf(_selectedRow) + step, 0, openable.Count - 1);
        SelectRow(openable[index]);
        return true;
    }

    private bool OnWorkbenchKey(Key key, bool ctrl)
    {
        if (!ctrl)
        {
            return false;
        }

        if (key is Key.D5 or Key.NumPad5 && _toolRow.Buttons.Contains("배정") && _toolRow.IsEnabled("배정"))
        {
            _toolRow.Click("배정");
            return true;
        }

        int slot = key switch
        {
            Key.D1 or Key.NumPad1 => 0,
            Key.D2 or Key.NumPad2 => 1,
            Key.D3 or Key.NumPad3 => 2,
            Key.D4 or Key.NumPad4 => 3,
            _ => -1,
        };

        if (slot >= 0 && slot < WorkbenchView.Order.Count)
        {
            string label = WorkbenchView.Order[slot].Label;

            if (_toolRow.Buttons.Contains(label))
            {
                _toolRow.Click(label);
            }

            return true;
        }

        if (key == Key.R && _toolRow.Buttons.Contains("▶ 재생"))
        {
            if (_toolRow.IsEnabled("▶ 재생"))
            {
                _toolRow.Click("▶ 재생");
            }
            else
            {
                SetStatus($"재생할 수 없다 — {_session!.Workbench()?.Play.Sub}");
            }

            return true;
        }

        return false;
    }

    private bool OnToolsKey(Key key, bool none)
    {
        if (key == Key.Escape && none && _pending is not null)
        {
            CancelReview();
            return true;
        }

        if (key == Key.Escape && none && _confirmRemove is not null)
        {
            CancelRemove();
            return true;
        }

        return false;
    }
}
