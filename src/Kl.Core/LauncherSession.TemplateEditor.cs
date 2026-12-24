using System.Diagnostics;
using System.Text.Json.Nodes;

namespace Kl.Core;

internal sealed record EditRequest(string Format, string SessionId, string CopyId, string DisplayName,
    string BaseId, string BaseVersion, string BaseFingerprint, string Input, string Draft, string Result);
internal sealed record EditResult(string SessionId, int Revision, string Digest);

public sealed partial class LauncherSession
{
    private string Sessions => ContentUnit.Resolve(_paths.Root, "edit-sessions");
    private string EditorExe => ContentUnit.Resolve(_paths.Root, "tools/template-editor/KedTemplateEditor.exe");
    private readonly Dictionary<string, UserTemplate?> _editing = [];
    public bool EditingTemplate => _editing.Count != 0;

    public string? PendingEdits()
    {
        try
        {
            if (Directory.Exists(Sessions) && Directory.EnumerateDirectories(Sessions).Any(dir =>
                Guid.TryParseExact(Path.GetFileName(dir), "N", out _) &&
                File.Exists(ContentUnit.Resolve(dir, "session.json"))))
                return "회수되지 않은 편집 세션을 확인하세요 · " + Sessions;
            return null;
        }
        catch (Exception e) when (CastingError(e)) { return e.Message; }
    }

    private FileStream LockCopy(UserTemplate item) =>
        new(ContentUnit.Resolve(Home(item.Id), "edit.lock"), FileMode.OpenOrCreate, FileAccess.Write, FileShare.None,
            1, FileOptions.DeleteOnClose);

    internal sealed record Transfer(string Folder, EditRequest Request, TemplateExample Source, string Key, FileStream? Lease);

    internal Transfer BeginEdit(string family, UserTemplate? item)
    {
        if (WriteProblem != null) throw new IOException(WriteProblem);
        var key = item?.Id.ToString("N") ?? family;
        if (!_editing.TryAdd(key, item)) throw new InvalidOperationException("이미 편집 중입니다.");
        FileStream? lease = null;
        try
        {
            if (item != null) lease = LockCopy(item);
            var source = item == null ? OpenExample(family) : OpenUserTemplate(item);
            var design = source.Draft.Design;
            var id = Guid.NewGuid().ToString("N");
            var folder = Directory.CreateDirectory(ContentUnit.Resolve(Sessions, id)).FullName;
            var input = Directory.CreateDirectory(Path.Combine(folder, "input/Editor")).FullName;
            WriteLayout(Path.Combine(input, "dialogue.json"), design.Spec with { InitialRapport = null });
            File.WriteAllBytes(Path.Combine(input, "dialogue_box.png"), design.Frame.Bytes);
            File.WriteAllBytes(Path.Combine(input, "speaker_nameplate.png"), design.Plate.Bytes);
            if (design.Background != null) File.WriteAllBytes(Path.Combine(folder, "input/background.png"), design.Background);
            if (design.Portrait != null) File.WriteAllBytes(Path.Combine(folder, "input/portrait.png"), design.Portrait);
            var draft = Directory.CreateDirectory(Path.Combine(folder, "draft")).FullName;
            if (source.Data.Hash != null)
            {
                var file = Path.Combine(draft, DialogueData.FileName);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.Copy(ContentUnit.Resolve(source.Folder, DialogueData.FileName), file);
                if (DialogueData.CurrentHash(draft) != source.Data.Hash) throw new IOException("편집본이 변경되었습니다.");
                if (source.Data.Values.Image is { } image)
                {
                    Directory.CreateDirectory(Path.Combine(draft, "game/ui/images"));
                    File.WriteAllBytes(Path.Combine(draft, DialogueData.ImagePath(image.Hash)), image.Bytes);
                }
            }
            var request = new EditRequest("ked-template-edit-session/1", id, item == null ? id : key,
                item?.Name ?? family + " 편집 연습", item?.BaseId ?? family, item?.BaseVersion ?? "1.0.0",
                item?.Fingerprint ?? design.Frame.Hash, "input", "draft", "result.json");
            WriteLayout(Path.Combine(folder, "session.json"), request);
            return new(folder, request, source, key, lease);
        }
        catch { lease?.Dispose(); _editing.Remove(key); throw; }
    }

    internal string CompleteEdit(Transfer edit, int exit)
    {
        try
        {
            if (exit != 0) throw new IOException($"편집기 종료 코드 {exit}");
            var folder = ContentUnit.Resolve(Sessions, edit.Request.SessionId);
            if (ReadLayout<EditRequest>(folder, "session.json") != edit.Request)
                throw new InvalidDataException("편집 세션이 변경되었습니다.");
            var message = "변경 사항이 없습니다.";
            if (Path.Exists(ContentUnit.Resolve(folder, "result.json")))
            {
                var result = ReadLayout<EditResult>(folder, "result.json");
                var current = edit.Source.Owner is { } item ? OpenUserTemplate(item) : OpenExample(edit.Key);
                if (current.Data.Hash != edit.Source.Data.Hash) throw new IOException("외부에서 편집본이 변경되었습니다.");
                var spec = current.Draft.Design.Spec with { InitialRapport = null };
                var data = DialogueData.Read(ContentUnit.Resolve(folder, "draft"), spec);
                if (result.SessionId != edit.Request.SessionId || result.Revision < 1 || data.Hash == null ||
                    result.Digest != data.Hash) throw new InvalidDataException("저장 결과가 일치하지 않습니다.");

                // 기존에 있던 미지원 항목은 변경 없이 보존한다.
                JsonObject Protected(DialogueData source)
                {
                    var root = (JsonObject)source.Root.DeepClone();
                    if (spec.DateTop != null) root.Remove("dateTop");
                    foreach (var field in new[] { "bottom", "size", "image" })
                        root["dialogue"]!.AsObject().Remove(field);
                    return root;
                }
                if (!JsonNode.DeepEquals(Protected(current.Data), Protected(data)))
                    throw new InvalidDataException("지원하지 않는 항목이 변경되었습니다.");
                current.Data.Write(current.Folder, data.Values with { InitialRapport = current.Data.Values.InitialRapport });
                message = "편집본을 저장했습니다.";
            }
            try { Directory.Delete(folder, true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            { return $"{message} 임시 폴더 정리 실패 · {folder}"; }
            return message;
        }
        finally { edit.Lease?.Dispose(); _editing.Remove(edit.Key); }
    }

    public async Task<string> EditTemplateAsync(string family, UserTemplate? item)
    {
        Transfer? edit = null;
        try
        {
            var exe = EditorExe;
            if (!File.Exists(exe)) return "템플릿 편집기를 설치하세요 · " + exe;
            edit = BeginEdit(family, item);
            using var process = Process.Start(new ProcessStartInfo(exe)
            {
                UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe)!,
                ArgumentList = { "--session", Path.Combine(edit.Folder, "session.json") }
            }) ?? throw new IOException("편집기 실행 실패");
            await process.WaitForExitAsync();
            return CompleteEdit(edit, process.ExitCode);
        }
        catch (Exception e) when (CastingError(e))
        {
            if (edit == null) return e.Message;
            edit.Lease?.Dispose();
            _editing.Remove(edit.Key);
            return $"{e.Message} · 복구 자료 {edit.Folder}";
        }
    }
}
