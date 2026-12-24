using System.Diagnostics;
using System.Text.Json;

namespace Kl.Core;

public sealed partial class LauncherSession
{
    internal static StageCheck ComposeWorkspace(string cli,string copy,string story)
    {
        string staging = Path.Combine(copy,"stories",story,"staging");
        // 명시적 외부 짝을 따르지 않는다. 표준 경로만 사본 안에서 자동 탐색한다.
        if (File.Exists(Path.Combine(staging,"compose.json"))) throw new InvalidDataException();
        StageCheck Run(bool dry)
        {
            var info = new ProcessStartInfo(cli)
            {
                CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = copy,
                RedirectStandardOutput = true, RedirectStandardError = true,
                ArgumentList = { "compose", staging, "--json", "--utf8" }
            };
            if (dry) info.ArgumentList.Add("--dry-run");
            using var child = Process.Start(info) ?? throw new IOException();
            var output = child.StandardOutput.ReadToEndAsync();
            var errors = child.StandardError.ReadToEndAsync();
            if (!child.WaitForExit(11500))
            {
                child.Kill(true);
                child.WaitForExit();
                throw new IOException();
            }
            _ = errors.GetAwaiter().GetResult();

            using var json = JsonDocument.Parse(output.GetAwaiter().GetResult());
            var root = json.RootElement;
            return InspectComposition(root,dry,child.ExitCode);
        }
        var plan = Run(true);
        return plan.Conflicts.Length > 0 ? plan : Run(false);
    }

    internal static StageCheck InspectComposition(JsonElement root,bool dry,int exitCode)
    {
        if (root.GetProperty("dryRun").GetBoolean() != dry || root.GetProperty("errors").GetArrayLength() != 0)
            throw new InvalidDataException();
        var notes = root.GetProperty("notes").EnumerateArray().ToArray();
        if (notes.Any(n => n.GetProperty("beatsMoved").GetBoolean())) throw new InvalidDataException();
        var held = root.GetProperty("files").EnumerateArray()
            .Where(f => f.GetProperty("change").GetString() == "held")
            .Select(f => f.GetProperty("name").GetString()!).ToArray();
        if (held.Length > 0 && dry && exitCode == 1)
        {
            foreach (var file in held)
            {
                ContentUnit.CheckPath(file);
                if (file.Contains('/') || !file.EndsWith(".yarn",StringComparison.Ordinal)) throw new InvalidDataException();
            }
            return new(held,string.Join("\n",held),[]);
        }
        if (held.Length > 0 || exitCode != 0) throw new InvalidDataException();
        return new([],null,notes.Where(n => n.GetProperty("kind").GetString() == "review")
            .Select(n => n.GetProperty("line").GetString()!).ToArray());
    }
}
