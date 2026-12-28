using System.Security.Cryptography;
using System.Text.Json;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed class WorkbenchPackageTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RequiresCompleteCompatiblePair(bool bom)
    {
        using TempFolder temp = new();
        var exe = Path.Combine(temp.Root,"KedWorkbench.exe");
        var manifest = Path.Combine(temp.Root,"workbench.json");
        Assert.Throws<InvalidDataException>(() => WorkbenchPackage.Check(exe));
        File.WriteAllText(exe,"test");
        string sha256 = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(exe)));
        void Write(int protocol,string version) =>
            File.WriteAllText(manifest,JsonSerializer.Serialize(new {version,protocol,sha256}),
                new System.Text.UTF8Encoding(bom));
        using var resource = typeof(WorkbenchPackage).Assembly.GetManifestResourceStream("WorkbenchLock")!;
        using var pin = JsonDocument.Parse(resource);
        var current = pin.RootElement.GetProperty("version").GetString()!;
        Write(1,current);
        Assert.Throws<InvalidDataException>(() => WorkbenchPackage.Check(exe));
        Write(2,"0.0.0");
        Assert.Throws<InvalidDataException>(() => WorkbenchPackage.Check(exe));
        Write(2,current);
        WorkbenchPackage.Check(exe);
        File.AppendAllText(exe,"!");
        Assert.Throws<InvalidDataException>(() => WorkbenchPackage.Check(exe));
        File.WriteAllText(manifest,"{");
        Assert.Throws<InvalidDataException>(() => WorkbenchPackage.Check(exe));
    }
}
