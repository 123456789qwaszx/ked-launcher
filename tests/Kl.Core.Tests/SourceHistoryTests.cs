using System.IO.Compression;
using System.Text.Json.Nodes;
using static Kl.Core.LauncherSession;
using static Kl.Core.SourceState;

namespace Kl.Core.Tests;

public sealed class SourceHistoryTests : IDisposable
{
    private const string Bg = "assets/backgrounds/night.png", Actor = "assets/portraits/mina";
    private const string First = Actor + "/a/01.png", Second = Actor + "/a/02.png", Config = Actor + "/character.json";
    private const string Story = "story/project.vnproject.json", Ledger = "ked-sources.json";
    private static readonly string Data = Path.Combine(AppContext.BaseDirectory,"R04");
    private static readonly byte[] Red = File.ReadAllBytes(Path.Combine(Data,"Red.png"));
    private static readonly byte[] Blue = File.ReadAllBytes(Path.Combine(Data,"Blue.png"));
    private static readonly Listing Terms = new("달빛 아래","나래","개인 시험만 허용");
    private readonly TempFolder temp = new();
    private int counter;
    public void Dispose() => temp.Dispose();

    private string Empty() => FakeProject.Make(temp.Root,"copy" + ++counter);
    private LauncherPaths Paths() => new(temp.Sub("launcher" + ++counter));
    private LauncherSession Start(LauncherPaths paths) => new(paths,new ToolsFile("fake",[Fake.Tool]),
        new FolderReleaseSource(temp.Root),new FakeStarter(),new(0,8,2));
    private static void Put(string root,string relative,byte[] bytes)
    {
        string path = Path.Combine(root,relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path,bytes);
    }
    private static void CopyTree(string from,string to)
    {
        foreach (string path in Directory.EnumerateFiles(from,"*",SearchOption.AllDirectories))
            Put(to,Path.GetRelativePath(from,path),File.ReadAllBytes(path));
    }
    private string Fixture(string name = "original")
    {
        var root = Empty();
        CopyTree(Path.Combine(Data,name),root);
        return root;
    }
    private static SourceComparison Read(string root,string target = Bg) => CompareSource(root,new(target));
    private static SourceState State(string root,string target = Bg) => Assert.Single(Read(root,target).Files).State;
    private static string FileAt(string root,string path) => Path.Combine(root,path);
    private static JsonNode Json(string root) => JsonNode.Parse(File.ReadAllBytes(FileAt(root,Ledger)))!;
    private static void Write(string root,JsonNode data) => File.WriteAllText(FileAt(root,Ledger),data.ToJsonString());

    [Fact]
    public void D01_D02_D03_D05_D08_CompareExactFilesAndRoles()
    {
        var root = Fixture();
        Assert.Equal(SourceRecord.Recorded,Read(root).Record);
        Assert.StartsWith("168e67743499",Read(root).History!.OriginId);
        Assert.StartsWith("f7294f8dc394",Read(root,Actor).History!.OriginId);
        Assert.Equal(Same,State(root));
        Assert.All(Read(root,Actor).Files,f => Assert.Equal(Same,f.State));
        var mixed = Fixture("mixed");
        Assert.Equal(Changed,State(mixed));
        var person = Read(mixed,Actor);
        Assert.Equal([Same,Changed,Added],person.Media.Select(f => f.State));
        Assert.Equal(Changed,Assert.Single(person.Settings).State);
        const string relocated = "assets/backgrounds/night_168e6774.png";
        var alt = Fixture("alternate");
        Assert.Equal(Same,State(alt,relocated));
        Assert.Equal(Terms,Read(alt,relocated).History!.Source);
        var timestamp = File.GetLastWriteTimeUtc(FileAt(root,Bg));
        Put(root,Bg,Blue);
        File.SetLastWriteTimeUtc(FileAt(root,Bg),timestamp);
        Assert.Equal(Changed,State(root));
        Put(root,Bg,Red);
        Assert.Equal(Same,State(root));
        File.Delete(FileAt(root,Second));
        Assert.Equal([Same,Missing],Read(root,Actor).Media.Select(f => f.State));
        Put(root,Second,Blue);
        Put(root,Config,"{\"x\":1}"u8.ToArray());
        Assert.All(Read(root,Actor).Media,f => Assert.Equal(Same,f.State));
        Assert.Equal(Changed,Read(root,Actor).Settings.Single().State);
        using var locked = File.Open(FileAt(root,Second),FileMode.Open,FileAccess.Read,FileShare.None);
        Assert.Equal([Same,Unknown],Read(root,Actor).Media.Select(f => f.State));
        Assert.NotNull(Read(root,Actor).Files.Single(f => f.Path == Second).Problem);
    }

