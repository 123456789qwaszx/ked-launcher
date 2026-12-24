using System.Collections.Concurrent;
using System.Text.Json;

namespace Kl.Core;

public sealed record DialogueResult(string Screen, string Digest, string State, string? Property = null, string? Reason = null)
{
    internal bool Valid() => Screen == "dialogue" && Digest != null && TemplateBinding.Digest(Digest)
        && (State is "pending" or "displayed" && Property == null && Reason == null ||
            State == "rejected" && Property is "image" or "bottom" or "size" or "dialogue" or "dateTop" or "initialRapport"
            && Reason is { Length: > 0 and <= 240 } && !Reason.Any(char.IsControl));
}

public sealed class DialogueDocument
{
    internal DialogueDocument(ProjectView project, TemplateBinding binding, DialogueDesign design, DialogueData data, bool previewSupported)
    {
        Project = project;
        Binding = binding;
        Draft = new(design, data.Values);
        Data = data;
        PreviewSupported = previewSupported;
    }

    public bool PreviewSupported { get; }
    internal ProjectView Project { get; }
    internal TemplateBinding Binding { get; }
    internal DialogueData Data { get; set; }
    public string Revision => Data.Revision;
    public string? Warning => Data.Warning;
    public DialogueDraft Draft { get; }
}

public sealed partial class LauncherSession
{
    private InstalledTemplate Pinned(ProjectView project, TemplateBinding binding)
    {
        var root = project.Folder;
        EnsureProject(root);
        if (IsInstalledTemplate(root) || root.StartsWith(_paths.SamplesDirectory + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase) || !CheckTemplateMarker(root))
            throw new InvalidDataException("편집할 내 작품과 템플릿 표식을 확인하세요.");
        if (Project()?.Project is not { } current || current.Folder != root)
            throw new InvalidDataException("현재 작품이 변경되었습니다.");
        // 전체 Unity 빌드는 설치·실행·배포 시 검사한다. 편집 중에는 캐시를 건너뛰고 명세와 그림을 다시 검사한다.
        var choice = SelectionOf(current, false, out _, refreshEditor: true);
        if (choice.Problem != null) throw new InvalidDataException(choice.Problem);
        if (choice.Binding != binding || choice.Package == null) throw new InvalidDataException("고정한 게임 판이 변경되었습니다.");
        return choice.Package;
    }

    public (DialogueDocument? Document, string? Problem) OpenDialogue(ProjectView project, PlayerSelection choice)
    {
        if (choice.Problem != null) return (null, choice.Problem);
        const string unsupported = "이 버전에서는 대화 화면을 편집할 수 없습니다.";
        if (choice.Binding is not { } binding || choice.Package?.Manifest.EditVersion != 1) return (null, unsupported);
        try
        {
            var game = Pinned(project, binding);
            if (game.Dialogue is not { } spec) return (null, unsupported);
            var dir = _templates.Folder(binding.TemplateId, binding.Version);
            byte[]? Preview(string? relative)
            {
                if (relative == null) return null;
                try { return DialoguePicture.Read(ContentUnit.Resolve(project.Folder, relative), preview: true).Bytes; }
                catch (Exception e) when (ContentError(e)) { return null; }
            }
            var design = new DialogueDesign(spec,
                DialoguePicture.Read(ContentUnit.Resolve(dir, DialogueData.FrameFile)),
                DialoguePicture.Read(ContentUnit.Resolve(dir, DialogueData.PlateFile)),
                Preview(spec.Background), Preview(spec.Portrait));
            var data = DialogueData.Read(project.Folder, spec, forEditing: true);
            return (new(project, binding, design, data, game.Manifest.Features.Contains("previewLine")), null);
        }
        catch (Exception e) when (CastingError(e)) { return (null, "게임 구성 확인 필요 · " + e.Message); }
    }

    public string? CheckDialogue(DialogueDocument doc)
    {
        try
        {
            var game = Pinned(doc.Project, doc.Binding);
            var saved = DialogueData.Read(doc.Project.Folder, game.Dialogue!);
            return saved.Hash == doc.Data.Hash ? saved.Warning : "작품 설정이 변경되었습니다. 다시 열어 확인하세요.";
        }
        catch (Exception e) when (CastingError(e)) { return e.Message; }
    }

