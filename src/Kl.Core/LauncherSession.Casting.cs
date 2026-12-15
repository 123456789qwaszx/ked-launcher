using System.Text;

namespace Kl.Core;

public sealed partial class LauncherSession
{
    private static bool CastingError(Exception error) => ContentError(error) ||
        error is InvalidOperationException or System.ComponentModel.Win32Exception or KeyNotFoundException;

    private string? Composer()
    {
        if (_tools.Programs?.TryGetValue("st", out var program) == true &&
            ToolCard.Pick(_installed.List(program.Tool), _state.Picked(program.Tool)) is { } picked)
        {
            string command = Path.Combine(picked.Directory, program.File);
            if (File.Exists(command)) return command;
        }
        return _locations?.Read("st");
    }

    public (CastingPlan? Plan, string? Problem) LoadCasting(string project, string story)
    {
        try
        {
            EnsureProject(project);
            var source = CastingSource.Read(project, story);
            var fields = source.Fields();
            List<CastingOption> options = [];
            List<string> warnings = [];
            var local = ProjectContents(project);
            warnings.AddRange(local.Problems);
            foreach (var unit in local.Items.Where(Useful))
            {
                try
                {
                    foreach (string path in unit.SourceFiles(project).Order(StringComparer.Ordinal))
                    {
                        if (path.EndsWith("/character.json", StringComparison.Ordinal)) continue;
                        ContentUnit.Resolve(project, path);
                        if (CastingSource.Option(path, null) is { } option) options.Add(option);
                        else warnings.Add($"명령에 쓸 수 없는 파일 이름 · {path}");
                    }
                }
                catch (Exception e) when (CastingError(e)) { warnings.Add(e.Message); }
            }

            Dictionary<string, List<string>> contents = new();
            var library = LibraryContents(contents);
            warnings.AddRange(library.Problems);
            foreach (var item in library.Items.Where(item => Useful(item.Unit)))
            {
                if (ContentConflict(project, item.Unit).Problem != null) continue;
                foreach (string path in contents[item.Id])
                    if (CastingSource.Option(path, item) is { } option) options.Add(option);
            }
            foreach (var (key, path) in source.Saved.Bindings)
            {
                if (fields.All(field => field.Key != key)) warnings.Add($"원고에서 사라진 배정 · {key}");
                else if (!options.Any(o => o.Path == path && o.Package == null)) warnings.Add($"다시 선택할 재료 · {path}");
            }
            string dialogue = ContentUnit.Resolve(source.Folder, "exported/yarn");
            bool exported = Directory.Exists(dialogue) && Directory.EnumerateFiles(dialogue, "*.yarn").Any();
            return (new(project, story, source.Revision, fields, options, source.Saved.Bindings, warnings, exported, Composer() != null, source.Saved.Outputs.Count > 0), null);
        }
        catch (Exception e) when (CastingError(e)) { return (null, e.Message); }

        static bool Useful(ContentUnit unit) => unit.IsPortrait || unit.Target.StartsWith("assets/audio/", StringComparison.Ordinal)
            || unit.Target.StartsWith("assets/backgrounds/", StringComparison.Ordinal);
    }

    public CastingResult SaveCasting(CastingPlan plan, IReadOnlyDictionary<string, CastingOption> selections, bool compose)
        => WriteCasting(plan, selections, compose ? Composer() is { } exe ? path => CastingDraft.Compose(exe, path)
            : _ => throw new InvalidDataException("툴에서 Story Tools를 설치하세요.") : null);

    internal CastingResult WriteCasting(CastingPlan plan, IReadOnlyDictionary<string, CastingOption> selections, Action<string>? compose)
    {
        try
        {
            var source = CastingSource.Read(plan.Project, plan.Story);
            if (source.Revision != plan.Revision)
                throw new InvalidDataException("원고 또는 배정표가 바뀌었습니다. 다시 열어 주세요.");
            var fields = source.Fields().ToDictionary(f => f.Key);
            var bindings = new Dictionary<string, string>();
            var packages = new Dictionary<string, LibraryItem>(StringComparer.OrdinalIgnoreCase);
            foreach (var (key, option) in selections)
            {
                ContentUnit.CheckPath(option.Path);
                if (!fields.TryGetValue(key, out var field) || !plan.Options.Contains(option) ||
                    CastingSource.Option(option.Path, option.Package)?.Kind != field.Kind)
                    throw new InvalidDataException($"배정할 수 없는 항목입니다. {key}");
                if (option.Package is { } package)
                {
                    if (!packages.TryAdd(package.Unit.Target, package) && packages[package.Unit.Target] != package)
                        throw new InvalidDataException($"같은 재료의 다른 버전을 함께 꺼낼 수 없습니다. {package.Unit.Name}");
                }
                else if (!File.Exists(ContentUnit.Resolve(plan.Project, option.Path)))
                    throw new InvalidDataException($"재료가 사라졌습니다. {option.Path}");
                bindings.Add(key, option.Path);
            }

            using var batch = new CastingBatch(plan.Project);
            foreach (var package in packages.Values)
            {
                string target = Destination(plan.Project, package.Unit, out bool exists);
                if (exists) throw new InvalidDataException(ExistingContent);
                ContentUnit.RejectLink(_paths.LibraryDirectory);
                using var input = File.OpenRead(ContentUnit.Resolve(_paths.LibraryDirectory, package.FileName));
                string staged = Path.Combine(batch.Root, package.Unit.Target);
                ContentPackage.Read(input, verify: true, staged, package);
                batch.Add(staged, target);
            }
            foreach (var option in selections.Values.Where(o => o.Package != null))
                if (!File.Exists(ContentUnit.Resolve(batch.Root, option.Path)))
                    throw new InvalidDataException($"패키지에 재료가 없습니다. {option.Path}");

            var outputs = new Dictionary<string, string>(source.Saved.Outputs);
            int scenes = compose == null ? 0 : PrepareDraft(source, batch, bindings, outputs, compose);
            string settings = Path.Combine(batch.Root, "casting.json");
            File.WriteAllBytes(settings, new CastingFile(CastingFile.Version, bindings, outputs).Write());
            batch.Add(settings, source.Settings, source.Previous == null ? null : CastingFile.Hash(source.Previous));
            if (CastingSource.Read(plan.Project, plan.Story).Revision != source.Revision)
                throw new InvalidDataException("작업 중 원고 또는 배정표가 바뀌었습니다.");
            batch.Commit();
            return new(null, packages.Count, scenes);
        }
        catch (Exception e) when (CastingError(e)) { return new(e.Message); }
    }

