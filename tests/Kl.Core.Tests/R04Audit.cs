using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Xunit.Abstractions;

namespace Kl.Core.Tests;

// 조사용 관찰 기록. 변경 후의 출처와 허용 여부는 정책으로 단정하지 않는다.
public sealed class R04Audit(ITestOutputHelper output)
{
    private const string Bg = "assets/backgrounds/night.png", Actor = "assets/portraits/mina";
    private const string First = Actor + "/a/01.png", Second = Actor + "/a/02.png", Settings = Actor + "/character.json";
    private const string Story = "story/project.vnproject.json", Sources = "ked-sources.json";
    // Two 1x1 RGB PNGs of equal length.
    private static readonly byte[] Red = Convert.FromHexString("89504e470d0a1a0a0000000d4948445200000001000000010802000000907753de0000000f494441547801010400fbff00ff0000030101008d1de5820000000049454e44ae426082");
    private static readonly byte[] Blue = Convert.FromHexString("89504e470d0a1a0a0000000d4948445200000001000000010802000000907753de0000000f494441547801010400fbff000000ff010301007cc274db0000000049454e44ae426082");
    private static readonly Listing Moon = new("달빛 아래", "나래", "개인 시험만 허용");
    private static readonly Listing Sea = new("파도", "바다", "조건 B");
    private static string Hash(byte[] data) => Convert.ToHexStringLower(SHA256.HashData(data));
    private static void Put(string root, string path, byte[] data)
    {
        var file = Path.Combine(root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, data);
    }

