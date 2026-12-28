namespace Kl.Core;

public sealed partial class LauncherSession
{
    public string? ShowProjectResourceLocation(string project, ContentUnit unit)
    {
        try
        {
            // 목록을 읽은 뒤 자료가 삭제되거나 링크로 바뀔 수 있으므로 클릭 시 다시 확인한다.
            EnsureProject(project);
            unit.Validate();
            var path = ContentUnit.Resolve(project, unit.Target);
            if (!unit.IsFolder) return ShowFileLocation(path);
            return Directory.Exists(path) ? ShowFolder(path) : "폴더를 찾을 수 없습니다. 새로 고침해 주세요.";
        }
        catch (Exception e) when (ContentError(e)) { return e.Message; }
    }

    public string? ShowFileLocation(string path)
    {
        try
        {
            if (!Path.IsPathFullyQualified(path) || !File.Exists(path))
                return "파일을 찾을 수 없습니다. 새로 고침해 주세요.";
            ContentUnit.RejectLink(path);
            if (!OperatingSystem.IsWindows()) return ShowFolder(Path.GetDirectoryName(path)!);

            // 파일 연결 프로그램을 실행하지 않고 Windows 탐색기에서 해당 항목을 선택한다.
            var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (windows.Length == 0) return "Windows 탐색기를 찾을 수 없습니다.";
            return _starter.Start(Path.Combine(windows, "explorer.exe"), windows, ["/select,", path]).Problem;
        }
        catch (Exception e) when (ContentError(e)) { return e.Message; }
    }
}
