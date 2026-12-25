using Avalonia.Controls;
using Kl.Core;

namespace Kl.App;

// 툴 화면에서 누른 뒤의 일 — 새로 고침 · 받기 · 취소 · 실행 · 판 고르기 · 지우기. 결과는 알림 줄에, 화면은 다시 짓는다.
public sealed partial class MainWindow
{
    private readonly Dictionary<string, Download> _downloads = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (ToolVersion Version, string Reason)> _failedInstalls = new(StringComparer.Ordinal);
    private (string Tool, ToolVersion Version)? _confirmRemove;
    private bool _refreshing;

    /// <summary>받는 중인 툴 하나 — 취소의 손잡이와 진행을 보일 컨트롤(카드를 다시 지을 때마다 새로 꽂힌다).</summary>
    private sealed class Download
    {
        public CancellationTokenSource Cancel { get; } = new();

        public DownloadProgress Progress { get; set; }

        public ProgressBar? Bar { get; set; }

        public TextBlock? Text { get; set; }

        /// <summary>받는 판 — 상태 칸이 "0.4.1 받는 중"으로 적는다.</summary>
        public ToolVersion? Version { get; set; }
    }

    /// <summary>받는 중인 툴 — 시험이 본다.</summary>
    internal IReadOnlyCollection<string> Downloading => _downloads.Keys;

    private Task _refreshTask = Task.CompletedTask;

    internal Task RefreshAsync(bool quiet = false) => _refreshing ? _refreshTask : _refreshTask = RefreshCoreAsync(quiet);

    private async Task RefreshCoreAsync(bool quiet)
    {
        if (_session is null || !CanChange)
        {
            return;
        }

        _changeResult = null;
        _confirmRemove = null;
        if (_session.Offline)
        {
            if (!quiet) SetStatus("오프라인 모드에서는 업데이트를 확인할 수 없습니다.");
            if (_screen == Screen.Tools) Rebuild();
            return;
        }
        _refreshing = true;
        const string checking = "업데이트 확인 중…";
        if (!quiet) SetStatus(checking);

        if (_screen == Screen.Tools)
        {
            Rebuild();   // 「새로 고침」을 끈다
        }

        try
        {
            await _session.RefreshAsync(CancellationToken.None);
            _checkedAt = DateTime.Now;
            if (!quiet && StatusText == checking)
            {
                int unknown = _session.Cards().Count(card => card.CheckFailed);
                var failures = new List<string>();
                if (unknown > 0) failures.Add($"도구 {unknown}개");
                if (_session.LauncherReleases is { Problem: not null } or { Latest: null } or { NeedsNewerLauncher: true }) failures.Add("런처");
                SetStatus(failures.Count == 0 ? $"업데이트 확인 완료 · {_checkedAt:HH:mm}"
                    : $"{string.Join(", ", failures)}의 최신 버전을 확인하지 못했습니다. 설치된 도구는 계속 사용할 수 있습니다.");
            }
        }
        finally
        {
            _refreshing = false;
            _confirmRemove = null;
            // 시작할 때의 자동 조회가 프로젝트 선택이나 자료 검색을 끊지 않게 한다.
            if (quiet && _screen is not (Screen.Tools or Screen.Workbench))
            {
                PaintToolsDot();
                ShowUpdateNotice();
            }
            else Rebuild();
        }
    }

    private async void StartInstall(string tool) => await InstallAsync(tool);

    internal async Task<InstallResult> InstallAsync(string tool, ToolChange? expected = null)
    {
        if (_session is null || _downloads.ContainsKey(tool) || (expected is null && !CanInstall))
        {
            return new InstallResult(InstallOutcome.Failed, "다른 작업이 진행 중입니다.");
        }

        _changeResult = null;
        _failedInstalls.Remove(tool);
        ToolVersion? version = expected?.Version ?? _session.Cards().FirstOrDefault(c => c.Tool == tool)?.Available;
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
            result = await _session.InstallAsync(tool, progress, download.Cancel.Token, expected);
        }
        finally
        {
            _downloads.Remove(tool);
            download.Cancel.Dispose();
        }

        // 이름은 다시 짓기 전에 읽는다 — 처음 깔린 툴은 이름이 받을 판의 것에서 깔린 판의 것으로 바뀐다.
        string title = ToolTitle(tool);
        if (result.Outcome == InstallOutcome.Failed && version is { } failed)
            _failedInstalls[tool] = (failed, result.Reason ?? "설치 파일을 확인하세요.");
        Rebuild();

        SetStatus(result.Outcome switch
        {
            InstallOutcome.Installed => $"{title} — 설치 완료",
            InstallOutcome.AlreadyInstalled => $"{title} — 이미 설치됨",
            InstallOutcome.Canceled => $"{title} — 설치 취소",
            _ => $"{title} — 설치 실패 · {result.Reason}",
        });
        return result;
    }

    private static void ShowProgress(Download download)
    {
        if (download.Bar is null || download.Text is null)
        {
            return;
        }

        DownloadProgress progress = download.Progress;
        string what = download.Version is { } version ? $"{version} 받는 중" : "받는 중";

        if (progress.Total is > 0)
        {
            download.Bar.IsIndeterminate = false;
            download.Bar.Value = (double)progress.Received / progress.Total.Value;
            download.Text.Text = $"{download.Bar.Value:P0} · {Megabytes(progress.Received)}";
            ToolTip.SetTip(download.Text, $"{what} · {Megabytes(progress.Received)} / {Megabytes(progress.Total.Value)}");
        }
        else
        {
            download.Bar.IsIndeterminate = true;
            download.Text.Text = progress.Received > 0 ? $"{what} · {Megabytes(progress.Received)}" : what + "…";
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
        SetStatus(result.Ok ? $"{ToolTitle(tool)} — 프로젝트 없이 실행" : $"{ToolTitle(tool)} — {result.Reason}");
    }

    private void PickVersion(string tool, ToolVersion version)
    {
        if (!CanChange) return;
        _changeResult = null;
        var problem = _session?.Pick(tool, version);
        _confirmRemove = null;
        Rebuild();
        if (problem != null) SetStatus(problem);
    }

    /// <summary>「이 판 지우기…」 — 곧바로 지우지 않고 그 줄의 상태 칸에서 한 번 더 묻는다(「지우기」 · 「그만두기」).</summary>
    private void AskRemove(string tool, ToolVersion version)
    {
        if (!CanChange) return;
        _changeResult = null;
        _confirmRemove = (tool, version);
        Rebuild();
        SetStatus($"{ToolTitle(tool)} {version} — 삭제하려면 해당 버전 옆의 삭제를 누르세요.");
    }

    private void CancelRemove()
    {
        _confirmRemove = null;
        Rebuild();
        SetStatus("삭제를 취소했습니다.");
    }

    /// <summary>묻고 난 뒤의 「지우기」 — 고른 판의 폴더를 지운다. 묻지 않은 판은 지우지 않는다.</summary>
    private void RemoveVersion(string tool, ToolVersion version)
    {
        if (_session is null || _confirmRemove != (tool, version))
        {
            return;
        }

        _confirmRemove = null;
        string title = ToolTitle(tool);
        RemoveResult result = _session.Remove(tool, version);
        Rebuild();
        SetStatus(result.Ok ? $"{title} {version} — 삭제 완료" : $"{title} {version} — {result.Reason}");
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
        _stopUpdates = true;
        foreach (var pending in _templateAdds.Values.ToArray()) pending.Cancel();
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
