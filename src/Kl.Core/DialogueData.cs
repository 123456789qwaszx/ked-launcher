using System.Text.Json;
using System.Text.Json.Nodes;

namespace Kl.Core;

// 편집 세대 1. 명세와 기본 그림은 템플릿 지문에, 교체 그림은 작품 설정의 내용 주소에 묶인다.
internal sealed record DialogueData(JsonObject Root, DialogueValues Values, string? Hash, string? Warning)
{
    internal const string SpecFile = "Editor/dialogue.json";
    internal const string FrameFile = "Editor/dialogue_box.png";
    internal const string PlateFile = "Editor/speaker_nameplate.png";
    internal const string FileName = "game/ui/overrides.json";
    // Player가 원문 바이트로 응답 지문을 계산한다. 공통 시험 자료와 같은 LF로 저장한다.
    private static readonly JsonSerializerOptions OutputJson = new(ContractJson.Options) { NewLine = "\n" };
    internal static string ImagePath(string hash) => $"game/ui/images/{hash}.png";
    internal string Revision => Hash ?? CastingFile.Hash([]);
    private string? DamagedHash { get; init; }

    private static byte[] Bytes(string file)
    {
        using var input = File.OpenRead(file);
        if (input.Length > 65536) throw new InvalidDataException("게임 구성 파일은 64 KiB 이하여야 합니다.");
        var bytes = new byte[input.Length];
        input.ReadExactly(bytes);
        return bytes;
    }

    internal static DialogueSpec Descriptor(string root, bool verify)
    {
        var spec = ParseDescriptor(Bytes(ContentUnit.Resolve(root, SpecFile)));
        if (verify)
        {
            DialoguePicture.Read(ContentUnit.Resolve(root, FrameFile));
            DialoguePicture.Read(ContentUnit.Resolve(root, PlateFile));
        }
        return spec;
    }

