using Ked.Presentation.Core;
using St.Authoring.Composing;
using System.Text;

namespace Kl.Core;

/// <summary>화자가 바뀔 때 한 자리의 인물을 교체한다. 대사와 줄 ID는 내보낸 그대로 둔다.</summary>
internal static class CastingDraft
{
    internal static string Render(string file, string dialogue, IReadOnlyDictionary<string, string> bindings)
    {
        var output = new StringBuilder();
        string? showing = null;
        bool sceneStarted = false, inNode = false, hasSlot = false;
        int conditions = 0;
        foreach (string raw in dialogue.ReplaceLineEndings("\n").Split('\n'))
        {
            string line = DistributionStory.DialogueText(raw);
            string indent = raw[..(raw.Length - raw.TrimStart(' ', '\t').Length)];
            void Command(string command) => output.Append(indent).Append("<<at start ").Append(command).Append(">>\n");

            if (line == "---")
            {
                inNode = true;
                hasSlot = false;
                showing = null;
                conditions = 0;
            }
            else if (line == "===") inNode = false;
            else if (inNode && line.StartsWith("<<", StringComparison.Ordinal))
            {
                if (line.StartsWith("<<if ", StringComparison.Ordinal)) conditions++;
                if (line.StartsWith("<<endif>>", StringComparison.Ordinal)) conditions--;
                showing = null;
            }
            else if (inNode && !line.StartsWith("//", StringComparison.Ordinal) && line.Contains(" #line:", StringComparison.Ordinal))
            {
                if (!sceneStarted)
                {
                    if (conditions != 0 && (bindings.ContainsKey("background/" + file) || bindings.ContainsKey("music/" + file)))
                        throw new InvalidDataException($"{file}에서 첫 대사가 조건문 안에 있습니다. 공통 대사를 먼저 두거나 배경과 음악을 연출에서 배치하세요.");
                    if (bindings.TryGetValue("background/" + file, out var background))
                    {
                        Command($"bg_spawn bg_main {ProjectAssets.Key(background).Value}");
                        Command("fade bg_main 1 0.3s");
                    }
                    if (bindings.TryGetValue("music/" + file, out var music))
                        Command($"bgm {ProjectAssets.Key(music).Value} 0.5s");
                    sceneStarted = true;
                }

                int colon = line.IndexOf(": ", StringComparison.Ordinal);
                if (colon > 0 && bindings.TryGetValue("speaker/" + line[..colon], out var face) && face != showing)
                {
                    string[] parts = ProjectAssets.Key(face).Value.Split('/');
                    if (!hasSlot)
                    {
                        Command("slot s1 stage00 14");
                        if (conditions == 0) hasSlot = true;
                    }
                    Command($"cast s1 {parts[0]} {parts[1]} {parts[2]}");
                    Command("place s1 0u 1.092u 0fr");
                    Command("fade s1 1 0fr");
                    showing = face;
                }
            }
            output.Append(raw).Append('\n');
        }
        if (!sceneStarted && (bindings.ContainsKey("background/" + file) || bindings.ContainsKey("music/" + file)))
            throw new InvalidDataException($"배경이나 음악을 붙일 대사가 없습니다. {file}");
        return KedScript.Format(output.ToString(0, output.Length - 1));
    }

    internal static void Compose(string staging)
    {
        staging = Path.GetFullPath(staging);
        var settings = ComposeSettings.Load(staging) ?? throw new InvalidDataException("연출 폴더를 확인하세요.");
        var outcome = ComposeFolder.Run(staging, settings, false, StageCommandSpecTable.Default);
        if (outcome.Held || !outcome.Result.Ok || outcome.DryRun)
        {
            var held = outcome.Files.Where(f => f.Change == FileChange.Held).Select(f => $"{f.Name} · {f.Reason}");
            throw new InvalidDataException("내장 합성 실패 · " + string.Join("\n", outcome.Result.Errors.Concat(held)));
        }
    }
}
