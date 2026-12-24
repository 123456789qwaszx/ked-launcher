namespace Kl.Core;

// 편집 견본은 실행 파일과 설치 지문이 없다. 실제 작품과 설치 목록에 등록하지 않는다.
public sealed class TemplateExample
{
    internal TemplateExample(string folder, DialogueDesign design, DialogueData data)
    {
        Folder = folder;
        Data = data;
        Draft = new(design, data.Values);
    }

    public UserTemplate? Owner { get; internal init; }
    internal string Folder { get; }
    internal DialogueData Data { get; set; }
    public DialogueDraft Draft { get; }
    public string? Warning => Data.Warning;
}

public sealed partial class LauncherSession
{
    private static byte[] ExampleAsset(string family, string name)
    {
        if (family is not ("Classic" or "Cycle")) throw new InvalidDataException("지원하지 않는 편집 견본입니다.");
        using var stream = typeof(LauncherSession).Assembly.GetManifestResourceStream($"Kl.Core.Examples.{family}.{name}")
            ?? throw new InvalidDataException("견본 자료가 없습니다.");
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    public static byte[] ExampleCover(string family) => ExampleAsset(family, "background.png");

    public TemplateExample OpenExample(string family)
    {
        byte[] Read(string file) => ExampleAsset(family, file);
        DialoguePicture Picture(string name) => DialoguePicture.Decode(name, Read(name));
        var spec = DialogueData.ParseDescriptor(Read("dialogue.json"));
        var design = new DialogueDesign(spec, Picture("dialogue_box.png"), Picture("speaker_nameplate.png"),
            ExampleCover(family), Read("portrait.png"));
        string folder = ContentUnit.Resolve(_paths.Root, $"examples/{family}");
        return new(folder, design, DialogueData.Read(folder, spec, forEditing: true));
    }

    private static string FamilyOf(DialogueDocument doc) => CatalogTemplate.Family(doc.Binding.TemplateId);

    public bool HasExample(DialogueDocument doc) =>
        doc.Binding.TemplateId is CatalogTemplate.Classic or CatalogTemplate.Cycle &&
        File.Exists(Path.Combine(_paths.Root, "examples", FamilyOf(doc), DialogueData.FileName));

    // 명시적으로 바꾼 항목만 이력 한 건으로 가져온다. 작품 파일과 ID는 여기서 건드리지 않는다.
    public string? ImportExample(DialogueDocument doc)
    {
        try
        {
            var example = OpenExample(FamilyOf(doc));
            var saved = example.Draft.Saved;
            if (example.Warning != null || saved.BrokenImage != null) return "편집 견본의 저장 상태를 확인하세요.";
            if (saved == new DialogueValues()) return "견본에 따로 저장한 값이 없습니다.";
            var current = doc.Draft.Current;
            doc.Draft.Change(current with
            {
                Image = saved.Image ?? current.Image,
                Bottom = saved.Bottom ?? current.Bottom,
                Size = saved.Size ?? current.Size,
                DateTop = saved.DateTop ?? current.DateTop,
                InitialRapport = saved.InitialRapport ?? current.InitialRapport,
            });
            return null;
        }
        catch (ArgumentOutOfRangeException) { return "이 설치 버전에서 지원하지 않는 견본 설정이 있습니다."; }
        catch (Exception e) when (CastingError(e)) { return "견본 설정을 가져올 수 없습니다 · " + e.Message; }
    }

    public string? SaveExample(TemplateExample example)
    {
        try
        {
            if (!example.Draft.Dirty) return null;
            string path = example.Owner is { } owner ? DraftPath(owner) :
                ContentUnit.Resolve(_paths.Root, "examples/" + Path.GetFileName(example.Folder));
            if (path != example.Folder || DialogueData.CurrentHash(path) != example.Data.Hash)
                return "편집본이 변경되었습니다. 다시 열어 확인하세요.";
            example.Data = example.Data.Write(path, example.Draft.Current);
            example.Draft.MarkSaved();
            return null;
        }
        catch (Exception e) when (CastingError(e)) { return "편집본 저장 실패 · " + e.Message; }
    }
}
