namespace Kl.Core;

public sealed partial class LauncherSession
{
    // 두 버전의 설치 견본에 포함된 리소스만 사용한다.
    public static PlayerTemplate StarterPlayer { get; } = PlayerTemplate.Standard(new(0, 6, 0));
    private static PlayerTemplate StarterPlayer070 { get; } = PlayerTemplate.Standard(new(0, 7, 0));
    public PlayerTemplate PreferredStarter => InstalledPlayer == new ToolVersion(0, 7, 0) ? StarterPlayer070 : StarterPlayer;
    private static readonly string[] StarterAssets = [
        "backgrounds/dune_dusk.png", "audio/bazaar_theme.wav", "portraits/maru/character.json",
        "portraits/maru/a/02.png", "portraits/maru/a/03.png"
    ];

    private static void WriteStarter(string root, string installed, PlayerTemplate template)
    {
        var assembly = typeof(LauncherSession).Assembly;
        foreach (string resource in assembly.GetManifestResourceNames().Where(n => n.StartsWith("Starter/", StringComparison.Ordinal)))
        {
            string relative = resource["Starter/".Length..].Replace('\\', '/');
            if (relative == "stories/first/staging/composed.json") relative = "stories/first/staging/.composed.json";
            string target = Path.Combine(root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using var input = assembly.GetManifestResourceStream(resource)!;
            using var output = File.Create(target);
            input.CopyTo(output);
        }
        foreach (string asset in StarterAssets)
        {
            string file = ContentUnit.Resolve(installed, $"{SampleFolderName}/assets/{asset}");
            string target = ContentUnit.Resolve(root, "assets/" + asset);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
        File.WriteAllBytes(Path.Combine(root, SelectionFile), SelectionBytes(template));
    }

    // 선택과 실행은 창이 성공 결과를 받은 뒤 결정한다. 실패한 임시 폴더만 정리한다.
    public ProjectRead CreateStarter(string parent, string name, PlayerTemplate template)
    {
        string? temp = null;
        try
        {
            if (template != StarterPlayer && template != StarterPlayer070)
                throw new InvalidDataException("이 시작 장면에 맞는 기본 Player 0.6.0 또는 0.7.0을 선택하세요.");
            string executable = ResolvePlayer(template, template.ProjectVersion, true);
            (parent, string destination) = ProjectDestination(parent, name);

            temp = Directory.CreateDirectory(Path.Combine(parent, $".ked-start-{Guid.NewGuid():N}")).FullName;
            string stage = Path.Combine(temp, name);
            if (KedProject.Create(stage, template.ProjectVersion) is { } error) throw new InvalidDataException(error);
            WriteStarter(stage, Path.GetDirectoryName(executable)!, template);
            StorySync.CheckCurrent(stage, "first");
            var scene = new DistributionStory(stage, "first");
            scene.Inspect(false);
            if (scene.Lines != 3 || scene.Episodes != 1 || scene.Warnings.Count != 0 ||
                KedProject.Read(stage).Project?.Stories is not [{ Name: "first", Manuscripts.Count: 1 }])
                throw new InvalidDataException("시작 장면의 원고와 재생 자료를 확인하세요.");
            ResolvePlayer(template, template.ProjectVersion, true);
            Directory.Move(stage, destination);
            return KedProject.Read(destination);
        }
        catch (Exception e) when (ContentError(e)) { return new(null, e.Message); }
        finally
        {
            if (temp != null)
            {
                try { Directory.Delete(temp, true); }
                catch (Exception e) when (ContentError(e)) { }
            }
        }
    }
}
