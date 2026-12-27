using Ked.AssetKeys;

namespace Kl.Core;

// 배정표, 재생본, 템플릿은 서로 독립적인 근거다. 배정이 비어 있어도 이미 연출한 장면일 수 있다.
public sealed record ResourceUse(string Path, string Role, string Location, bool Missing, CastingField? Field = null);
public sealed record ResourceInventory(IReadOnlyList<ContentUnit> Project, IReadOnlyList<StudioPart> Library,
    IReadOnlyList<ResourceUse> Uses, IReadOnlyList<CastingField> Unassigned, IReadOnlyList<string> Problems);

public sealed partial class LauncherSession
{
    public ResourceInventory ResourcesFor(ProjectView project)
    {
        string root = project.Folder;
        var local = ProjectContents(root);
        var library = StudioContents();
        List<string> problems = [.. local.Problems, .. library.Problems.Select(p => "보관함 · " + p)];
        List<ResourceUse> uses = [];
        List<CastingField> empty = [];

        void Check(string source, Action read)
        {
            try { read(); }
            catch (Exception e) when (CastingError(e) || e is FormatException)
            {
                problems.Add($"{source} · {e.Message}");
            }
        }
        if (local.Problems.Count == 0) Check("프로젝트", () =>
        {
            var files = ProjectAssets.Scan(root);
            var index = ProjectAssets.Index(files);
            var paths = files.ToHashSet(StringComparer.Ordinal);
            var actors = local.Items.Where(u => u.IsPortrait).ToLookup(u => ProjectAssets.Actor(u.Name));
            var story = new DistributionStory(root);
            void Reference(AssetKey key, string role, string location)
            {
                string? path = index.Resolve(key);
                uses.Add(new(path ?? key.NewProjectPath(), role, location, path == null));
            }
            Check("템플릿", () =>
            {
                const string path = "game/template-assets.json";
                if (!File.Exists(ContentUnit.Resolve(root, path)))
                {
                    if (project.Story?.HasGame == true) problems.Add("템플릿 자료 목록을 확인하세요 · " + path);
                    return;
                }
                foreach (var key in story.DeclaredAssets(project.Template.Id))
                    Reference(key, "템플릿", path);
            });
            Check("이모지", () =>
            {
                foreach (var (key, name) in story.DeclaredEmojiImages()) Reference(key, "이모지", name);
            });
            if (project.Story?.HasGame == true) Check("재생본", () =>
            {
                var scripts = DistributionStory.Walk(root, KedProject.ScriptFolder)
                    .Where(f => f.EndsWith(".yarn", StringComparison.OrdinalIgnoreCase) ||
                        f.EndsWith(KedProject.ProgressionSuffix, StringComparison.OrdinalIgnoreCase))
                    .Append("game/script/index.json").ToArray();
                foreach (var use in ScriptReferences.Read(root, project.Manifest, scripts, ScriptReferences.Fingerprint(root, scripts)))
                {
                    if (use.Key is { } key)
                        Reference(key, use.Catalog switch
                        {
                            "bgm" => "배경 음악", "sfx" => "효과음", "voice" => "음성", _ => "장면"
                        }, use.Location);
                    else if (use.Catalog == "character")
                    {
                        string actor = ProjectAssets.Actor(use.Name);
                        var portrait = actors[actor].FirstOrDefault();
                        uses.Add(new(portrait?.Target ?? $"assets/portraits/{actor}", "장면", use.Location, portrait == null));
                    }
                }
            });
            if (project.Story?.Manuscript != null) Check("원고 배정", () =>
            {
                var source = CastingSource.Read(root);
                var fields = source.Fields();
                var saved = source.Saved.Restore(fields, problems, out _);
                foreach (var field in fields)
                {
                    if (!saved.TryGetValue(field.Key, out var path)) { empty.Add(field); continue; }
                    ContentUnit.CheckPath(path);
                    if (CastingSource.Option(path, null)?.Kind != field.Kind)
                        throw new InvalidDataException($"배정 경로를 확인하세요 · {field.Label}");
                    uses.Add(new(path, "원고 배정", field.Label + " · " + field.Detail, !paths.Contains(path), field));
                }
            });
        });
        return new(local.Items.Where(i => !i.IsStory).ToArray(), library.Items.Where(p => !p.Item.Unit.IsStory).ToArray(),
            uses, empty, problems);
    }

    public byte[]? ProjectPicture(string project, ContentUnit unit)
    {
        try
        {
            EnsureProject(project);
            unit.Validate();
            if (unit.IsStory) return null;
            var path = unit.SourceFiles(project).FirstOrDefault(f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase));
            return path == null ? null : ContentPackage.PreviewPng(DialoguePicture.Load(ContentUnit.Resolve(project, path)));
        }
        catch (Exception e) when (ContentError(e)) { return null; }
    }
}
