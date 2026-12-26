using System.Text.Json;

namespace Kl.Core;

public sealed record UserTemplate(Guid Id, string Name, string BaseId, string BaseVersion, string Fingerprint)
{
    public bool Uses(InstalledTemplate game) => game.Manifest.TemplateId == BaseId &&
        game.Manifest.Version == BaseVersion && game.Fingerprint == Fingerprint;
}

public sealed record UserRelease(UserTemplate Template, int Number, string Digest)
{
    public string Label => $"{Template.Name} · v{Number}";
}

public sealed partial class LauncherSession
{
    // Player의 고정된 실행 규격과 별도로, 런처에서 선택한 화면 버전을 기록한다.
    private const string LayoutPin = "ked-layout.json";
    private const string Metadata = "template.json";
    private const string ReleaseFile = "version.json";
    private string UserRoot => ContentUnit.Resolve(_paths.Root, "user-templates");
    private string Home(Guid id) => ContentUnit.Resolve(UserRoot, id.ToString("N"));

    private static T ReadLayout<T>(string root, string file) where T : class
    {
        var path = ContentUnit.Resolve(root, file);
        if (new FileInfo(path).Length > 8192) throw new InvalidDataException("템플릿 정보가 너무 큽니다.");
        return JsonSerializer.Deserialize<T>(File.ReadAllBytes(path), ContractJson.Options)
            ?? throw new InvalidDataException("템플릿 정보를 확인하세요.");
    }

    private static void WriteLayout(string path, object value) =>
        File.WriteAllBytes(path, JsonSerializer.SerializeToUtf8Bytes(value, ContractJson.Options));

    private static bool ValidName(string? name) => !string.IsNullOrWhiteSpace(name) &&
        name.Length <= 48 && !name.Any(char.IsControl);

    private UserTemplate ReadUser(Guid id)
    {
        var item = ReadLayout<UserTemplate>(Home(id), Metadata);
        if (item.Id != id || !ValidName(item.Name) || !TemplateBinding.ValidId(item.BaseId) ||
            !ToolVersion.TryParse(item.BaseVersion, out _) || item.Fingerprint is not { Length: 64 } ||
            !TemplateBinding.Digest(item.Fingerprint)) throw new InvalidDataException("사용자 템플릿 정보가 손상되었습니다.");
        return item;
    }

    private string DraftPath(UserTemplate item)
    {
        if (ReadUser(item.Id) != item) throw new InvalidDataException("템플릿이 변경되었습니다. 다시 열어 주세요.");
        return ContentUnit.Resolve(Home(item.Id), "draft");
    }

    public IReadOnlyList<UserTemplate> UserTemplates()
    {
        var result = new List<UserTemplate>();
        try
        {
            if (Directory.Exists(UserRoot))
                foreach (var path in Directory.EnumerateDirectories(UserRoot))
                    if (Guid.TryParseExact(Path.GetFileName(path), "N", out var id))
                        try { result.Add(ReadUser(id)); }
                        catch (Exception e) when (CastingError(e)) { /* 다른 사본은 계속 표시한다. */ }
        }
        catch (Exception e) when (CastingError(e)) { }
        return result.OrderBy(t => t.Name).ToArray();
    }

