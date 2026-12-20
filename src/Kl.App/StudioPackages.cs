#if K05_MODULES
using System.IO.Compression;
using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text.Json;
using Avalonia.Controls;
using Ked.Studio.Contract;

namespace Kl.App;

internal interface IStudioPackages
{
    string Mount(Tool tool, Action<IModule<Control>, string> mount);
}

// K05-2. 설치 폴더에 들어온 후보만 검사한다. 현재 창에서 열린 도구는 다음 시작까지 고정한다.
internal sealed class StudioPackages(string directory) : IStudioPackages
{
    private sealed record Manifest(string Tool, string Version, int Contract, string Avalonia,
        Dictionary<string, string> Files);
    private sealed record Entry(string Type, params string[] Names);
    private sealed record Loaded(IModule<Control> Module, string Version, string Warning);
    private readonly Dictionary<Tool, Loaded> _loaded = new();

    private static Entry Expected(Tool tool) => tool switch
    {
        Tool.Assets => new("Sa.App.StudioModule", "KedStoryAssets", "Sa.Core"),
        Tool.Director => new("Vn.App.StudioModule", "StoryDirector", "Vn.Authoring", "Ked.Progression"),
        Tool.Tools => new("St.App.StudioModule", "St.App", "St.Spec", "St.Authoring", "Ked.Presentation.Core"),
        _ => throw new ArgumentOutOfRangeException(nameof(tool))
    };

    // 도구 내부 라이브러리는 검증한 바이트만 쓴다. 계약과 Avalonia는 호스트와 공유한다.
    private sealed class ModuleContext(Dictionary<string, byte[]> files) : AssemblyLoadContext(isCollectible: true)
    {
        protected override Assembly? Load(AssemblyName name) =>
            files.TryGetValue(name.Name!, out var bytes) ? LoadFromStream(new MemoryStream(bytes, false)) : null;
    }

    private static byte[] Read(Stream input, long length, int limit)
    {
        if (length <= 0 || length > limit) throw new InvalidDataException("패키지 크기 오류");
        byte[] bytes = new byte[length];
        input.ReadExactly(bytes);
        if (input.ReadByte() != -1) throw new InvalidDataException("패키지 길이 오류");
        return bytes;
    }

    private static byte[] ReadFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Read(stream, stream.Length, 48 << 20);
    }

    private static (ModuleContext Context, Manifest Spec) Validate(Tool tool, Entry entry, byte[] bytes)
    {
        using var zip = new ZipArchive(new MemoryStream(bytes, false));
        byte[] Part(string name, int max)
        {
            var part = zip.GetEntry(name) ?? throw new InvalidDataException($"누락된 파일 {name}");
            using var stream = part.Open();
            return Read(stream, part.Length, max);
        }
        if (zip.Entries.Count != entry.Names.Length + 2) throw new InvalidDataException("파일 수 불일치");
        var json = Part("module.json", 8192);
        using var pem = new StreamReader(typeof(StudioPackages).Assembly.GetManifestResourceStream("K05.Publisher")!);
        using var key = RSA.Create();
        key.ImportFromPem(pem.ReadToEnd());
        if (!key.VerifyData(json, Part("signature.bin", 1024), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
            throw new InvalidDataException("발행자 서명 불일치");
        var spec = JsonSerializer.Deserialize<Manifest>(json);
        if (spec?.Tool != tool.ToString() || spec.Contract is not (3 or 4) || spec.Avalonia != "12.1.1" ||
            !Version.TryParse(spec.Version, out _) || spec.Files?.Count != entry.Names.Length)
            throw new InvalidDataException("도구 또는 호스트 호환 버전 불일치");
        Dictionary<string, byte[]> files = new();
        foreach (var name in entry.Names)
        {
            string file = name + ".dll";
            var data = Part(file, 24 << 20);
            if (!spec.Files.TryGetValue(file, out var digest) || Convert.ToHexStringLower(SHA256.HashData(data)) != digest)
                throw new InvalidDataException($"파일 해시 불일치 {file}");
            files.Add(name, data);
        }
        return (new ModuleContext(files), spec);
    }

    // 첫 화면이 붙고 배치될 때까지 기존 정상판을 교체하지 않는다.
    private static void Promote(byte[] bytes, string good, string previous)
    {
        if (File.Exists(good) && bytes.AsSpan().SequenceEqual(ReadFile(good))) return;
        string temp = good + "." + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllBytes(temp, bytes);
            if (File.Exists(good)) File.Replace(temp, good, previous);
            else File.Move(temp, good);
        }
        finally { File.Delete(temp); }
    }

    public string Mount(Tool tool, Action<IModule<Control>, string> mount)
    {
        if (_loaded.TryGetValue(tool, out var current))
        {
            using var scope = AssemblyLoadContext.EnterContextualReflection(current.Module.GetType().Assembly);
            mount(current.Module, current.Version);
            return current.Warning;
        }
        var entry = Expected(tool);
        var prefix = Path.Combine(directory, tool.ToString());
        var candidate = prefix + ".zip";
        var good = prefix + ".good.zip";
        var previous = prefix + ".previous.zip";
        List<string> issues = new();
        foreach (var path in new[] { candidate, good, previous })
        {
            if (!File.Exists(path))
            {
                if (path == candidate) issues.Add("후보 ZIP 누락");
                continue;
            }
            ModuleContext? context = null;
            string stage = "검증";
            try
            {
                var bytes = ReadFile(path);
                (context, var spec) = Validate(tool, entry, bytes);
                stage = "로딩";
                using var scope = context.EnterContextualReflection();
                // 첫 화면이 사용하지 않는 의존성도 손상 여부와 어셈블리 이름을 확인한다.
                foreach (var name in entry.Names.Skip(1))
                    context.LoadFromAssemblyName(new AssemblyName(name));
                var code = context.LoadFromAssemblyName(new AssemblyName(entry.Names[0]));
                if (code.GetName().Version?.ToString(3) != spec.Version)
                    throw new InvalidDataException("화면 버전 불일치");
                var module = (IModule<Control>)Activator.CreateInstance(code.GetType(entry.Type, true)!)!;
                if (module.Tool != tool) throw new InvalidDataException("다른 도구입니다.");
                stage = "화면 열기";
                mount(module, spec.Version);
                if (path == candidate)
                {
                    try { Promote(bytes, good, previous); }
                    catch (Exception ex) { issues.Add("정상판 보관 실패 · " + ex.Message); }
                }
                else issues.Add($"보관판 {spec.Version} 사용 중");
                var warning = string.Join(" · ", issues);
                _loaded.Add(tool, new(module, spec.Version, warning));
                return warning;
            }
            catch (Exception ex)
            {
                context?.Unload();
                issues.Add($"{Path.GetFileName(path)} {stage} 실패 · {ex.GetBaseException().Message}");
            }
        }
        throw new InvalidDataException(string.Join(" · ", issues));
    }
}
#endif
