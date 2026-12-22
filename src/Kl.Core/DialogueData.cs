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
    internal static string ImagePath(string hash) => $"game/ui/images/{hash}.png";
    internal string Revision => Hash ?? CastingFile.Hash([]);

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
        static bool Within(DialogueRange r, int min, int max)
            => r.Min >= min && r.Max <= max && r.Allows(r.Default);
        try
        {
            var spec = JsonSerializer.Deserialize<DialogueSpec>(Bytes(ContentUnit.Resolve(root, SpecFile)), PlayerTemplate.Json);
            if (spec is not { Format: "ked-dialogue/1" } || !Within(spec.Bottom, 0, 600) || !Within(spec.Size, 8, 100))
                throw new InvalidDataException("기준 크기와 범위를 확인하세요.");
            void Asset(string? path, string dir)
            {
                if (path == null) return;
                ContentUnit.CheckPath(path);
                if (!path.StartsWith("assets/" + dir + "/", StringComparison.Ordinal) || !path.EndsWith(".png", StringComparison.Ordinal))
                    throw new InvalidDataException("미리보기 자료의 상대 경로를 확인하세요.");
            }
            Asset(spec.Background, "backgrounds");
            Asset(spec.Portrait, "portraits");
            if (verify)
            {
                DialoguePicture.Read(ContentUnit.Resolve(root, FrameFile));
                DialoguePicture.Read(ContentUnit.Resolve(root, PlateFile));
            }
            return spec;
        }
        catch (Exception e) when (e is JsonException or IOException or InvalidDataException)
        {
            throw new InvalidDataException("대화 화면 편집 명세 손상 · " + e.Message, e);
        }
    }

    internal static DialogueData Read(string root, DialogueSpec spec)
    {
        var path = ContentUnit.Resolve(root, FileName);
        if (!Path.Exists(path)) return new(new JsonObject { ["formatVersion"] = 1, ["dialogue"] = new JsonObject() }, new(), null, null);
        var bytes = Bytes(path);
        if (JsonNode.Parse(bytes, documentOptions: new() { AllowDuplicateProperties = false, MaxDepth = 8 }) is not JsonObject obj ||
            obj["formatVersion"] is not JsonValue v || !v.TryGetValue<int>(out var version) || version != 1 ||
            obj["dialogue"] is not JsonObject props)
            throw new InvalidDataException("게임 구성 형식을 확인하세요. 기존 설정은 유지됩니다.");
        int? ReadNumber(string key, DialogueRange range)
        {
            if (!props.ContainsKey(key)) return null;
            if (props[key] is JsonValue value && value.TryGetValue<int>(out int number) && range.Allows(number)) return number;
            throw new InvalidDataException($"대화 화면 {key} 값은 {range.Min}–{range.Max} 범위의 정수여야 합니다.");
        }
        DialoguePicture? picture = null;
        if (props.ContainsKey("image"))
        {
            if (props["image"] is not JsonValue image || !image.TryGetValue<string>(out var relative) ||
                relative.Split('/') is not ["game", "ui", "images", var name] ||
                !TemplateBinding.Digest(Path.GetFileNameWithoutExtension(name)) || !name.EndsWith(".png", StringComparison.Ordinal))
                throw new InvalidDataException("대화창 배경 그림 경로가 잘못되었습니다.");
            picture = DialoguePicture.Read(ContentUnit.Resolve(root, relative));
            if (relative != ImagePath(picture.Hash)) throw new InvalidDataException("대화창 배경 그림 지문이 다릅니다.");
        }
        bool unknown = obj.Any(k => k.Key is not ("formatVersion" or "dialogue")) ||
            props.Any(k => k.Key is not ("image" or "bottom" or "size"));
        return new(obj, new(picture, ReadNumber("bottom", spec.Bottom), ReadNumber("size", spec.Size)), CastingFile.Hash(bytes),
            unknown ? "이 판이 지원하지 않는 항목을 보존했습니다. 해당 판에서 확인한 뒤 내보내세요." : null);
    }

    internal DialogueData Write(string root, DialogueValues next)
    {
        var obj = (JsonObject)Root.DeepClone();
        var props = (JsonObject)obj["dialogue"]!;
        void Change(string key, JsonNode? value)
        {
            if (value == null) props.Remove(key);
            else props[key] = value;
        }
        using var batch = new CastingBatch(root);
        if (next.Image is { } image)
        {
            var path = ImagePath(image.Hash);
            string target = ContentUnit.Resolve(root, path);
            if (File.Exists(target))
            {
                if (DialoguePicture.Read(target).Hash != image.Hash)
                    throw new InvalidDataException("같은 경로의 대화창 그림이 변경되었습니다.");
            }
            else
            {
                var stage = Path.Combine(batch.Root, "picture.png");
                File.WriteAllBytes(stage, image.Bytes);
                if (DialoguePicture.Read(stage).Hash != image.Hash) throw new InvalidDataException("선택한 그림이 변경되었습니다.");
                batch.Add(stage, target);
            }
            Change("image", path);
        }
        else Change("image", null);
        Change("bottom", next.Bottom);
        Change("size", next.Size);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(obj, PlayerTemplate.Json);
        if (bytes.Length > 65536) throw new InvalidDataException("게임 구성 파일이 너무 큽니다.");
        var config = Path.Combine(batch.Root, "overrides.json");
        File.WriteAllBytes(config, bytes);
        batch.Add(config, ContentUnit.Resolve(root, FileName), Hash);
        batch.Commit();
        return new(obj, next, CastingFile.Hash(bytes), Warning);
    }
}