    public UserTemplate CreateUserTemplate(InstalledTemplate source, string name)
    {
        if (WriteProblem != null) throw new IOException(WriteProblem);
        name = name.Trim();
        if (!ValidName(name) || UserTemplates().Any(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("중복되지 않는 이름을 1~48자로 입력하세요.");
        var m = source.Manifest;
        if (_templates.Read(m.TemplateId, m.Version, source.Fingerprint, false).Dialogue == null)
            throw new InvalidDataException("이 템플릿은 화면 편집을 지원하지 않습니다.");
        var item = new UserTemplate(Guid.NewGuid(), name, m.TemplateId, m.Version, source.Fingerprint);
        using var batch = new CastingBatch(UserRoot);
        var stage = Directory.CreateDirectory(Path.Combine(batch.Root, "copy")).FullName;
        Directory.CreateDirectory(Path.Combine(stage, "draft"));
        WriteLayout(Path.Combine(stage, Metadata), item);
        batch.Add(stage, Home(item.Id));
        batch.Commit();
        return item;
    }

    public TemplateExample OpenUserTemplate(UserTemplate item)
    {
        var draft = DraftPath(item);
        var game = _templates.Read(item.BaseId, item.BaseVersion, item.Fingerprint, false, refreshEditor: true);
        var spec = game.Dialogue ?? throw new InvalidDataException("편집 명세가 없습니다.");
        var dir = _templates.Folder(item.BaseId, item.BaseVersion);
        byte[]? Preview(string? path)
        {
            if (path == null) return null;
            try { return DialoguePicture.Read(ContentUnit.Resolve(dir, SampleFolderName + "/" + path), true).Bytes; }
            catch (Exception e) when (ContentError(e)) { return null; }
        }
        var design = new DialogueDesign(spec with { InitialRapport = null },
            DialoguePicture.Read(ContentUnit.Resolve(dir, DialogueData.FrameFile)),
            DialoguePicture.Read(ContentUnit.Resolve(dir, DialogueData.PlateFile)),
            Preview(spec.Background), Preview(spec.Portrait));
        return new(draft, design, DialogueData.Read(draft, design.Spec)) { Owner = item };
    }

    private string ReleasePath(UserTemplate item, int number) => ContentUnit.Resolve(Home(item.Id), $"v{number}");

    public IReadOnlyList<UserRelease> Releases(UserTemplate item)
    {
        var result = new List<UserRelease>();
        try
        {
            foreach (var dir in Directory.EnumerateDirectories(Home(item.Id), "v*"))
            {
                if (!int.TryParse(Path.GetFileName(dir).AsSpan(1), out int n) || n <= 0) continue;
                try
                {
                    var release = ReadLayout<UserRelease>(ReleasePath(item, n), ReleaseFile);
                    if (release.Template == item && release.Number == n && release.Digest is { Length: 64 })
                        result.Add(release);
                }
                catch (Exception e) when (CastingError(e)) { }
            }
        }
        catch (Exception e) when (CastingError(e)) { }
        return result.OrderByDescending(t => t.Number).ToArray();
    }

    public UserRelease PublishTemplate(UserTemplate item)
    {
        if (WriteProblem != null) throw new IOException(WriteProblem);
        if (_editing.ContainsKey(item.Id.ToString("N"))) throw new InvalidOperationException("편집기를 먼저 닫으세요.");
        using var lease = LockCopy(item);
        var draft = OpenUserTemplate(item);
        int number = checked((Releases(item).FirstOrDefault()?.Number ?? 0) + 1);
        using var batch = new CastingBatch(Home(item.Id));
        var stage = Directory.CreateDirectory(Path.Combine(batch.Root, "snapshot")).FullName;
        var data = DialogueData.Read(stage, draft.Draft.Design.Spec).Write(stage, draft.Draft.Saved);
        var release = new UserRelease(item, number, data.Revision);
        WriteLayout(Path.Combine(stage, ReleaseFile), release);
        batch.Add(stage, ReleasePath(item, number));
        batch.Commit();
        return release;
    }

    // 기존 프로젝트의 화면 설정은 사용자 템플릿 해제 시 복원한다. 게임 규칙은 건드리지 않는다.
    private sealed record LayoutSelection(UserRelease Release, int? Bottom, int? Size, int? DateTop, string? Image);

    private static LayoutSelection? LayoutOf(string folder)
    {
        if (!File.Exists(ContentUnit.Resolve(folder, LayoutPin))) return null;
        var pin = ReadLayout<LayoutSelection>(folder, LayoutPin);
        if (pin.Release?.Template == null || !ValidName(pin.Release.Template.Name) ||
            pin.Image != null && !TemplateBinding.Digest(pin.Image))
            throw new InvalidDataException("프로젝트의 화면 버전 정보를 확인하세요.");
        return pin;
    }

    public static UserRelease? SelectedLayout(string folder)
    {
        try { return LayoutOf(folder)?.Release; }
        catch (Exception e) when (CastingError(e)) { return null; }
    }

    private void StageLayout(string folder, InstalledTemplate game, UserRelease? next, CastingBatch batch)
    {
        var file = ContentUnit.Resolve(folder, LayoutPin);
        var hash = CastingBatch.Fingerprint(file);
        var old = LayoutOf(folder);
        if (old == null && next == null) return;
        var spec = game.Dialogue ?? throw new InvalidDataException("먼저 기존 원본 화면으로 복원하세요.");
        var current = DialogueData.Read(folder, spec);
        var values = current.Values;
        if (next != null)
        {
            var item = next.Template;
            if (!item.Uses(game) || ReadUser(item.Id) != item || next.Number <= 0)
                throw new InvalidDataException("원본 템플릿 버전이 다릅니다.");
            var path = ReleasePath(item, next.Number);
            var data = DialogueData.Read(path, spec);
            if (ReadLayout<UserRelease>(path, ReleaseFile) != next || data.Hash != next.Digest)
                throw new InvalidDataException("확정본이 변경되었습니다. 적용을 중단했습니다.");
            var pin = old == null ? new LayoutSelection(next, values.Bottom, values.Size, values.DateTop, values.Image?.Hash)
                : old with { Release = next };
            var stage = Path.Combine(batch.Root, LayoutPin);
            WriteLayout(stage, pin);
            batch.Add(stage, file, hash);
            values = data.Values with { InitialRapport = values.InitialRapport };
        }
        else if (old != null)
        {
            var image = old.Image == null ? null : DialoguePicture.Read(ContentUnit.Resolve(folder, DialogueData.ImagePath(old.Image)));
            if (image?.Hash != old.Image || old.Bottom is int b && !spec.Bottom.Allows(b) ||
                old.Size is int s && !spec.Size.Allows(s) || old.DateTop is int d && spec.DateTop?.Allows(d) != true)
                throw new InvalidDataException("기존 화면 설정을 복원할 수 없습니다.");
            values = new(image, old.Bottom, old.Size, old.DateTop, values.InitialRapport);
            batch.Remove(file, hash!);
        }
        current.Stage(folder, values, batch);
    }
}
