using System.Text.Json.Nodes;
using System.Security.Cryptography;

public class EditContractTests
{
    [Fact]
    public void SessionV1UsesFixedPathsAndRawLfDigests()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "templates/dialogue");
        var session = JsonNode.Parse(File.ReadAllBytes(Path.Combine(root, "session.json")))!;
        Assert.Equal("ked-template-edit-session/1", (string?)session["format"]);
        Assert.Equal("input", (string?)session["input"]);
        Assert.Equal("draft", (string?)session["draft"]);
        Assert.Equal("result.json", (string?)session["result"]);
        foreach (var name in new[] { "inherit", "all", "reset-size" })
        {
            var dir = Path.Combine(root, name);
            var path = Path.Combine(dir, "game/ui/overrides.json");
            byte[] bytes = File.Exists(path) ? File.ReadAllBytes(path) : [];
            Assert.DoesNotContain((byte)13, bytes);
            Assert.Equal((string?)JsonNode.Parse(File.ReadAllBytes(Path.Combine(dir, "design.json")))!["digest"],
                Convert.ToHexStringLower(SHA256.HashData(bytes)));
        }
    }
}
