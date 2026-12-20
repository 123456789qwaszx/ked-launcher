#if K05_ASSETS
using Avalonia.Controls;

namespace Kl.App;

public sealed partial class MainWindow
{
    // 일반 빌드에는 포함하지 않는다. 별도 Application이나 도구 등록을 시작하지 않는다.
    internal Func<string, Control> CreateAssets { get; set; } = folder => Sa.App.AssetsView.ForProject(folder);
    private Control? _assetsView;
    private string? _assetsFolder;

    private void SyncAssetsProject()
    {
        var folder = _session!.Project()?.Project?.Folder;
        _navButtons["리소스"].IsEnabled = folder is not null;
        if (_assetsFolder != folder) CloseAssets();
        _assetsFolder = folder;
        if (folder is null && _screen == Screen.Assets) _screen = Screen.Projects;
    }

    // ClearHandles는 다시 그리는 카드만 비운다. 같은 작품은 탭에서 떼었다가 다시 붙인다.
    private Control AssetsBody()
    {
        if (_assetsView != null) return _assetsView;
        try
        {
            return _assetsView = CreateAssets(_assetsFolder!);
        }
        catch (Exception e)
        {
            return Page(new TextBlock
            {
                Text = $"Story Assets를 열 수 없습니다. {e.GetBaseException().Message}\n" +
                    "리소스를 다시 누르거나 프로젝트 작업대에서 독립 실행하세요.",
                TextWrapping = Avalonia.Media.TextWrapping.Wrap, Foreground = Look.Text
            });
        }
    }

    private void CloseAssets()
    {
        if (_body.Child == _assetsView) _body.Child = null;
        (_assetsView as IDisposable)?.Dispose();
        _assetsView = null;
        _assetsFolder = null;
    }
}
#endif
