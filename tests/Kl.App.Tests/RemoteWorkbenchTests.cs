using Avalonia.Controls;
using Avalonia.Threading;
using Kl.Core;
using Kl.Core.Tests;
using WB = Ked.Workbench;

namespace Kl.App.Tests;

public sealed class RemoteFactAttribute : TheoryAttribute
{
    public RemoteFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("KWB_TEST_EXE") == null ||
            Environment.GetEnvironmentVariable("KWB_TEST_BUNDLE") == null) Skip = "Requires a Workbench publish and a template bundle";
    }
}

public sealed class RemoteWorkbenchTests
{
    [RemoteFact]
    [InlineData(false)]
    [InlineData(true)]
    public void LauncherOpensRealWorkbenchAndRestoresPlayer(bool editorFirst)
    {
        using var temp = new TempFolder();
        string source = Environment.GetEnvironmentVariable("KWB_TEST_BUNDLE")!;
        var paths = new LauncherPaths(temp.Sub("launcher"));
        foreach (string file in Directory.EnumerateFiles(source,"*",SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(source,file);
            if (relative.Split(Path.DirectorySeparatorChar)[0] is not ("templates" or "tools" or "tools.json")) continue;
            string target = Path.Combine(paths.Root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file,target);
        }
        var session = new LauncherSession(paths,ToolsFile.Read(paths.ToolsFile),new FolderReleaseSource(temp.Sub("feed")),
            new SystemProcessStarter(),LauncherSession.DevelopmentVersion);
        var templateId = Environment.GetEnvironmentVariable("KWB_TEST_TEMPLATE") ?? "ked-template-classic";
        var package = session.TemplateList().First(t => t.Id == templateId).Package!;
        var copy = session.CreateTemplateProject(package,temp.Sub("work"),"통합 시험",true);
        Assert.Null(copy.Problem);
        string root = copy.Project!.Folder;
        Assert.Null(session.OpenProject(root).Problem);
        var writer = session.Workbench()!.Tools.Single(t => t.Role == ToolsFile.WriterRole);
        var directorName = Path.GetFileNameWithoutExtension(session.ResolveEditor(writer).Program!.Path);
        string settings = temp.Sub("settings");
        string original = Environment.GetEnvironmentVariable("KWB_TEST_EXE")!;
        string exe = Path.Combine(temp.Sub("workbench"), Path.GetFileName(original));
        File.Copy(original, exe);
        File.Copy(Path.Combine(Path.GetDirectoryName(original)!, "workbench.json"),
            Path.Combine(Path.GetDirectoryName(exe)!, "workbench.json"));
        try { Exercise(); }
        finally
        {
            // Workbench reports Closed before Unity releases the copied native libraries.
            foreach (string name in new[] { "KedWorkbench", directorName, "KedPlayer", "KedCycle" })
            foreach (var child in System.Diagnostics.Process.GetProcessesByName(name))
            using (child)
            {
                try
                {
                    if (!child.HasExited && child.MainModule?.FileName is { } path &&
                        path.StartsWith(temp.Root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                        !child.WaitForExit(5000))
                    {
                        child.Kill();
                        child.WaitForExit();
                    }
                }
                catch (InvalidOperationException) when (child.HasExited) { }
            }
        }

        void Exercise() => HeadlessUi.Run(() =>
        {
            var window = new MainWindow(session,null,false)
            {
                WorkbenchExe = exe,
                WorkbenchSettings = settings
            };
            window.Show();
            void Until(Func<bool> done)
            {
                var end = DateTime.UtcNow.AddSeconds(20);
                while (!done() && DateTime.UtcNow < end)
                {
                    Dispatcher.UIThread.RunJobs();
                    if (session.Remote != null) HeadlessUi.Pump(window.PollWorkbench());
                    Thread.Sleep(80);
                }
                Assert.True(done(),window.StatusText+" "+session.Remote);
            }
            WB.Status? Send(string action,string? value = null) => WB.Control.Send(WB.Wire.Pipe(settings),
                new(2,session.Remote?.Session,session.Remote?.ProjectId,WB.Start.NewId(),action,new(value))).GetAwaiter().GetResult();
            try
            {
                if (editorFirst)
                {
                    window.HandleInspectionAction(session.Workbench()!, "시나리오 편집");
                    Until(() => session.Remote is { Editors:true, Modal:false });
                }
                else
                {
                    window.ProjectDetails.Click("작업 공간 열기");
                    Until(() => session.Remote is { Visible:true, Modal:false });
                }
                Assert.Equal("Closed",session.Remote!.Game);
                Assert.False(PlayerLink.IsRunning(root));
                Assert.DoesNotContain(session.Workbench()!.Tools,t => t.Role == ToolsFile.AssetsRole);
                Assert.Equal("ok", Send("Editor","assets")?.Result);
                Assert.Equal("ok", Send("Editor","assets")?.Result);
                var play = Send("Game");
                Assert.NotNull(play);
                Assert.True(play.Game is "Starting" or "Running", play.Result);
                Until(() => session.Remote?.Game == "Running");
                var state = session.Remote!;
                Assert.Equal(root,state.Root);
                Assert.True(state.Visible);
                Assert.Equal(WindowState.Normal, window.WindowState);
                Assert.Equal(state.Root,session.WorkspaceFolder);
                Assert.True(PlayerLink.IsRunning(root));
                if (!editorFirst) Assert.Equal("ok",Send("Editor","writer")?.Result);
                string? editorTitle = null;
                string expected = " — " + Path.GetFileName(root);
                try
                {
                    Until(() => session.Remote is { Editors:true, Modal:false });
                    Assert.Null(Send("CloseToolbar")); // Protocol v2 rejects blocked commands.
                    Assert.True(Send("GetState")?.Visible);
                }
                finally
                {
                    // Only the Director launched from this test's isolated copy.
                    foreach (var director in System.Diagnostics.Process.GetProcessesByName(directorName))
                    using (director)
                    {
                        if (director.MainModule?.FileName is not { } path ||
                            !path.StartsWith(paths.Root + Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)) continue;
                        for (int i=0; i<100 && !director.HasExited; i++)
                        {
                            director.Refresh();
                            Dispatcher.UIThread.RunJobs();
                            editorTitle = director.MainWindowTitle;
                            if (editorTitle.EndsWith(expected, StringComparison.Ordinal) &&
                                director.Responding && director.CloseMainWindow()) break;
                            Thread.Sleep(100);
                        }
                    }
                }
                Assert.EndsWith(expected, editorTitle);
                Until(() => session.Remote?.Editors == false);
                Assert.Equal("ok",Send("CloseToolbar")?.Result);
                Until(() => session.Remote?.Visible == false);
                Assert.Null(session.WorkspaceFolder);
                Assert.True(PlayerLink.IsRunning(root));
                window.Close();
                Assert.False(window.IsVisible);
                session = new LauncherSession(paths,ToolsFile.Read(paths.ToolsFile),new FolderReleaseSource(temp.Sub("restart")), new SystemProcessStarter(),LauncherSession.DevelopmentVersion);
                window = new MainWindow(session,null,false)
                {
                    WorkbenchExe = exe,
                    WorkbenchSettings = settings
                };
                window.Show();
                Until(() => session.Remote?.Pid == state.Pid);
                window.ProjectRows.Single().Open();
                Until(() => session.Remote?.Visible == true);
                Assert.Equal(state.Pid,session.Remote!.Pid);
                Assert.Equal("ok",Send("CloseGame")?.Result);
                Until(() => session.Remote?.Game == "Closed");
                Assert.Equal("ok",Send("Close")?.Result);
                Until(() => session.Remote == null);
            }
            finally
            {
                if (Send("GetState") is { } live)
                {
                    session.ReportWorkbench(live);
                    Send("CloseGame");
                    Send("CloseToolbar");
                    using var host = System.Diagnostics.Process.GetProcessById(live.Pid);
                    host.WaitForExit(8000);
                }
                window.Close();
            }
        });
    }
}
