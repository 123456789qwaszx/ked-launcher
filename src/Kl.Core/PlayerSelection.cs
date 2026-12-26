namespace Kl.Core;

public sealed record PlayerSelection(InstalledTemplate? Package, string? Problem, string? Revision, TemplateBinding? Binding);

public sealed partial class LauncherSession
{
    private PlayerSelection SelectionOf(ProjectView project, bool verify, out string? executable, bool refreshEditor = false)
    {
        executable = null;
        string? revision = null;
        TemplateBinding? binding = null;
        try
        {
            string path = ContentUnit.Resolve(project.Folder, KedProject.FileName);
            if (new FileInfo(path).Length > 65536) throw new InvalidDataException("프로젝트 명세가 너무 큽니다.");
            var bytes = File.ReadAllBytes(path);
            var manifest = KedProject.Parse(bytes);
            if (manifest != project.Manifest) throw new InvalidDataException("프로젝트가 변경되었습니다. 다시 여세요.");
            revision = CastingFile.Hash(bytes);
            binding = manifest.Binding;
            var package = _templates.Read(binding.TemplateId, binding.Version, binding.Fingerprint, verify, refreshEditor);
            package.Check(project, binding);
            executable = ContentUnit.Resolve(_templates.Folder(binding.TemplateId, binding.Version), package.Manifest.Executable);
            return new(package, null, revision, binding);
        }
        catch (Exception e) when (CastingError(e))
        {
            return new(null, $"템플릿을 확인하세요 · {e.Message}", revision, binding);
        }
    }

    public PlayerSelection SelectedPlayer(ProjectView project) => SelectionOf(project, false, out _);
}