    public string? SaveDialogue(DialogueDocument doc)
    {
        try
        {
            RequireStableProject(doc.Project.Folder);
            var package = Pinned(doc.Project, doc.Binding);
            if (package.Dialogue != doc.Draft.Design.Spec) return "대화 화면 명세가 변경되었습니다.";
            var before = DialogueData.Read(doc.Project.Folder, package.Dialogue, forEditing: true);
            if (doc.Draft.Current.BrokenImage != null) return "손상된 대화창 그림을 교체하거나 기본값으로 복원하세요.";
            if (before.Hash != doc.Data.Hash) return "작품 설정이 외부에서 바뀌었습니다. 다시 열어 확인하세요.";
            if (doc.Draft.Dirty) doc.Data = doc.Data.Write(doc.Project.Folder, doc.Draft.Current);
            doc.Draft.MarkSaved();
            return null;
        }
        catch (Exception e) when (CastingError(e)) { return "게임 구성 저장 실패 · " + e.Message; }
    }

    private sealed record DialogueReceipt(string? Request, DialogueResult Report);
    private readonly ConcurrentDictionary<(TemplateBinding, string), DialogueReceipt> _results = new();
    private string FeedbackFile(TemplateBinding pin, string digest) => ContentUnit.Resolve(_paths.Root,
        $"cache/dialogue/{pin.ProjectId}/{pin.TargetId}/{pin.Fingerprint}/{digest}.json");

    // 표시 완료는 현재 실행에서 확인한다. 거절 결과는 작품 밖에 남겨 재시작 후 같은 수정본을 보호한다.
    private void ReportDialogue(string folder, TemplateBinding pin, string request, DialogueResult result)
    {
        var key = (pin, result.Digest);
        if (result.State == "pending") return;
        if (_results.TryGetValue(key, out var previous) && previous.Request == request && previous.Report == result) return;
        if (!PlayerLink.IsRunning(folder)) return;
        try
        {
            if (!MatchesDialogue(folder, pin, result.Digest)) return;
            _results[key] = new(request, result);
            var file = FeedbackFile(pin, result.Digest);
            if (result.State == "displayed") File.Delete(file);
            if (result.State != "rejected") return;
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            string tmp = file + "." + Guid.NewGuid().ToString("N");
            File.WriteAllBytes(tmp, JsonSerializer.SerializeToUtf8Bytes(result, PlayerTemplate.Json));
            File.Move(tmp, file, true);
        }
        catch (Exception e) when (ContentError(e)) { /* 읽기 전용 설치에서는 현재 세션의 확인만 보존한다. */ }
    }

    private DialogueResult? Feedback(TemplateBinding binding, string digest)
    {
        if (_results.TryGetValue((binding, digest), out var receipt)) return receipt.Report;
        var file = FeedbackFile(binding, digest);
        if (!File.Exists(file)) return null;
        if (new FileInfo(file).Length > 4096) throw new InvalidDataException("게임 구성 확인 기록이 손상되었습니다.");
        var saved = JsonSerializer.Deserialize<DialogueResult>(File.ReadAllBytes(file), PlayerTemplate.Json);
        if (saved is not { State: "rejected" } || !saved.Valid() || saved.Digest != digest)
            throw new InvalidDataException("게임 구성 확인 기록이 손상되었습니다.");
        return _results.GetOrAdd((binding, digest), new DialogueReceipt(null, saved)).Report;
    }

    private static bool MatchesDialogue(string root, TemplateBinding pin, string digest)
    {
        if (!CheckTemplateMarker(root)) return false;
        var file = ContentUnit.Resolve(root, SelectionFile);
        if (new FileInfo(file) is not { Exists: true, Length: <= PlayerTemplate.Limit }) return false;
        return TemplateBinding.Read(File.ReadAllBytes(file)) == pin &&
            (DialogueData.CurrentHash(root) ?? CastingFile.Hash([])) == digest;
    }

    public DialogueResult? DialogueStatus(DialogueDocument doc) => InspectDialogue(doc).Result;
}
