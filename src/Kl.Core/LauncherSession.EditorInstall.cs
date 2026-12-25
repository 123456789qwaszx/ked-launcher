using System.Diagnostics;

namespace Kl.Core;

public sealed partial class LauncherSession
{
    private static readonly string[] EditorFiles = ["KedTemplateEditor.exe", "KedTemplateEditor.dll",
        "Kte.Core.dll", "KedTemplateEditor.runtimeconfig.json"];

    private static void ValidateEditor(string folder)
    {
        foreach (var name in EditorFiles)
            if (!File.Exists(ContentUnit.Resolve(folder, name)))
                throw new InvalidDataException($"배포 폴더에 {name} 파일이 없습니다.");
    }

    public (bool Exists, string Status) TemplateEditorStatus()
    {
        try
        {
            var folder = ContentUnit.Resolve(_paths.Root, "tools/template-editor");
            if (!Directory.Exists(folder)) return (false, "미설치");
            ValidateEditor(folder);
            var version = FileVersionInfo.GetVersionInfo(Path.Combine(folder, "KedTemplateEditor.dll")).ProductVersion;
            return (true, string.IsNullOrWhiteSpace(version) ? "설치됨" : $"설치됨 · {version.Split('+')[0]}");
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            return (true, $"확인 필요 · {e.Message}");
        }
    }

    // 직접 선택한 배포본만 복사한다. 성공하면 이전 설치본을 보관한 경로를 돌려준다.
    public string? InstallTemplateEditor(string source)
    {
        if (WriteProblem != null) throw new InvalidOperationException(WriteProblem);
        if (EditingTemplate) throw new InvalidOperationException("템플릿 편집을 종료한 뒤 다시 시도하세요.");
        var target = ContentUnit.Resolve(_paths.Root, "tools/template-editor");
        var tools = _paths.ToolsDirectory;
        source = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source));
        static bool ContainsFolder(string parent, string child) =>
            child.Equals(parent, StringComparison.OrdinalIgnoreCase) ||
            child.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        if (Path.GetPathRoot(source) == source || ContainsFolder(source, tools) || ContainsFolder(tools, source))
            throw new InvalidDataException("런처의 tools 폴더와 분리된 배포 폴더를 선택하세요.");
        for (DirectoryInfo? dir = new(source); dir?.Parent != null; dir = dir.Parent)
            ContentUnit.RejectLink(dir.FullName);
        ValidateEditor(source);

        var id = Guid.NewGuid().ToString("N");
        var stage = Path.Combine(tools, "editor-stage-" + id);
        string? backup = null;
        try
        {
            CopyEditor(source, stage);
            ValidateEditor(stage);
            if (Directory.Exists(target))
            {
                backup = Path.Combine(tools, "editor-backup-" + id);
                Directory.Move(target, backup);
            }
            try { Directory.Move(stage, target); }
            catch
            {
                if (backup != null) Directory.Move(backup, target);
                throw;
            }
            return backup;
        }
        finally
        {
            if (Directory.Exists(stage)) Directory.Delete(stage, recursive: true);
        }
    }

    private static void CopyEditor(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var entry in Directory.EnumerateFileSystemEntries(source))
        {
            ContentUnit.RejectLink(entry);
            var path = Path.Combine(destination, Path.GetFileName(entry));
            if (Directory.Exists(entry)) CopyEditor(entry, path);
            else File.Copy(entry, path);
        }
    }
}