    private static int PrepareDraft(CastingSource source, CastingBatch batch, Dictionary<string, string> bindings,
        Dictionary<string, string> outputs, Action<string> compose)
    {
        string dialogue = ContentUnit.Resolve(source.Folder, "exported/yarn");
        string staging = ContentUnit.Resolve(source.Folder, "staging");
        string game = ContentUnit.Resolve(source.Project, $"game/story/{source.Story}");
        if (!Directory.Exists(dialogue) || !Directory.Exists(game) || !Directory.EnumerateFiles(game, "*.progression.json").Any())
            throw new InvalidDataException("먼저 Story Director에서 저장해 대사와 진행 파일을 내보내세요.");
        if (File.Exists(Path.Combine(staging, "compose.json")))
            throw new InvalidDataException("별도 합성 경로를 쓰는 작품입니다. 배정만 저장하고 연출은 Story Tools에서 편집하세요.");

        string[] names = Directory.EnumerateFiles(dialogue, "*.yarn").Select(f => Path.GetFileName(f)).ToArray();
        var expected = source.Fields().Where(f => f.Kind == CastingKind.Background).Select(f => f.Key["background/".Length..]).ToHashSet();
        if (names.Length == 0 || !expected.SetEquals(names))
            throw new InvalidDataException("원고와 내보낸 장면이 다릅니다. Story Director에서 다시 저장하세요.");
        foreach (string folder in new[] { staging, game })
            if (Directory.Exists(folder) && Directory.EnumerateFiles(folder, "*.yarn").Any(f => !expected.Contains(Path.GetFileName(f))))
                throw new InvalidDataException("기존 연출에 별도 장면이나 보관본이 있습니다. 배정만 저장하세요.");

        // 복제한 대사와 초안만으로 합성한다. 실제 작품에는 성공한 결과만 반영한다.
        File.WriteAllText(Path.Combine(batch.Root, KedProject.FileName), """{"format":"ked-project/1"}""");
        string tempStory = Path.Combine(batch.Root, "stories", source.Story);
        string tempStage = Directory.CreateDirectory(Path.Combine(tempStory, "staging")).FullName;
        string tempGame = Path.Combine(batch.Root, "game/story", source.Story);
        string tempDialogue = Directory.CreateDirectory(Path.Combine(tempStory, "exported/yarn")).FullName;
        Dictionary<string, string> hashes = new();
        foreach (string name in names)
        {
            string input = ContentUnit.Resolve(dialogue, name);
            byte[] bytes = File.ReadAllBytes(input);
            hashes.Add(name, CastingFile.Hash(bytes));
            File.WriteAllBytes(Path.Combine(tempDialogue, name), bytes);
            string draft = CastingDraft.Render(name, File.ReadAllText(Path.Combine(tempDialogue, name)), bindings);
            File.WriteAllText(Path.Combine(tempStage, name), draft, new UTF8Encoding(false));
        }
        compose(tempStage);
        foreach (string name in names)
        {
            if (CastingBatch.Fingerprint(ContentUnit.Resolve(dialogue, name)) != hashes[name])
                throw new InvalidDataException($"합성 중 대사가 변경되었습니다. {name}");
            Queue("staging/", tempStage, staging, name, hashes[name]);
            Queue("game/", tempGame, game, name, hashes[name]);
        }
        const string record = ".composed.json";
        // 기존 합성 기록은 대사본만 합친 경우에 한해 인계받는다.
        Queue("staging/", tempStage, staging, record, null, isRecord: true);
        return names.Length;

        void Queue(string prefix, string from, string to, string name, string? plain, bool isRecord = false)
        {
            string key = prefix + name;
            string origin = Path.Combine(from, name);
            string target = Path.Combine(to, name);
            string? oldHash = CastingBatch.Fingerprint(target);
            string newHash = CastingBatch.Fingerprint(origin) ?? throw new InvalidDataException($"합성 결과가 없습니다. {name}");
            bool managed = outputs.TryGetValue(key, out string? known);
            bool compatible = managed ? oldHash == known : isRecord
                ? names.All(n => CastingBatch.Fingerprint(Path.Combine(game, n)) == hashes[n])
                : oldHash == plain;
            if (oldHash != null && oldHash != newHash && !compatible)
                throw new InvalidDataException($"직접 편집한 파일을 보호했습니다. {key} · 배정만 저장할 수 있습니다.");
            outputs[key] = newHash;
            if (newHash != oldHash) batch.Add(origin, target, oldHash);
        }
    }
}
