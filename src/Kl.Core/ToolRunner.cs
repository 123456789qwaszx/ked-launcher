using System.Diagnostics;

namespace Kl.Core;

/// <summary>프로세스를 여는 바깥 — 시험은 가짜를 꽂는다.</summary>
public interface IProcessStarter
{
    /// <summary>열지 못하면 까닭을 돌려준다.</summary>
    string? Start(string fileName, string workingDirectory);

    /// <summary>주소를 브라우저로 연다.</summary>
    string? Open(string url);
}

public sealed class SystemProcessStarter : IProcessStarter
{
    public string? Start(string fileName, string workingDirectory)
        => Run(new ProcessStartInfo(fileName) { WorkingDirectory = workingDirectory, UseShellExecute = false });

    public string? Open(string url)
        => Run(new ProcessStartInfo(url) { UseShellExecute = true });

    private static string? Run(ProcessStartInfo info)
    {
        try
        {
            using Process? process = Process.Start(info);
            return null;
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return exception.Message;
        }
    }
}

public sealed record RunResult(bool Ok, string? Reason = null);

/// <summary>깔린 판을 연다(docs/SPEC.md §6) — 작업 폴더는 그 판의 폴더, 인자는 없다. 끝나기를 기다리지 않는다.</summary>
public sealed class ToolRunner(IProcessStarter starter)
{
    public RunResult Run(InstalledVersion installed)
    {
        if (!installed.Manifest.Packages.TryGetValue(ToolInstaller.Platform, out ReleasePackage? package))
        {
            return new RunResult(false, "이 PC용 꾸러미가 아니다");
        }

        string path = Path.Combine(installed.Directory, package.Run);

        if (!File.Exists(path))
        {
            return new RunResult(false, $"이 판이 망가졌다 — {package.Run}이 없다. 판을 지우고 다시 받는다");
        }

        return starter.Start(path, installed.Directory) is { } problem
            ? new RunResult(false, $"열지 못했다 — {problem}")
            : new RunResult(true);
    }
}
