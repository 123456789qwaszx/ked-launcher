using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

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
        new("F5", "새로 고침 — 도구 업데이트 확인 및 폴더 다시 읽기", "어디서나"),
        new("↑ · ↓", "줄 고르기", "프로젝트 목록"),
        new("Enter", "고른 줄 열기(찾기 칸에서는 맞는 첫 줄)", "프로젝트 목록"),
        new("Ctrl+F", "찾기 칸으로", "프로젝트 목록 · 소재 폴더"),
        new("Esc", "미리 듣기 정지 · 검색어 지우기 · 생성 화면 닫기 · 확인 취소", "프로젝트 · 소재 폴더 · 도구"),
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

        if (_creation?.Busy == true) return false;
        switch (key)
        {
            case Key.F when ctrl && _screen == Screen.Materials:
                MaterialSearch.Focus();
                MaterialSearch.SelectAll();
                return true;
            case Key.Escape when none && _screen == Screen.Materials:
                if (FocusManager?.GetFocusedElement() is ComboBox { IsDropDownOpen: true }) return false;
                if (_playingMaterial != null) StopMaterialAudio();
                else if (!string.IsNullOrEmpty(MaterialSearch.Text)) MaterialSearch.Text = "";
                else return false;
                return true;
            case Key.F5 when none && _screen == Screen.Materials:
                Rebuild();
                return true;
            case Key.Escape when none && _screen == Screen.ProjectResources:
                if (FocusManager?.GetFocusedElement() is ComboBox { IsDropDownOpen: true }) return false;
                Navigate(Screen.Projects);
                return true;
            case Key.F5 when none && _screen == Screen.ProjectResources:
                Rebuild();
                return true;
            case Key.Escape when none && _creation != null:
                if (FocusManager?.GetFocusedElement() is ComboBox { IsDropDownOpen: true }) return false;
                Navigate(_creation.Origin);
                return true;
            case Key.N when ctrl:
                PickNewProject();
                return true;
            case Key.O when ctrl:
                AddFolder();
                return true;
            case Key.Escape when none && _screen == Screen.Templates:
            case Key.Left when alt && _screen == Screen.Templates:
                BackFromTemplate();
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
            Screen.Tools => OnToolsKey(key, none),
            _ => false,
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

                CardView? target = _search.IsFocused ? _projectRows.FirstOrDefault(row => row.Primary is not null) : _selectedRow;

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
