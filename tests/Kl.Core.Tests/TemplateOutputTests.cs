using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Kl.Core.Tests;

public sealed partial class TemplateIntegrationTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TemplateOutputsHaveOneOwnerBeforeFirstSave(bool sample, bool staged)
    {
        string prefix = sample ? "sample-project" : "Starter";
        string source = Path.Combine(classic, prefix);
        if (staged)
        {
            string file = Path.Combine(Directory.CreateDirectory(Path.Combine(source, "story/staging")).FullName, "open.yarn");
            File.WriteAllText(file, "title: open\n---\n===\n");
            var manifest = JsonNode.Parse(File.ReadAllBytes(Manifest(classic)))!;
            manifest["files"]!.AsArray().Add(new JsonObject
            {
                ["path"] = prefix + "/story/staging/open.yarn",
                ["sha256"] = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file)))
            });
            File.WriteAllText(Manifest(classic), manifest.ToJsonString());
        }
        var project = Create(Install(classic), sample: sample);
        string root = project.Folder;
        string Hash(string name) => Convert.ToHexStringLower(SHA256.HashData(
            File.ReadAllBytes(Path.Combine(root, "game/script", name))));
        using var history = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root, "story/exported/.delivered.json")));
        var files = history.RootElement.GetProperty("files").EnumerateArray()
            .ToDictionary(entry => entry.GetProperty("name").GetString()!);
        Assert.Equal("ScriptIndex", files["index.json"].GetProperty("format").GetString());
        Assert.Equal("Progression", files["ch_open.progression.json"].GetProperty("format").GetString());
        foreach (var (name, entry) in files)
        {
            Assert.Equal("../../game/script", entry.GetProperty("folder").GetString());
            Assert.Equal(Hash(name), entry.GetProperty("sha256").GetString());
        }
        string ledger = Path.Combine(root, "story/staging/.composed.json");
        Assert.Equal(staged, File.Exists(ledger));
        if (staged)
        {
            Assert.False(files.ContainsKey("open.yarn"));
            using var record = JsonDocument.Parse(File.ReadAllBytes(ledger));
            Assert.Equal(Hash("open.yarn"), record.RootElement.GetProperty("files").GetProperty("open.yarn").GetString());
            File.AppendAllText(Path.Combine(root, "game/script/open.yarn"), "changed");
            Assert.Null(session.SaveProjectCopy(project, temp.Root, "변경된 사본").Project);
        }
        else Assert.Equal("DialogueYarn", files["open.yarn"].GetProperty("format").GetString());
    }
}
