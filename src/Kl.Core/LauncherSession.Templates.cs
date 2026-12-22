namespace Kl.Core;

public sealed record TemplateEntry(string Id, string Version, InstalledTemplate? Package, string? Problem);

public sealed partial class LauncherSession
{
    private readonly TemplateStore _templates;

    // 공식 배포와 동봉본은 호출자가 따로 받은 manifest 지문을 반드시 대조한다.
    public (InstalledTemplate? Package, string? Problem) InstallTemplate(string source, string? expectedFingerprint = null,
        CancellationToken cancellation = default)
    {
        try { return (_templates.Install(source, expectedFingerprint, cancellation), null); }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { return (null, "설치를 취소했습니다."); }
        catch (Exception e) when (CastingError(e)) { return (null, "템플릿 설치 실패 · " + e.Message); }
    }

    public IReadOnlyList<TemplateEntry> TemplateList()
    {
        var entries = new List<TemplateEntry>();
        try
        {
            if (!Directory.Exists(_templates.Root)) return entries;
            foreach (string folder in Directory.EnumerateDirectories(_templates.Root).Order(StringComparer.Ordinal))
            {
                string id = Path.GetFileName(folder);
                if (!TemplateManifest.ValidId(id)) continue;
                ContentUnit.RejectLink(folder);
                foreach (string path in Directory.EnumerateDirectories(folder).Order(StringComparer.Ordinal))
                {
                    string version = Path.GetFileName(path);
                    if (!ToolVersion.TryParse(version, out _)) continue;
                    try { entries.Add(new(id, version, _templates.Read(id, version, null, false), null)); }
                    catch (Exception e) when (CastingError(e)) { entries.Add(new(id, version, null, e.Message)); }
                }
            }
        }
        catch (Exception e) when (CastingError(e)) { entries.Add(new("", "", null, e.Message)); }
        return entries;
    }

    public string? RemoveTemplate(string id, string version)
    {
        try
        {
            string folder = _templates.Folder(id, version);
            if (_player.Uses(folder) || _state.Projects.Any(root => PlayerLink.IsRunning(root) &&
                ReadEditableProject(root).Project is { } p && SelectedPlayer(p).Binding is { } b &&
                b.TemplateId == id && b.Version == version))
                return "이 판을 사용 중인 게임을 먼저 닫으세요.";
            _templates.Remove(id, version);
            return null;
        }
        catch (Exception e) when (CastingError(e)) { return "제거 실패 · " + e.Message; }
    }

    private bool IsInstalledTemplate(string path) => Path.GetFullPath(path).StartsWith(
        Path.Combine(_paths.Root, "templates") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    public ProjectRead CreateTemplateProject(InstalledTemplate selected, string parent, string name, bool fromSample = false)
        => CreateTemplateCopy(selected, parent, name, fromSample, false);

    private ProjectRead CreateTemplateCopy(InstalledTemplate selected, string parent, string name, bool fromSample, bool temporary)
    {
        try
        {
            var m = selected.Manifest;
            var package = _templates.Read(m.TemplateId, m.Version, selected.Fingerprint, true);
            string source = ContentUnit.Resolve(_templates.Folder(m.TemplateId, m.Version), fromSample ? SampleFolderName : "Starter");
            var original = KedProject.Read(source);
            return original.Project == null ? original : CopyProject(original.Project, parent, name, package, temporary);
        }
        catch (Exception e) when (CastingError(e)) { return new(null, e.Message); }
    }

    public string? ChangeTemplateVersion(ProjectView project, PlayerSelection previous, InstalledTemplate selected)
    {
        try
        {
            EnsureProject(project.Folder);
            var selection = SelectedPlayer(project);
            if (selection.Binding is not { } old || selection.Revision != previous.Revision || old != previous.Binding)
                return "작품의 선택을 다시 확인하세요. 구형 작품은 변환하지 않습니다.";
            if (old.TemplateId != selected.Manifest.TemplateId) return "게임 규칙이 다릅니다. 별도 작품을 만드세요.";
            if (WorkspaceInUse(project.Folder)) return "게임과 편집기를 먼저 닫으세요.";
            var next = old with { Version = selected.Manifest.Version, Fingerprint = selected.Fingerprint };
            var package = _templates.Read(next.TemplateId, next.Version, next.Fingerprint, true);
            package.Check(KedProject.Read(project.Folder).Project!, next);
            using var batch = new CastingBatch(project.Folder);
            string file = Path.Combine(batch.Root, SelectionFile);
            File.WriteAllBytes(file, System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(next, PlayerTemplate.Json));
            batch.Add(file, ContentUnit.Resolve(project.Folder, SelectionFile), selection.Revision);
            if (WorkspaceInUse(project.Folder)) return "게임과 편집기를 먼저 닫으세요.";
            batch.Commit();
            return null;
        }
        catch (Exception e) when (CastingError(e)) { return e.Message; }
    }
}