    private sealed class AuditFactAttribute : FactAttribute
    {
        public AuditFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("KED_R04_AUDIT") != "1")
                Skip = "Set KED_R04_AUDIT=1 for the R04-1 attribution audit";
        }
    }

    [AuditFact]
    [Trait("Category", "R04Audit")]
    public void Observe()
    {
        using var temp = new TempFolder();
        int n = 0;
        string Name() => "audit" + ++n;
        string Empty() => FakeProject.Make(temp.Root, Name());
        LauncherPaths Paths() => new(temp.Sub(Name()));
        LauncherSession Start(LauncherPaths paths) => new(paths, new ToolsFile("fake", [Fake.Tool]),
            new FolderReleaseSource(temp.Root), new FakeStarter(), new(0, 8, 2));
        void Log(string text) => output.WriteLine(text.Replace(temp.Root, "<temp>"));
        string Ledger(string root)
        {
            var path = Path.Combine(root, Sources);
            if (!File.Exists(path)) return "absent";
            return string.Join(",", JsonNode.Parse(File.ReadAllText(path))!["credits"]!.AsArray().Select(c =>
                $"{c!["target"]}={c["id"]!.ToString()[..12]}/{c["source"]?["title"]}/{c["source"]?["creator"]}/{c["source"]?["terms"]}"));
        }
        void Clone(string tag, string root)
        {
            var copy = Start(Paths()).SaveProjectCopy(KedProject.Read(root).Project!, temp.Root, Name());
            if (copy.Project is not { } p) { Log(tag + " clone " + copy.Problem); return; }
            var file = Path.Combine(root, Sources);
            Log($"{tag} clone {Ledger(p.Folder)} sameLedger={File.ReadAllBytes(file).SequenceEqual(File.ReadAllBytes(Path.Combine(p.Folder, Sources)))}");
            foreach (var f in DistributionStory.Walk(root,"assets").Append(Story).Where(f => File.Exists(Path.Combine(root,f))))
                Log($"clone {f} {Hash(File.ReadAllBytes(Path.Combine(p.Folder, f)))[..12]}");
        }
        void Transfer(string tag, string root, string target)
        {
            var paths = Paths();
            var local = Start(paths);
            var dest = Empty();
            var direct = local.CopyProjectContent(root, dest, new(target));
            Log($"{tag} direct {direct.Problem} {Ledger(dest)}");
            var saved = local.StoreContent(root, new(target));
            if (saved.Item is not { } item) { Log(tag + " store " + saved.Problem); return; }
            Log($"{tag} store {item.Id} {local.StudioContents().Items.Single().Source} list={local.ListLocally(item, Sea, confirmed: true).Problem ?? "OK"}");
            var other = Start(Paths());
            var imported = other.ImportPackage(Path.Combine(paths.LibraryDirectory, item.FileName));
            var next = Empty();
            if (imported.Item != null) Assert.Null(other.ApplyContent(next, imported.Item).Problem);
            Log($"{tag} reimport {imported.Problem} {Ledger(next)}");
        }

        var paths = Paths();
        var s = Start(paths);
        var source = Empty();
        var original = Encoding.UTF8.GetBytes("""{"files":[]}""");
        var modified = Encoding.UTF8.GetBytes("""{"files":[],"name":"modified"}""");
        Put(source, Story, original);
        Put(source, Bg, Red);
        Put(source, First, Red);
        Put(source, Second, Blue);
        Put(source, Settings, "{}"u8.ToArray());
        Log($"red {Red.Length} {Hash(Red)} blue {Blue.Length} {Hash(Blue)} story {Hash(original)} modified {Hash(modified)} settings {Hash("{}"u8.ToArray())}");
        string Package(LibraryItem item) => Path.Combine(paths.Root, "market", item.Id, "content.kedpack");
        LibraryItem Offer(string target, Listing info)
        {
            var item = s.StoreContent(source, new(target)).Item!;
            Assert.Null(s.ListLocally(item, info, confirmed: true).Problem);
            File.Delete(Path.Combine(paths.LibraryDirectory, item.FileName));
            Log($"offer {target} {item.Id} {info}");
            return item;
        }
        var story = Offer("story", Moon);
        var bg = Offer(Bg, Moon);
        var actor = Offer(Actor, Moon);
        Put(source, Bg, Blue);
        var alt = Offer(Bg, Sea);
        Put(source, First, Blue);
        var alternateActor = Offer(Actor, Sea);
        var a = Empty();
        foreach (var item in new[] { story, bg, actor })
        {
            var file = Package(item);
            Assert.Null(s.CopyPackage(file, a, LauncherSession.InspectPackage(file).Part!).Problem);
            Transfer("original " + item.Unit.Target, a, item.Unit.Target);
        }
        Log("A " + Ledger(a));
        Clone("original", a);
        Put(a, Story, modified);
        Transfer("C02", a, "story");
        var loose = Start(Paths());
        var looseResult = loose.ImportContent(new(Path.Combine(a, Story), "원고", "수정본"), Sea, confirmed: true);
        Log($"C02 loose {looseResult.Item?.Id} {looseResult.Problem} listing={loose.MarketContents().Items.SingleOrDefault()?.Info}");
        var time = File.GetLastWriteTimeUtc(Path.Combine(a, Bg));
        Put(a, Bg, Blue);
        File.SetLastWriteTimeUtc(Path.Combine(a, Bg), time);
        Log($"C06 sameTime={time == File.GetLastWriteTimeUtc(Path.Combine(a, Bg))}");
        Transfer("C03", a, Bg);
        Put(a, First, Blue);
        Transfer("C04", a, Actor);
        Clone("edited", a);
        Put(a, First, Red);
        Put(a, Settings, """{"x":1}"""u8.ToArray());
        Log("settings2 " + Hash(File.ReadAllBytes(Path.Combine(a, Settings))));
        Transfer("C05", a, Actor);
        Put(a, Settings, "{}"u8.ToArray());
        Put(a, Actor + "/a/03.png", Red);
        Transfer("C15+", a, Actor);
        File.Delete(Path.Combine(a, Actor + "/a/03.png"));
        File.Delete(Path.Combine(a, Second));
        Transfer("C15-", a, Actor);
        Put(a, Second, Blue);
        Put(a, Bg, Red);
        Transfer("C07", a, Bg);

        foreach (var mode in new[] { "ok", "none", "wrong", "marketMissing" })
        {
            string folder = temp.Sub(Name());
            if (mode == "marketMissing") folder = Directory.CreateDirectory(Path.Combine(folder,bg.Id)).FullName;
            var file = Path.Combine(folder,mode == "marketMissing" ? "content.kedpack" : bg.FileName);
            File.Copy(Package(bg),file);
            if (mode is "ok" or "wrong")
                File.Copy(Path.Combine(Path.GetDirectoryName(Package(mode == "ok" ? bg : alt))!, "listing.json"),
                    Path.Combine(folder, bg.Id + ".source.json"));
            var receiver = Paths();
            var local = Start(receiver);
            var result = local.ImportPackage(file);
            Log($"C11 {mode} {result.Problem} {local.StudioContents().Items.SingleOrDefault()} files={string.Join(",",Directory.GetFiles(receiver.LibraryDirectory).Select(Path.GetFileName))}");
            if (result.Item != null) Log("list=" + (local.ListLocally(result.Item,Sea, confirmed: true).Problem ?? "OK"));
        }

        var packageFile = Package(bg);
        var selected = LauncherSession.InspectPackage(packageFile).Part!;
        var listingFile = Path.Combine(Path.GetDirectoryName(packageFile)!, "listing.json");
        var listingBytes = File.ReadAllBytes(listingFile);
        var listing = JsonNode.Parse(listingBytes)!;
        listing["info"]!["terms"] = "변경";
        File.WriteAllText(listingFile, listing.ToJsonString());
        var changed = Empty();
        var race = s.CopyPackage(packageFile, changed, selected);
        Log($"C11 changed={race.Problem} copied={File.Exists(Path.Combine(changed,Bg))} ledger={Ledger(changed)}");
        File.WriteAllBytes(listingFile, listingBytes);

        foreach (var offer in s.MarketContents().Items) Assert.Null(s.Collect(offer).Problem);
        Directory.Delete(Path.Combine(paths.Root, "market"), true);
        var package = s.InstallTemplate(TemplateFixture.Package(temp, "classic")).Package!;
        var parts = s.StudioContents().Items.Where(p => p.Item != alt && p.Item != alternateActor).ToArray();
        var assembled = s.Assemble(temp.Root, Name(), parts, package);
        Assert.Null(assembled.Problem);
        Log("assembled " + Ledger(assembled.Project!.Folder));
        var work = Empty();
        foreach (var item in new[] { bg, actor }) Assert.Null(s.ApplyContent(work, item).Problem);
        Put(work, Story, """{"speakers":[{"name":"mina"}],"chapters":[{"chapterId":"ch","episodes":[{"sceneId":"open"}]}]}"""u8.ToArray());
        var plan = s.LoadCasting(work).Plan!;
        var picks = plan.Fields.Where(f => f.Kind != CastingKind.Music).ToDictionary(f => f.Key,
            f => plan.Options.Single(o => o.Package == null && o.Path == (f.Kind == CastingKind.Background ? Bg : First)));
        Assert.Null(s.SaveCasting(plan, picks, false).Problem);
        void Status(string tag, LauncherSession? existing = null)
        {
            var fresh = existing ?? Start(Paths());
            var open = fresh.OpenProject(work);
            var (r, issue) = fresh.CheckProduction(work);
            Log($"{tag} open={open.Problem} issue={issue ?? r?.SourceProblem} materials=" +
                string.Join(",",r!.Materials.Select(m => $"{m.Detail}/{m.State}/{m.Credit?.Id[..12]}/{m.Credit?.Source?.Terms}")));
        }
        Status("C09");
        var stamp = File.GetLastWriteTimeUtc(Path.Combine(work, Bg));
        Put(work, Bg, Blue);
        File.SetLastWriteTimeUtc(Path.Combine(work, Bg), stamp);
        Put(work, First, Blue);
        Status("C06 reselect", s);
        Status("C03/04/06");
        Put(work, Bg, Red);
        Put(work, First, Red);
        Status("C07");
        Put(work, Settings, """{"x":1}"""u8.ToArray());
        Status("C05");
        Put(work, Settings, "{}"u8.ToArray());
        Put(work, Actor + "/a/03.png", Red);
        Status("C15+");
        Log($"C15+ original offered={s.LoadCasting(work).Plan!.Options.Any(o => o.Package == actor)}");
        File.Delete(Path.Combine(work, Actor + "/a/03.png"));
        File.Delete(Path.Combine(work, First));
        Status("C15-");
        Put(work, First, Red);
        plan = s.LoadCasting(work).Plan!;
        var extra = plan.Options.Single(o => o.Package == alt);
        var extraFace = plan.Options.Single(o => o.Package == alternateActor && o.Path.EndsWith("/01.png", StringComparison.Ordinal));
        picks["speaker/mina"] = extraFace;
        picks[plan.Fields.Single(f => f.Kind == CastingKind.Background).Key] = extra;
        Assert.Null(s.SaveCasting(plan, picks, false).Problem);
        Log($"C08 {extra.SeparateCopy} {extra.Path} {Hash(File.ReadAllBytes(Path.Combine(work,extra.Path)))} {Ledger(work)}");
        Log($"C08 actor {extraFace.Path} {Hash(File.ReadAllBytes(Path.Combine(work,extraFace.Path)))}");
        Status("C08");
        Clone("C08", work);
        Transfer("C08", work, extra.Path);
        Transfer("C08 actor", work, extraFace.ImportTarget!);

        Put(paths.Root, "export/KedStart.exe", "starter"u8.ToArray());
        var game = s.CreateTemplateProject(package, temp.Root, Name(), false).Project!.Folder;
        foreach (var item in new[] { bg, actor }) Assert.Null(s.ApplyContent(game, item).Problem);
        Put(game, Bg, Blue);
        Put(game, First, Blue);
        Put(game, Actor + "/a/03.png", Red);
        Put(game, "assets/backgrounds/spare.png", Red);
        Put(game, "game/script/open.yarn", Encoding.UTF8.GetBytes(
            "title: open\n---\n<<at in bg_spawn bg night stage00>>\n<<at in slot s1 stage00 14>>\n<<at in cast s1 mina a 1>>\n안녕 #line:open\n===\n"));
        foreach (bool all in new[] { false, true })
        {
            var (review, problem) = s.ReviewDistribution(game, all);
            if (review == null) { Log($"C12 {all} blocked={problem}"); continue; }
            Log($"C12 {all} warnings={string.Join("|", review!.Warnings)}");
            var (file, error) = s.ExportDistribution(review.ConfirmTerms(), temp.Root, all ? "All" : "Used");
            Assert.Null(error);
            using var archive = ZipFile.OpenRead(file!);
            foreach (var entry in archive.Entries.Where(e => e.FullName.Contains("assets/") || e.Name == "Credits.txt"))
            {
                using var stream = entry.Open();
                using var data = new MemoryStream();
                stream.CopyTo(data);
                Log($"{entry.FullName} {Hash(data.ToArray())} " + (entry.Name == "Credits.txt" ? Encoding.UTF8.GetString(data.ToArray()) : ""));
            }
        }
        var reviewed = s.ReviewDistribution(game).Review;
        var outputDir = temp.Sub(Name());
        var last = File.GetLastWriteTimeUtc(Path.Combine(game,Bg));
        Put(game, Bg, Red);
        File.SetLastWriteTimeUtc(Path.Combine(game,Bg),last);
        if (reviewed != null)
        {
            var export = s.ExportDistribution(reviewed, outputDir, "stale");
            Log($"C13 {export.Problem} residual={Directory.GetFileSystemEntries(outputDir).Length}");
        }
        var external = Empty();
        var standalone = s.CopyFileContent(new(Path.Combine(game, Bg), "배경", "night"), external);
        Log($"C11 loose {standalone.Problem} {Ledger(external)}");

        var valid = File.ReadAllBytes(Path.Combine(work,Sources));
        var duplicate = JsonNode.Parse(valid)!;
        var credits = duplicate["credits"]!.AsArray();
        credits.Add(credits[0]!.DeepClone());
        foreach (var mode in new[] { "none", "broken", "duplicate" })
        {
            foreach (var root in new[] { work, game })
            {
                if (mode == "none") File.Delete(Path.Combine(root,Sources));
                else Put(root,Sources, Encoding.UTF8.GetBytes(mode == "broken" ? "{}" : duplicate.ToJsonString()));
            }
            Status("C10 " + mode);
            var local = Start(Paths());
            var target = Empty();
            var copy = local.CopyProjectContent(work,target,new(Bg));
            var check = s.CheckDistribution(game,false);
            Log($"C10 {mode} copy={copy.Problem} exists={File.Exists(Path.Combine(target,Bg))} store={local.StoreContent(work,new(Bg)).Problem} review={check.Problem} warnings={string.Join("|",check.Review?.Warnings ?? [])}");
        }
    }
}
