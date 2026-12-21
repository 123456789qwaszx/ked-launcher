using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Platform.Storage;
using Kl.Core;

namespace Kl.App;

internal sealed partial class CompanionWindow
{
    internal ContextMenu ProjectMenu { get; } = new() { Placement = PlacementMode.Bottom };

    private void ChooseProject(bool play)
    {
        if (ProjectMenu.IsOpen) return;
        ProjectMenu.Items.Clear();
        void Option(string label, Action action, string? tip = null)
        {
            var item = new MenuItem { Header = label };
            if (tip != null) ToolTip.SetTip(item, tip);
            item.Click += (_, _) => action();
            ProjectMenu.Items.Add(item);
        }

        var recent = _session.ProjectRows().Where(row => row.CanOpen).Take(6).ToArray();
        foreach (var row in recent)
            Option(play ? row.Name + " 실행" : row.Name, () => SelectProject(row.Folder, play), row.Folder);
        if (recent.Length > 0) ProjectMenu.Items.Add(new Separator());
        if (!recent.Any(row => row.IsSample))
            Option(play ? "견본 게임 실행" : "견본 열기", () => SelectProject(null, play));
        Option(play ? "작품 폴더 선택 후 실행…" : "작품 폴더 열기…", () => PickProject(play));
        ProjectMenu.Items.Add(new Separator());
        Option("전체 목록 · 새 프로젝트", () => ShowManager(Screen.Projects));
        Option("Player 설치 · 도구 관리", () => ShowManager(Screen.Tools));
        ProjectMenu.Open(play ? _game : _project);
    }

    private async void PickProject(bool play)
    {
        try
        {
            var picked = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "ked-project.json이 있는 작품 폴더 선택",
                AllowMultiple = false
            });
            if (!IsVisible || picked.Count == 0) return;
            if (picked[0].TryGetLocalPath() is { } folder) SelectProject(folder, play);
            else Note("이 컴퓨터에서 열 수 있는 작품 폴더를 선택하세요.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            Note("폴더를 열지 못했습니다. 관리에서 폴더를 추가하세요.");
        }
    }

    // 실행 의도는 이번 메뉴 선택에만 적용한다. 취소한 뒤 관리에서 연 작품은 자동 실행하지 않는다.
    private void SelectProject(string? folder, bool play)
    {
        if (_session.Saving || _manager?.OwnedWindows.Any(w => w.IsVisible) == true ||
            _manager?.CanChangeProject(folder) == false)
        {
            Note("저장 또는 관리 창의 작업을 먼저 마치세요.");
            return;
        }
        ProjectRead read = folder == null ? _session.OpenSample() : _session.OpenProject(folder);
        Refresh();
        if (read.Project is not { } project)
        {
            Note(read.Problem ?? "작품을 열지 못했습니다. 관리에서 작품을 확인하세요.");
            return;
        }
        if (_manager?.Screen is Screen.Workbench or Screen.Projects) _manager.Navigate(Screen.Workbench);
        if (play) Play();
        else Note(project.Name + " 선택됨" + (_state == GameState.Closed ? " · 게임 열기를 누르세요." : ""));
    }
}
