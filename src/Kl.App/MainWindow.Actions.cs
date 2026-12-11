using Avalonia.Controls;
using Kl.Core;

namespace Kl.App;

// 툴 화면에서 누른 뒤의 일 — 새로 고침 · 받기 · 취소 · 실행 · 판 고르기 · 지우기. 결과는 알림 줄에, 화면은 다시 짓는다.
public sealed partial class MainWindow
{
    private readonly Dictionary<string, Download> _downloads = new(StringComparer.Ordinal);
    private (string Tool, ToolVersion Version)? _confirmRemove;
    private bool _refreshing;

    /// <summary>받는 중인 툴 하나 — 취소의 손잡이와 진행을 보일 컨트롤(카드를 다시 지을 때마다 새로 꽂힌다).</summary>
    private sealed class Download
    {
        public CancellationTokenSource Cancel { get; } = new();

        public DownloadProgress Progress { get; set; }

        public ProgressBar? Bar { get; set; }

        public TextBlock? Text { get; set; }
    }

    /// <summary>받는 중인 툴 — 시험이 본다.</summary>
    internal IReadOnlyCollection<string> Downloading => _downloads.Keys;

    internal async Task RefreshAsync()
    {
        if (_session is null || _refreshing)
        {
            return;
        }

        _refreshing = true;
        SetStatus("새 판을 확인하는 중…");

        if (_screen == Screen.Tools)
        {
            Rebuild();   // 「새로 고침」을 끈다
        }

        try
        {
            await _session.RefreshAsync(CancellationToken.None);
            SetStatus($"새 판을 확인했다 — {DateTime.Now:HH:mm}");
        }
        finally
        {
            _refreshing = false;
            _confirmRemove = null;
            Rebuild();
        }
    }

    private async void StartInstall(string tool) => await InstallAsync(tool);

    internal async Task InstallAsync(string tool)
    {
        if (_session is null || _downloads.ContainsKey(tool))
        {
            return;
        }

        Download download = new();
        _downloads[tool] = download;
        _confirmRemove = null;
        Rebuild();
        SetStatus($"{ToolTitle(tool)} — 받는 중…");

        Progress<DownloadProgress> progress = new(value =>
        {
            download.Progress = value;
            ShowProgress(download);
        });

        InstallResult result;

        try
        {
            result = await _session.InstallAsync(tool, progress, download.Cancel.Token);
        }
        finally
        {
            _downloads.Remove(tool);
            download.Cancel.Dispose();
        }

        // 이름은 다시 짓기 전에 읽는다 — 처음 깔린 툴은 이름이 받을 판의 것에서 깔린 판의 것으로 바뀐다.
        string title = ToolTitle(tool);
        Rebuild();

        SetStatus(result.Outcome switch
        {
            InstallOutcome.Installed => $"{title} — 깔았다",
            InstallOutcome.AlreadyInstalled => $"{title} — 이미 깔려 있다",
            InstallOutcome.Canceled => $"{title} — 받기를 그만두었다",
            _ => $"{title} — 깔지 못했다: {result.Reason}",
        });
    }

    private static void ShowProgress(Download download)
    {
        if (download.Bar is null || download.Text is null)
        {
            return;
        }

        DownloadProgress progress = download.Progress;

        if (progress.Total is > 0)
        {
            download.Bar.IsIndeterminate = false;
            download.Bar.Value = (double)progress.Received / progress.Total.Value;
            download.Text.Text = $"{Megabytes(progress.Received)} / {Megabytes(progress.Total.Value)}";
        }
        else
        {
            download.Bar.IsIndeterminate = true;
            download.Text.Text = progress.Received > 0 ? Megabytes(progress.Received) : "받는 중…";
        }
    }

    private static string Megabytes(long bytes) => $"{bytes / 1048576.0:0.0} MB";

    private void RunTool(string tool)
    {
        if (_session is null)
        {
            return;
        }

        RunResult result = _session.Run(tool);
        SetStatus(result.Ok ? $"{ToolTitle(tool)} — 열었다" : $"{ToolTitle(tool)} — {result.Reason}");
    }

    private void PickVersion(string tool, ToolVersion version)
    {
        _session?.Pick(tool, version);
        _confirmRemove = null;
        Rebuild();
    }

    /// <summary>지우기는 두 번 눌러야 한다 — 처음은 묻고, 같은 판을 한 번 더 누르면 지운다.</summary>
    private void RemoveVersion(string tool, ToolVersion version)
    {
        if (_session is null)
        {
            return;
        }

        if (_confirmRemove != (tool, version))
        {
            _confirmRemove = (tool, version);
            Rebuild();
            SetStatus($"{ToolTitle(tool)} {version} — 지우려면 한 번 더 누른다(툴의 설정은 남는다)");
            return;
        }

        _confirmRemove = null;
        string title = ToolTitle(tool);
        RemoveResult result = _session.Remove(tool, version);
        Rebuild();
        SetStatus(result.Ok ? $"{title} {version} — 지웠다" : $"{title} {version} — {result.Reason}");
    }

    private void OpenPage(string url)
    {
        if (_session?.OpenPage(url) is { } problem)
        {
            SetStatus($"브라우저를 열지 못했다 — {problem}");
        }
    }

    private void OpenSelfPage()
    {
        if (_session?.SelfPage is { } url)
        {
            OpenPage(url);
        }
    }

    private void CancelDownloads()
    {
        foreach (Download download in _downloads.Values.ToList())
        {
            try
            {
                download.Cancel.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // 막 끝난 받기다.
            }
        }
    }

    /// <summary>알림 줄에 쓸 툴의 이름 — 카드의 이름, 없으면 저장소 이름.</summary>
    private string ToolTitle(string tool)
        => _views.FirstOrDefault(v => v.Tool == tool)?.Lines.FirstOrDefault() is { Length: > 0 } title ? title : tool;
}
