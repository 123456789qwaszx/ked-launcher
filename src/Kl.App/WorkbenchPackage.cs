using System.Text.Json;
using System.Security.Cryptography;

namespace Kl.App;

internal static class WorkbenchPackage
{
    private sealed record Manifest(string version, int protocol, string sha256);

    internal static void Check(string exe)
        => Read(exe, verify: true);

    internal static string Read(string exe, bool verify = false)
    {
        var path = Path.Combine(Path.GetDirectoryName(exe)!, "workbench.json");
        if (!File.Exists(exe) || !File.Exists(path))
            throw new InvalidDataException("작업 공간이 설치되지 않았습니다. 런처 설치본의 workbench 폴더를 복원하세요.");
        try
        {
            using var pin = typeof(WorkbenchPackage).Assembly.GetManifestResourceStream("WorkbenchLock")!;
            using var version = JsonDocument.Parse(pin);
            // Windows PowerShell 5.1 writes UTF-8 with a BOM. The stream reader accepts both forms.
            using var manifest = File.OpenRead(path);
            var info = JsonSerializer.Deserialize<Manifest>(manifest);
            if (info == null || info.protocol != 2 || info.version != version.RootElement.GetProperty("version").GetString())
                throw new InvalidDataException("작업 공간 버전이 맞지 않습니다. 런처와 작업 공간을 함께 업데이트하세요.");
            if (verify)
            {
                using var file = File.OpenRead(exe);
                if (info.sha256 != Convert.ToHexStringLower(SHA256.HashData(file))) throw new JsonException();
            }
            return info.version;
        }
        catch (JsonException)
        {
            throw new InvalidDataException("작업 공간 파일이 손상되었습니다. 런처 설치본의 workbench 폴더를 복원하세요.");
        }
    }
}