    [Fact]
    public void D04_C03_C07_RepackAndReapply()
    {
        var root = Fixture("mixed");
        var paths = Paths();
        var s = Start(paths);
        var saved = s.StoreContent(root,new(Bg));
        Assert.Null(saved.Problem);
        Assert.NotEmpty(saved.Warnings);
        var item = saved.Item!;
        Assert.StartsWith("9cdaabe11bd1",item.Id);
        var receipt = item.Id + ".source.json";
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(File.ReadAllText(FileAt(Data,receipt))),
            JsonNode.Parse(File.ReadAllText(FileAt(paths.LibraryDirectory,receipt)))));
        Assert.NotNull(s.ListLocally(item,Terms,true).Problem);
        var other = Start(Paths());
        var imported = other.ImportPackage(FileAt(paths.LibraryDirectory,item.FileName));
        Assert.Null(imported.Problem);
        var target = Empty();
        Assert.Null(other.ApplyContent(target,imported.Item!).Problem);
        var current = Read(target);
        Assert.Equal(item.Id,current.History!.Id);
        Assert.StartsWith("168e67743499",current.History.OriginId);
        Assert.Equal(Changed,State(target));
        Put(target,Bg,Red);
        Assert.Equal(Same,State(target));
        var loose = new ContentImport(FileAt(root,Bg),"배경","renamed");
        Assert.NotNull(s.ImportContent(loose,Terms,true).Problem);
        var copy = Empty();
        Assert.Null(s.CopyFileContent(loose,copy).Problem);
        Assert.Equal(Changed,State(copy,"assets/backgrounds/renamed.png"));
        Assert.Equal(Terms,Read(copy,"assets/backgrounds/renamed.png").History!.Source);
    }

    [Fact]
    public void D06_LegacyUnknownIsNeverPromoted()
    {
        var root = Fixture();
        var json = Json(root);
        json["format"] = "ked-sources/1";
        foreach (var c in json["credits"]!.AsArray())
        {
            c!.AsObject().Remove("originId");
            c.AsObject().Remove("baseline");
            c["id"] = c["id"]!.ToString().ToUpperInvariant();
        }
        Write(root,json);
        var before = File.ReadAllBytes(FileAt(root,Ledger));
        Assert.Equal(SourceRecord.Recorded,Read(root).Record);
        Assert.Equal(Unknown,State(root));
        var s = Start(Paths());
        var item = s.StoreContent(root,new(Bg)).Item!;
        var next = Empty();
        Assert.Null(s.ApplyContent(next,item).Problem);
        Assert.Equal(Unknown,State(next));
        Assert.Equal(Read(root).History!.Id,Read(next).History!.OriginId);
        Assert.Equal(before,File.ReadAllBytes(FileAt(root,Ledger)));
        var plain = Fixture();
        json = Json(plain);
        json["credits"]![0]!["source"] = null;
        Write(plain,json);
        Assert.Equal(SourceRecord.NoTerms,Read(plain).Record);
        Assert.Equal(Same,State(plain));
        File.Delete(FileAt(plain,Ledger));
        Assert.Equal(SourceRecord.Absent,Read(plain).Record);
        Assert.Equal(Unknown,State(plain));
    }

    [Fact]
    public void D06_C10_InvalidatesWholeLedger()
    {
        var root = Fixture();
        foreach (string error in new[] { "duplicate","case","field","hash","size","id","path","kind","version","key","absent","null" })
        {
            var json = Json(Fixture());
            var credits = json["credits"]!.AsArray();
            var c = credits[1]!;
            var part = c["baseline"]!["files"]![0]!;
            switch (error)
            {
                case "duplicate": credits.Add(c.DeepClone()); break;
                case "case": credits.Add(c.DeepClone()); credits[2]!["target"] = "assets/portraits/Mina"; break;
                case "field": c["extra"] = 1; break;
                case "hash": part["sha256"] = new string('0',64); break;
                case "size": part["size"] = -1; break;
                case "id": c["id"] = "unknown"; break;
                case "path": c["target"] = "../bad"; break;
                case "kind": c["target"] = "assets/audio/bell.wav"; break;
                case "version": json["format"] = "ked-sources/3"; break;
                case "absent": c.AsObject().Remove("source"); break;
                case "null": credits.Add(null); break;
            }
            var text = json.ToJsonString();
            if (error == "key") text = text.Insert(1,"\"format\":\"ked-sources/2\",");
            File.WriteAllText(FileAt(root,Ledger),text);
            Assert.Equal(SourceRecord.Invalid,Read(root).Record);
            Assert.Equal(Unknown,State(root));
            Assert.NotNull(Start(Paths()).StoreContent(root,new(Bg)).Problem);
        }
        var clone = Start(Paths()).SaveProjectCopy(KedProject.Read(root).Project!,temp.Root,"invalidCopy");
        Assert.Null(clone.Problem);
        Assert.NotNull(clone.SourceProblem);
        Assert.Equal(File.ReadAllBytes(FileAt(root,Ledger)),File.ReadAllBytes(FileAt(clone.Project!.Folder,Ledger)));
    }

    [Fact]
    public void PortraitPreviewStartsWithoutOneOrSettings()
    {
        var root = Empty();
        Put(root, Actor + "/a/02.PNG", Red);
        var info = Start(Paths()).DescribePortrait(new(Actor), root, null, null);
        Assert.False(info.HasSettings);
        Assert.Equal("02", info.Label(Assert.Single(info.Codes)));
        Assert.Equal(Red, info.Picture("a", "02"));
        Assert.Null(info.Picture("a", "01"));
    }

    [Fact]
    public void PortraitPreviewReadsOnlySelectedImageAndCopiesWholeActor()
    {
        var root = Empty();
        var paths = Paths();
        var config = """{"format":"ked-character/1","expressions":{"02":"웃음","03":"놀람"},"outfits":{"b":{"offset":[35,160]}}}"""u8.ToArray();
        Put(root, Config, config);
        Put(root, First, Red);
        Put(root, Second, Blue);
        Put(root, Actor + "/a/03.png", Red);
        Put(root, Actor + "/b/03.png", Blue);
        Put(root, Actor + "/b/01.png", Red);
        var item = Start(paths).StoreContent(root, new(Actor)).Item!;
        var session = Start(paths);
        var part = Assert.Single(session.StudioContents().Items);
        var info = session.DescribePortrait(item.Unit, null, item, null);
        Assert.True(info.HasSettings);
        Assert.Null(info.Warning);
        Assert.Equal(3, info.Count("a"));
        Assert.Equal(2, info.Count("b"));
        Assert.Equal(["01", "02 · 웃음", "03 · 놀람"], info.Codes.Select(info.Label));
        Assert.Null(info.Picture("b", "02"));
        Assert.Equal(Blue, info.Picture("b", "03"));
        var project = session.OpenProject(Empty()).Project!;
        Assert.Null(session.ApplyReviewedContent(project, part).Problem);
        Assert.True(session.ApplyReviewedContent(project, part).Skipped);
        Assert.False(File.Exists(FileAt(project.Folder, Actor + "/b/02.png")));
        foreach (var path in item.Unit.SourceFiles(root))
            Assert.Equal(File.ReadAllBytes(FileAt(root, path)), File.ReadAllBytes(FileAt(project.Folder, path)));

        using (var zip = ZipFile.Open(FileAt(paths.LibraryDirectory, item.FileName), ZipArchiveMode.Update))
        {
            using var stream = zip.GetEntry(Actor + "/b/03.png")!.Open();
            stream.WriteByte(0);
        }
        Assert.Equal(Red, info.Picture("a", "03"));
        Assert.Throws<InvalidDataException>(() => info.Picture("b", "03"));
    }

    [Fact]
    public void BatchLibraryReviewSeparatesDuplicatesFromChangedEvidence()
    {
        var root = Fixture();
        var paths = Paths();
        var session = Start(paths);
        var file = new ContentImport(FileAt(root, Bg), "배경", "night");
        var reviewed = ReviewMedia(file).File!;
        Assert.Null(session.ImportContent(reviewed).Problem);
        Assert.True(session.ImportContent(reviewed).Skipped);
        var part = Assert.Single(session.StudioContents().Items);
        var target = session.OpenProject(Empty()).Project!;
        Assert.Null(session.ApplyReviewedContent(target, part).Problem);
        Assert.Equal(Terms, Read(target.Folder).History!.Source);

        var changed = Json(root);
        changed["credits"]![0]!["source"]!["terms"] = "다른 조건";
        Write(root,changed);
        Assert.Contains("바뀌었습니다", session.ImportContent(reviewed).Problem);
        var conflict = session.ImportContent(ReviewMedia(file).File!);
        Assert.False(conflict.Skipped);
        Assert.Contains("다른 출처", conflict.Problem);
        Assert.Equal(part, Assert.Single(session.StudioContents().Items));

        var other = session.OpenProject(Empty()).Project!;
        File.Delete(FileAt(paths.LibraryDirectory,part.Item.Id + ".source.json"));
        Assert.Contains("출처", session.ApplyReviewedContent(other, part).Problem);
        Assert.False(File.Exists(FileAt(other.Folder,Bg)));
        Assert.False(File.Exists(FileAt(other.Folder,Ledger)));
    }

    [Fact]
    public void D07_C11_KeepOriginalOnConflictFailedImportAndRollback()
    {
        var root = Fixture();
        var paths = Paths();
        var s = Start(paths);
        var item = s.StoreContent(root,new(Bg)).Item!;
        var meta = FileAt(paths.LibraryDirectory,item.Id + ".source.json");
        var archive = FileAt(paths.LibraryDirectory,item.FileName);
        var receipt = File.ReadAllBytes(meta);
        var package = File.ReadAllBytes(archive);
        var changed = Json(root);
        changed["credits"]![0]!["source"]!["terms"] = "다른 조건";
        Write(root,changed);
        Assert.Contains("다른 출처",s.StoreContent(root,new(Bg)).Problem);
        Assert.Equal(receipt,File.ReadAllBytes(meta));
        Assert.Equal(package,File.ReadAllBytes(archive));
        Assert.Equal(2,Directory.GetFiles(paths.LibraryDirectory).Length);

        var receiver = Paths();
        var other = Start(receiver);
        var bad = JsonNode.Parse(receipt)!;
        bad["id"] = new string('0',64);
        File.WriteAllText(meta,bad.ToJsonString());
        Assert.NotNull(other.ImportPackage(archive).Problem);
        Assert.Empty(Directory.GetFiles(receiver.LibraryDirectory));
        File.WriteAllBytes(meta,new byte[8*1024*1024 + 1]);
        Assert.Contains("8 MiB",other.ImportPackage(archive).Problem);
        File.WriteAllBytes(meta,receipt);
        var selected = InspectPackage(archive).Part!;
        File.Delete(meta);
        Assert.NotNull(other.ImportPackage(archive,selected).Problem);
        Assert.Empty(Directory.GetFiles(receiver.LibraryDirectory));
        Assert.Null(other.ImportPackage(archive).Problem);
        Assert.Null(other.StudioContents().Items.Single().Source);
        Assert.Single(Directory.GetFiles(receiver.LibraryDirectory));
        Assert.NotNull(other.ListLocally(item,Terms).Problem);
        Assert.Null(other.ListLocally(item,Terms,confirmed:true).Problem);
        File.WriteAllBytes(meta,receipt);

        var dst = Empty();
        Put(dst,Ledger,new byte[8*1024*1024+1]);
        Assert.Contains("8 MiB",s.ApplyContent(dst,item).Problem);
        Assert.False(File.Exists(FileAt(dst,Bg)));
        var ledger = FileAt(dst,Ledger);
        File.WriteAllText(ledger,"{\"format\":\"ked-sources/2\",\"credits\":[]}");
        var prior = File.ReadAllBytes(ledger);
        using (var held = File.Open(ledger,FileMode.Open,FileAccess.Read,FileShare.Read))
        {
            if (OperatingSystem.IsWindows()) Assert.NotNull(s.ApplyContent(dst,item).Problem);
        }
        Assert.False(File.Exists(FileAt(dst,Bg)));
        Assert.Equal(prior,File.ReadAllBytes(ledger));
        if (Directory.Exists(FileAt(dst,".ked"))) Assert.Empty(Directory.GetFileSystemEntries(FileAt(dst,".ked")));
    }

    [Fact]
    public void D07_RejectsOversizeV2OutputWithoutMigratingLegacyLedger()
    {
        var project = Empty();
        var old = FileAt(project,Ledger);
        using (var stream = File.Create(old))
        using (var writer = new System.Text.Json.Utf8JsonWriter(stream,
            new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            writer.WriteStartObject();
            writer.WriteString("format","ked-sources/1");
            writer.WriteStartArray("credits");
            string terms = new('한',300);
            for (int i = 0; i < 4500; i++)
            {
                writer.WriteStartObject();
                writer.WriteString("target",$"assets/backgrounds/f{i}.png");
                writer.WriteString("id",i.ToString("x64"));
                writer.WriteStartObject("source");
                writer.WriteString("creator","A");
                writer.WriteString("title","B");
                writer.WriteString("terms",terms);
                writer.WriteEndObject();
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        var bytes = File.ReadAllBytes(old);
        Assert.True(bytes.Length < 8 * 1024 * 1024);
        var session = Start(Paths());
        var failed = session.CopyProjectContent(Fixture(),project,new(Bg));
        Assert.Contains("8 MiB",failed.Problem);
        Assert.Equal(bytes,File.ReadAllBytes(old));
        Assert.False(File.Exists(FileAt(project,Bg)));
        Assert.Empty(Directory.GetFileSystemEntries(FileAt(project,".ked")));
    }

    [Fact]
    public void C02_PagesAreIndependentAndRequiredPagesMustBeReadable()
    {
        const string page = "story/chapters/a.vnstory.json";
        var original = Empty();
        CopyTree(Path.Combine(AppContext.BaseDirectory,"templates/classic/content/story"),FileAt(original,"story"));
        File.Move(FileAt(original,"story/chapters/sf_a.vnstory.json"),FileAt(original,page));
        Put(original,Story,"""{"files":[{"path":"chapters/a.vnstory.json"}]}"""u8.ToArray());
        var s = Start(Paths());
        var item = s.StoreContent(original,new("story"));
        Assert.Null(item.Problem);
        var project = Empty();
        Assert.Null(s.ApplyContent(project,item.Item!).Problem);
        File.AppendAllText(FileAt(project,page)," ");
        var rows = Read(project,"story").Files;
        Assert.Equal(Changed,rows.Single(f => f.Path == page).State);
        Assert.Equal(Same,rows.Single(f => f.Path == Story).State);
        File.Delete(FileAt(project,page));
        Assert.Equal(Missing,Read(project,"story").Files.Single(f => f.Path == page).State);
        Assert.NotNull(s.CopyProjectContent(project,Empty(),new("story")).Problem);
    }

    private static void SetScript(string project)
    {
        CopyTree(Path.Combine(AppContext.BaseDirectory,"templates/classic/content/game/script"),FileAt(project,"game/script"));
        File.WriteAllText(FileAt(project,"game/script/open.yarn"),
            "title: open\n---\n<<at in bg_spawn bg night stage00>>\n<<at in slot s1 stage00 14>>\n<<at in cast s1 mina a 1>>\n안녕 #line:open\n===\n");
    }

    private (LauncherSession Session,string Project) Prepare(string root)
    {
        var paths = new LauncherPaths(Directory.CreateDirectory(Path.Combine(root,"launcher")).FullName);
        var s = Start(paths);
        var donor = Empty();
        Put(donor,Bg,Red);
        Put(donor,First,Red);
        Put(donor,Second,Blue);
        Put(donor,Config,"{}"u8.ToArray());
        Put(donor,Story,"""{"files":[],"speakers":[{"name":"mina"}],"chapters":[{"chapterId":"ch","episodes":[{"sceneId":"open"}]}]}"""u8.ToArray());
        foreach (var target in new[] { "story",Bg,Actor })
        {
            var item = s.StoreContent(donor,new(target)).Item!;
            Assert.Null(s.ListLocally(item,Terms,confirmed:true).Problem);
            File.Delete(Path.Combine(paths.LibraryDirectory,item.FileName));
        }
        foreach (var offer in s.MarketContents().Items) Assert.Null(s.Collect(offer).Problem);
        Directory.Delete(Path.Combine(paths.Root,"market"),true);
        Put(paths.Root,"export/KedStart.exe","test-only"u8.ToArray());
        var install = s.InstallTemplate(TemplateFixture.Package(temp,"classic"));
        Assert.True(install.Problem == null,install.Problem);
        var template = install.Package!;
        var assembled = s.Assemble(root,"project",s.StudioContents().Items,template);
        Assert.Null(assembled.Problem);
        var project = assembled.Project!.Folder;
        SetScript(project);
        Assert.All(new[] { Bg, Actor, "story" },target =>
        {
            var value = Read(project,target);
            Assert.Equal(Terms,value.History!.Source);
            Assert.All(value.Files,row => Assert.Equal(Same,row.State));
        });
        Assert.Empty(s.ReviewDistribution(project).Review!.RequiredConfirmations);
        File.Copy(FileAt(project,Ledger),FileAt(root,"original.json"));
        return (s,project);
    }

    [Fact]
    public void C02_C08_C09_StoryAndAlternateRetainOriginal()
    {
        var (s,root) = Prepare(temp.Root);
        File.AppendAllText(FileAt(root,Story)," ");
        var fresh = Start(Paths());
        var next = Empty();
        Assert.Null(fresh.CopyProjectContent(root,next,new("story")).Problem);
        Assert.Equal(Changed,State(next,"story"));
        var story = fresh.StoreContent(root,new("story")).Item!;
        Assert.NotEqual(story.Id,Read(root,"story").History!.Id);
        Assert.NotNull(fresh.ListLocally(story,Terms,true).Problem);
        Assert.NotNull(fresh.ImportContent(new(FileAt(root,Story),"원고","새 제목"),Terms,true).Problem);
        var copy = Empty();
        Assert.Null(fresh.ApplyContent(copy,story).Problem);
        Assert.Equal(Changed,State(copy,"story"));
        Alternate(s,root,temp.Root);
    }

    private void Alternate(LauncherSession s,string root,string parent)
    {
        var other = Fixture("mixed");
        var bg = s.StoreContent(other,new(Bg)).Item!;
        var actor = s.StoreContent(other,new(Actor)).Item!;
        var plan = s.LoadCasting(root).Plan!;
        var picks = plan.Fields.Where(f => f.Kind != CastingKind.Music).ToDictionary(f => f.Key,
            f => plan.Options.Single(o => f.Kind == CastingKind.Background ? o.Package == bg :
                o.Package == actor && o.Path.EndsWith("/02.png",StringComparison.Ordinal)));
        Assert.All(picks.Values,p => Assert.True(p.SeparateCopy));
        Assert.Null(s.SaveCasting(plan,picks,false).Problem);
        var clone = s.SaveProjectCopy(KedProject.Read(root).Project!,parent,"alternate");
        Assert.Null(clone.Problem);
        var folder = clone.Project!.Folder;
        Assert.Equal(File.ReadAllBytes(FileAt(root,Ledger)),File.ReadAllBytes(FileAt(folder,Ledger)));
        var report = Start(Paths()).CheckProduction(folder).Report!;
        Assert.Equal(5,report.Sources.Count);
        Assert.Equal(Same,State(folder));
        foreach (var option in picks.Values)
        {
            var value = Read(folder,option.ImportTarget!);
            Assert.Equal(option.Package!.Id,value.History!.Id);
            Assert.Equal(Terms,value.History.Source);
            Assert.Equal(Changed,value.Files.Single(f => f.Path == option.Path).State);
        }
    }

    [Fact]
    public void C12_C13_C15_D08_ApprovalIsBoundToOneReview()
    {
        var (s,project) = Prepare(temp.Root);
        Put(project,Config,"{\"x\":1}"u8.ToArray());
        var settings = s.ReviewDistribution(project).Review!;
        Assert.Contains(Config,Assert.Single(settings.RequiredConfirmations));
        Assert.Contains(First + " · 원본 일치",settings.Credits);
        Put(project,Actor + "/a/03.png",Blue);
        var changed = s.ReviewDistribution(project).Review!;
        Assert.Contains("03.png · 추가",changed.Credits);
        Assert.Equal(2,changed.RequiredConfirmations.Count);
        Assert.NotNull(s.ExportDistribution(changed,temp.Root,"unapproved").Problem);
        Assert.False(File.Exists(FileAt(temp.Root,"unapproved.zip")));
        var approved = changed.ConfirmTerms();
        var json = Json(project);
        json["credits"]![0]!["source"]!["terms"] = "조건 수정";
        Write(project,json);
        Assert.Contains("다시 검사",s.ExportDistribution(approved,temp.Root,"stale").Problem);
        var reviewed = s.ReviewDistribution(project).Review!.ConfirmTerms();
        var time = File.GetLastWriteTimeUtc(FileAt(project,Bg));
        Put(project,Bg,Blue);
        File.SetLastWriteTimeUtc(FileAt(project,Bg),time);
        Assert.Contains("다시 검사",s.ExportDistribution(reviewed,temp.Root,"changed").Problem);
        Assert.Empty(Directory.GetFiles(temp.Root,"*.zip"));
        Assert.Empty(Directory.GetFiles(temp.Root,"*.part"));
        var current = s.ReviewDistribution(project).Review!.ConfirmTerms();
        Assert.Null(s.ExportDistribution(current,temp.Root,"first").Problem);
        Assert.NotNull(s.ExportDistribution(current,temp.Root,"second").Problem);
    }

    private void Verify(string root,LauncherSession s)
    {
        var project = FileAt(root,"project");
        Assert.Equal(File.ReadAllBytes(FileAt(root,"original.json")),File.ReadAllBytes(FileAt(project,Ledger)));
        void Check(string folder)
        {
            Assert.Equal(Changed,State(folder));
            var actor = Read(folder,Actor);
            Assert.Equal([Same,Changed],actor.Media.Select(f => f.State));
            Assert.Equal(Same,actor.Settings.Single().State);
            Assert.Equal(Blue,File.ReadAllBytes(FileAt(folder,Bg)));
            Assert.Equal(Red,File.ReadAllBytes(FileAt(folder,First)));
            Assert.Equal(Red,File.ReadAllBytes(FileAt(folder,Second)));
            Assert.Equal(Terms,actor.History!.Source);
        }
        Check(project);
        string Destination(string name)
        {
            var folder = FileAt(root,name);
            Assert.Null(KedProject.Create(folder,KedProject.Read(project).Project!.Template));
            return folder;
        }
        var direct = Destination("direct");
        var reapplied = Destination("reapplied");
        foreach (string target in new[] { "story",Bg,Actor })
        {
            Assert.Null(s.CopyProjectContent(project,direct,new(target)).Problem);
            var saved = s.StoreContent(project,new(target));
            var item = target == "story" ? s.StudioContents().Items.Single(p => p.Item.Unit.IsStory).Item : saved.Item!;
            Assert.Null(s.ApplyContent(reapplied,item).Problem);
            Assert.Equal(Read(project,target).History!.OriginId,Read(reapplied,target).History!.OriginId);
        }
        foreach (var folder in new[] { direct,reapplied })
        {
            Check(folder);
            CopyTree(FileAt(project,"game"),FileAt(folder,"game"));
            Assert.Null(s.ReviewDistribution(folder).Problem);
        }
        Put(project,"assets/backgrounds/spare.png",Red);
        foreach (var all in new[] { false,true })
        {
            var (review,error) = s.ReviewDistribution(project,all);
            Assert.Null(error);
            Assert.Equal(all ? 3 : 2,review!.RequiredConfirmations.Count);
            Assert.Contains(Bg + " · 변경",review.Credits);
            Assert.Contains(First + " · 원본 일치",review.Credits);
            Assert.Contains(Second + " · 변경",review.Credits);
            Assert.Contains(Terms.Terms,review.Credits);
            string title = all ? "All" : "Used";
            var result = s.ExportDistribution(review.ConfirmTerms(),root,title);
            Assert.Null(result.Problem);
            using var zip = ZipFile.OpenRead(result.File!);
            using var reader = new StreamReader(zip.GetEntry("Credits.txt")!.Open());
            Assert.Equal(title + review.Credits[review.Title.Length..],reader.ReadToEnd());
            Assert.Equal(all,zip.Entries.Any(e => e.FullName.EndsWith("/spare.png",StringComparison.Ordinal)));
            foreach (var path in new[] { Bg,First,Second,Config })
            {
                using var output = new MemoryStream();
                using var stream = zip.Entries.Single(e => e.FullName.EndsWith("/"+path,StringComparison.Ordinal)).Open();
                stream.CopyTo(output);
                Assert.Equal(File.ReadAllBytes(FileAt(project,path)),output.ToArray());
            }
        }
        Assert.Equal(File.ReadAllBytes(FileAt(root,"original.json")),File.ReadAllBytes(FileAt(project,Ledger)));
    }

    [Fact]
    public void RoundTrip()
    {
        var root = Environment.GetEnvironmentVariable("KED_R04_TEST_ROOT");
        var step = Environment.GetEnvironmentVariable("KED_R04_TEST_STEP");
        if (root == null || step == null)
        {
            var (session,project) = Prepare(temp.Root);
            Put(project,Bg,Blue);
            Put(project,Second,Red);
            Verify(temp.Root,session);
            return;
        }
        if (step == "prepare")
        {
            Assert.Empty(Directory.EnumerateFileSystemEntries(root));
            var (s,project) = Prepare(root);
            var clone = s.SaveProjectCopy(KedProject.Read(project).Project!,root,"casting");
            Assert.Null(clone.Problem);
            Alternate(Start(Paths()),clone.Project!.Folder,root);
            File.WriteAllText(FileAt(root,"test-only.txt"),"Launcher R04");
            return;
        }
        Assert.Equal("verify",step);
        Assert.Equal("Launcher R04",File.ReadAllText(FileAt(root,"test-only.txt")));
        Verify(root,Start(new LauncherPaths(FileAt(root,"launcher"))));
    }
}