    internal static DialogueSpec ParseDescriptor(byte[] bytes)
    {
        static bool Within(DialogueRange r, int min, int max)
            => r.Min >= min && r.Max <= max && r.Allows(r.Default);
        try
        {
            var spec = JsonSerializer.Deserialize<DialogueSpec>(bytes, ContractJson.Options);
            if (spec is not { Format: "ked-dialogue/1" } || !Within(spec.Bottom, 0, 600) || !Within(spec.Size, 8, 100))
                throw new InvalidDataException("기준 크기와 범위를 확인하세요.");
            void Asset(string? path, string dir)
            {
                if (path == null) return;
                ContentUnit.CheckPath(path);
                if (!path.StartsWith("assets/" + dir + "/", StringComparison.Ordinal) || !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("미리보기 자료의 상대 경로를 확인하세요.");
            }
            Asset(spec.Background, "backgrounds");
            Asset(spec.Portrait, "portraits");
            if (spec.DateTop is { } date && (!Within(date, 0, 220) || date.Apply is not ("immediate" or "nextScene")) ||
                spec.InitialRapport is { } rule && (!Within(rule, 0, 2) || rule.Apply != "newGame") ||
                spec.Speaker is { Length: > 60 } || spec.Sample is { Length: > 600 })
                throw new InvalidDataException("공개 항목의 범위와 적용 시점을 확인하세요.");
            return spec;
        }
        catch (Exception e) when (e is JsonException or IOException or InvalidDataException)
        {
            throw new InvalidDataException("대화 화면 편집 명세 손상 · " + e.Message, e);
        }
    }

    internal static string? CurrentHash(string root)
    {
        var file = ContentUnit.Resolve(root, FileName);
        return Path.Exists(file) ? CastingFile.Hash(Bytes(file)) : null;
    }

    internal static DialogueData Read(string root, DialogueSpec spec, bool forEditing = false)
    {
        var path = ContentUnit.Resolve(root, FileName);
        if (!Path.Exists(path)) return new(new JsonObject { ["formatVersion"] = 1, ["dialogue"] = new JsonObject() }, new(), null, null);
        var bytes = Bytes(path);
        if (JsonNode.Parse(bytes, documentOptions: new() { AllowDuplicateProperties = false, MaxDepth = 8 }) is not JsonObject obj ||
            obj["formatVersion"] is not JsonValue v || !v.TryGetValue<int>(out var version) || version != 1 ||
            obj["dialogue"] is not JsonObject props)
            throw new InvalidDataException("게임 구성 형식을 확인하세요. 기존 설정은 유지됩니다.");
        int? ReadNumber(JsonObject source, string key, DialogueRange range)
        {
            if (!source.ContainsKey(key)) return null;
            if (source[key] is JsonValue value && value.TryGetValue<int>(out int number) && range.Allows(number)) return number;
            throw new InvalidDataException($"게임 구성 {key} 값은 {range.Min}–{range.Max} 범위의 정수여야 합니다.");
        }
        DialoguePicture? picture = null;
        string? broken = null, damagedHash = null;
        if (props.ContainsKey("image"))
        {
            if (props["image"] is not JsonValue image || !image.TryGetValue<string>(out var relative) ||
                relative.Split('/') is not ["game", "ui", "images", var name] ||
                !TemplateBinding.Digest(Path.GetFileNameWithoutExtension(name)) || !name.EndsWith(".png", StringComparison.Ordinal))
                throw new InvalidDataException("대화창 배경 그림 경로가 잘못되었습니다.");
            // 경로·링크 검사는 복구 모드에도 적용한다. 재생·사본·배포는 손상된 참조를 허용하지 않는다.
            var resolved = ContentUnit.Resolve(root, relative);
            byte[]? png = null;
            try
            {
                png = DialoguePicture.Load(resolved);
                picture = DialoguePicture.Decode(resolved, png);
                if (relative != ImagePath(picture.Hash)) throw new InvalidDataException("대화창 배경 그림 지문이 다릅니다.");
            }
            catch (Exception e) when (forEditing && e is InvalidDataException or FileNotFoundException or DirectoryNotFoundException or EndOfStreamException)
            {
                // 정상 PNG의 지문 불일치나 과대 파일은 덮어쓰지 않는다.
                if (picture == null && png != null) damagedHash = CastingFile.Hash(png);
                picture = null;
                broken = name;
            }
        }
        bool unknown = obj.Any(k => k.Key is not ("formatVersion" or "dialogue") &&
            !(k.Key == "dateTop" && spec.DateTop != null) && !(k.Key == "initialRapport" && spec.InitialRapport != null)) ||
            props.Any(k => k.Key is not ("image" or "bottom" or "size"));
        return new(obj, new(picture, ReadNumber(props, "bottom", spec.Bottom), ReadNumber(props, "size", spec.Size),
                spec.DateTop == null ? null : ReadNumber(obj, "dateTop", spec.DateTop),
                spec.InitialRapport == null ? null : ReadNumber(obj, "initialRapport", spec.InitialRapport)) { BrokenImage = broken }, CastingFile.Hash(bytes),
            unknown ? "이 판이 지원하지 않는 항목을 보존했습니다. 해당 판에서 확인한 뒤 내보내세요." : null)
            { DamagedHash = damagedHash };
    }

    internal DialogueData Write(string root, DialogueValues next)
    {
        using var batch = new CastingBatch(root);
        var result = Stage(root, next, batch);
        batch.Commit();
        return result;
    }

    internal DialogueData Stage(string root, DialogueValues next, CastingBatch batch)
    {
        if (next.BrokenImage != null)
            throw new InvalidDataException("손상된 대화창 그림을 교체하거나 기본값으로 복원하세요.");
        var obj = (JsonObject)Root.DeepClone();
        var props = (JsonObject)obj["dialogue"]!;
        void Change(string key, JsonNode? value)
        {
            if (value == null) props.Remove(key);
            else props[key] = value;
        }
        if (next.Image is { } image)
        {
            var path = ImagePath(image.Hash);
            string target = ContentUnit.Resolve(root, path);
            var repair = Values.BrokenImage == Path.GetFileName(path) ? DamagedHash : null;
            if (File.Exists(target) && repair == null)
            {
                if (DialoguePicture.Read(target).Hash != image.Hash)
                    throw new InvalidDataException("같은 경로의 대화창 그림이 변경되었습니다.");
            }
            else
            {
                var stage = Path.Combine(batch.Root, "picture.png");
                File.WriteAllBytes(stage, image.Bytes);
                if (DialoguePicture.Read(stage).Hash != image.Hash) throw new InvalidDataException("선택한 그림이 변경되었습니다.");
                batch.Add(stage, target, repair);
            }
            Change("image", path);
        }
        else Change("image", null);
        Change("bottom", next.Bottom);
        Change("size", next.Size);
        // 이 판이 해석하지 못하는 키는 그대로 둔다. 실제로 읽었거나 새로 설정한 값만 갱신한다.
        if (next.DateTop.HasValue) obj["dateTop"] = next.DateTop.Value;
        else if (Values.DateTop.HasValue) obj.Remove("dateTop");
        if (next.InitialRapport.HasValue) obj["initialRapport"] = next.InitialRapport.Value;
        else if (Values.InitialRapport.HasValue) obj.Remove("initialRapport");
        var bytes = JsonSerializer.SerializeToUtf8Bytes(obj, OutputJson);
        if (bytes.Length > 65536) throw new InvalidDataException("게임 구성 파일이 너무 큽니다.");
        var config = Path.Combine(batch.Root, "overrides.json");
        File.WriteAllBytes(config, bytes);
        batch.Add(config, ContentUnit.Resolve(root, FileName), Hash);
        return new(obj, next, CastingFile.Hash(bytes), Warning);
    }
}
