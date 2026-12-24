# WB09 · 내장 작업 공간 제거 기준

기준 Launcher 6d0209c, Workbench 87c6f7c. 아래 표는 호출부와 검증 책임을 기준으로 구분한다. 마지막 목록은 해당 커밋에서 조사한 파일과 줄 번호다.

| 진입점 및 의존성 | 처리와 검증 |
|---|---|
| release.yml → Kl.App, Kl.Start | WB10에서 버전을 고정한 독립 빌드와 해시 검사, Debug 준비, 교체 거부, 누락 검사를 추가한다. |
| Program → WorkspaceStart.CreateWindow, Claim, Return, Listen | 단일 실행과 설정 경로는 유지한다. 기본, --manage, --workspace, --classic에서 내장 창 생성만 제거한다. |
| MainWindow.Projects.OpenRecent → StartWorkspace → CompanionWindow 또는 StartExternal | 외부 세션 하나로 통일한다. 목록 선택, 같은 작품 복귀, 다른 작품 전환, 실행 실패 후 연결 해제를 검증한다. |
| CompanionWindow 8개 파일 → WorkspaceWindows, LayoutBook, WindowPlan | Workbench 소유다. Toolbar, Layout, Companion 관련 시험 중 창 조작은 Workbench에서, 관리와 프로젝트는 Launcher에서 확인한다. |
| MainWindow.Workbench → PlayStory, OpenTool, EditorInstall | 설치·여러 원고 선택은 유지한다. 작업 공간 명령은 외부 세션으로 보낸다. 기존 일반 관리 화면의 단독 실행과 제작 세션 연결을 구별한다. |
| WorkspaceTools → LaunchEditor, ContactEditor, FollowPlayerLine → WorkspaceWire, SceneInspection | 편집기 소유권, 위치 추적, F6는 Workbench로 통일한다. TemplateIntegrationTests의 관리·배포 검증을 보존한다. |
| WorkspaceSave → StorySync, CastingBatch | 역방향 저장 수신은 Workbench 소유다. 복사·배포·템플릿 검사와 게임 구성 합성은 Launcher에도 필요하다. 중단 기록과 저장 중 사본·배포를 검사한다. |
| ProjectPlayback, PlayerLink, ReadingChannel, LauncherSession.Reading | 템플릿 검증, 독립 게임 실행, 첫 작품, K05 조건부 모듈의 실제 참조를 유지한다. 작업 공간용 호출만 분리한다. |
| LauncherSession.Workbench, WorkbenchV1, MainWindow.External | 실행 명세, 사용 기록, 제어 채널, 설치 콜백과 재접속은 양쪽 계약으로 유지한다. |
| LauncherSession.WorkspaceFolder, ActiveEditors, Saving | 연결 상태를 한 곳에서 읽는다. 저장 중단 시 쓰기를 차단하고 UI가 닫혀도 자식이 남으면 세션을 유지한다. |

## 기준판 호출부와 테스트 색인

```text
src/Kl.App/CompanionWindow.Display.cs:10:internal sealed partial class CompanionWindow
src/Kl.App/CompanionWindow.Display.cs:58:            if (_session.OwnedEditor(role) is { } editor) yield return editor;
src/Kl.App/CompanionWindow.Keys.cs:11:internal sealed partial class CompanionWindow
src/Kl.App/CompanionWindow.Layout.cs:3:using static Kl.Core.WindowPlan;
src/Kl.App/CompanionWindow.Layout.cs:7:internal sealed partial class CompanionWindow
src/Kl.App/CompanionWindow.Layout.cs:18:        : _session.OwnedEditor(role);
src/Kl.App/CompanionWindow.Layout.cs:24:        if (Child(role) == null && (!await PrepareEditor(bench, role) || !_session.OpenTool(role, expected: bench).Ok)) return false;
src/Kl.App/CompanionWindow.Layout.cs:25:        return await _session.ContactEditor(role, "hello") == "completed";
src/Kl.App/CompanionWindow.Layout.cs:33:        if (screens.Length > 1 && Child(Game) is { } game && WorkspaceWindows.Read(game) is { } frame)
src/Kl.App/CompanionWindow.Layout.cs:41:    private WindowPlan Plan(string role, LayoutMode mode, WorkArea[] screens)
src/Kl.App/CompanionWindow.Layout.cs:44:        if (mode == LayoutMode.Horizontal) return WindowPlan.Arrange(role, screen);
src/Kl.App/CompanionWindow.Layout.cs:51:            return role == Write ? WindowPlan.Arrange(role, screens[1], screen)
src/Kl.App/CompanionWindow.Layout.cs:52:                : WindowPlan.Arrange(role, screen, screens[1]);
src/Kl.App/CompanionWindow.Layout.cs:54:        var plan = WindowPlan.Stacked(role, screen);
src/Kl.App/CompanionWindow.Layout.cs:73:            if (WorkspaceWindows.Read(game) == null) { Note("게임을 일반 창으로 전환한 뒤 배치하세요."); return; }
src/Kl.App/CompanionWindow.Layout.cs:81:            if (Child(role) is not { } editor || WorkspaceWindows.Read(editor) == null ||
src/Kl.App/CompanionWindow.Layout.cs:82:                WorkspaceWindows.Read(game) == null)
src/Kl.App/CompanionWindow.Layout.cs:107:                if (Child(role) is not { } child || WorkspaceWindows.Read(child) is not { } frame) continue;
src/Kl.App/CompanionWindow.Layout.cs:131:            if (Child(role) is not { } child || WorkspaceWindows.Read(child) == null) continue;
src/Kl.App/CompanionWindow.Layout.cs:132:            if (!WorkspaceWindows.Move(child, target)) continue;
src/Kl.App/CompanionWindow.Layout.cs:139:            WorkspaceWindows.Reached(WorkspaceWindows.Read(child), p.Value) ? " 배치됨" : " 직접 확인"))));
src/Kl.App/CompanionWindow.Presets.cs:6:using static Kl.Core.WindowPlan;
src/Kl.App/CompanionWindow.Presets.cs:10:internal sealed partial class CompanionWindow
src/Kl.App/CompanionWindow.Presets.cs:29:            if (book.Startup.TryGetValue(LayoutBook.Project(_folder!), out var name) &&
src/Kl.App/CompanionWindow.Presets.cs:34:    private void ReadBook(Action<LayoutBook> run)
src/Kl.App/CompanionWindow.Presets.cs:36:        try { run(LayoutBook.Load(LayoutFile)); }
src/Kl.App/CompanionWindow.Presets.cs:83:            if (Child(role) is { } child && WorkspaceWindows.Read(child) is { } frame)
src/Kl.App/CompanionWindow.Presets.cs:123:                else await _session.ContactEditor(preset.Focus,"focus");
src/Kl.App/CompanionWindow.Projects.cs:10:internal sealed partial class CompanionWindow
src/Kl.App/CompanionWindow.Scene.cs:10:internal sealed partial class CompanionWindow
src/Kl.App/CompanionWindow.Settings.cs:8:using static Kl.Core.WindowPlan;
src/Kl.App/CompanionWindow.Settings.cs:12:internal sealed partial class CompanionWindow
src/Kl.App/CompanionWindow.Settings.cs:80:        var project = _folder == null ? null : LayoutBook.Project(_folder);
src/Kl.App/CompanionWindow.Settings.cs:81:        var book = new LayoutBook();
src/Kl.App/CompanionWindow.cs:12:internal sealed partial class CompanionWindow : Window
src/Kl.App/CompanionWindow.cs:55:    internal CompanionWindow(LauncherSession session, bool manage = false, bool refreshManager = false, MainWindow? launcher = null)
src/Kl.App/CompanionWindow.cs:62:        session.SaveStatus += ShowSave;
src/Kl.App/CompanionWindow.cs:67:            if (_session.Saving || _session.OwnedEditor(ToolsFile.WriterRole) != null)
src/Kl.App/CompanionWindow.cs:71:                Note(_session.Saving ? "저장 중입니다. 저장이 끝난 뒤 다시 종료하세요."
src/Kl.App/CompanionWindow.cs:80:        Closed += (_, _) => { session.ConfirmBackup = null; session.SaveStatus -= ShowSave; session.StopWorkspaceSave(); };
src/Kl.App/CompanionWindow.cs:147:            if (!_locating && _state == GameState.Running && await _session.FollowPlayerLine() is { } message && IsVisible)
src/Kl.App/CompanionWindow.cs:255:        var state = project == null ? GameState.Closed : _session.InspectGame(project.Folder);
src/Kl.App/CompanionWindow.cs:257:        var story = project == null ? null : _session.WorkspaceStory(project.Folder);
src/Kl.App/CompanionWindow.cs:302:                await _session.ContactEditor(ToolsFile.WriterRole, "locate", reading) : "offline";
src/Kl.App/CompanionWindow.cs:342:        bool existing = _session.OwnedEditor(role) != null;
src/Kl.App/CompanionWindow.cs:346:            var result = _session.OpenTool(role, expected: bench);
src/Kl.App/CompanionWindow.cs:350:        var reply = await _session.ContactEditor(role, existing ? "focus" : "hello");
src/Kl.App/CompanionWindow.cs:394:        if (_folder != null && _session.InspectGame(_folder) == GameState.Running)
src/Kl.App/ContentRegistration.cs:196:        if (copy && (_target == null || _session.Project()?.Project?.Folder != _target.Folder || _session.Saving))
src/Kl.App/MainWindow.Distribution.cs:52:        if (_session.Saving) { SetStatus("저장·합성이 끝난 뒤 다시 검사하세요."); return; }
src/Kl.App/MainWindow.Distribution.cs:72:            OpenTool(current, assets, null);
src/Kl.App/MainWindow.Distribution.cs:239:        if (_session.Saving) { _status.Text = "저장·합성 후 다시 검사하세요."; _review = null; Confirm.IsChecked = false; Update(); return; }
src/Kl.App/MainWindow.External.cs:151:    private async void StartExternal(ProjectView project)
src/Kl.App/MainWindow.External.cs:227:            if (current.Editors || current.Saving || current.Modal || current.Game == "Unknown")
src/Kl.App/MainWindow.Library.cs:319:        if (_session?.Project()?.Project?.Folder == folder && _screen == Screen.Library && !_session.Saving) return true;
src/Kl.App/MainWindow.Modules.cs:37:            OpenTool(bench, item, button);
src/Kl.App/MainWindow.NewStory.cs:51:            else OpenTool(bench, installed, null, file);
src/Kl.App/MainWindow.Production.cs:45:                Go(Screen.Workbench); OpenTool(current, tool, null); break;
src/Kl.App/MainWindow.ProjectMenu.cs:224:        var save = Look.Paint(new Button { Content = _session.Workspace && _session.WorkspaceInUse(project.Folder) ? "사본 저장" : "저장하고 열기" }, ButtonKind.Primary);
src/Kl.App/MainWindow.ProjectMenu.cs:233:            if (_session.Saving || _session.Project()?.Project?.Folder != project.Folder)
src/Kl.App/MainWindow.ProjectMenu.cs:254:                _session.Workspace && _session.WorkspaceInUse(project.Folder))
src/Kl.App/MainWindow.Projects.cs:501:            if (_managementFolder != null && _session!.WorkspaceInUse(_managementFolder))
src/Kl.App/MainWindow.Projects.cs:502:                Detail("전환", _session.ActiveEditors || _session.Saving ? "저장 후 편집기를 먼저 닫으세요." :
src/Kl.App/MainWindow.Projects.cs:689:        if (_session.ActiveEditors || _session.Saving)
src/Kl.App/MainWindow.Projects.cs:700:            if (!Current() || _session.Saving || _session.ActiveEditors) return;
src/Kl.App/MainWindow.Projects.cs:805:            s.RecentProjects.FirstOrDefault() == folder && s.WorkspaceInUse(folder))
src/Kl.App/MainWindow.Templates.cs:86:            var state = session.InspectGame(folder);
src/Kl.App/MainWindow.Templates.cs:464:        if (_session.WorkspaceFolder != null || _session.Project()?.Project is { } current && _session.WorkspaceInUse(current.Folder))
src/Kl.App/MainWindow.Workbench.cs:335:            actions.Children.Add(_toolRow.Track(tool.Label, button, () => OpenTool(bench, tool, button)));
src/Kl.App/MainWindow.Workbench.cs:390:            grid.Children.Add(_toolRow.Track(tool.Label, button, () => OpenTool(bench, tool, button)));
src/Kl.App/MainWindow.Workbench.cs:528:    private void OpenTool(WorkbenchView bench, WorkbenchTool tool, Button? anchor, string? file = null)
src/Kl.App/MainWindow.Workbench.cs:552:                MenuItem item = _choices.AddMenuItem(menu, Path.GetFileName(choice), () => OpenTool(bench, tool, null, choice));
src/Kl.App/MainWindow.Workbench.cs:573:        RunResult result = _session!.OpenTool(tool.Role, file, bench);
src/Kl.App/MainWindow.Workspace.cs:9:    private CompanionWindow? _workspace;
src/Kl.App/MainWindow.Workspace.cs:11:    internal CompanionWindow? WorkspaceWindow => _workspace;
src/Kl.App/MainWindow.Workspace.cs:35:        if (!_session.TryAttachWorkspace(project.Folder))
src/Kl.App/MainWindow.Workspace.cs:43:            StartExternal(project);
src/Kl.App/MainWindow.Workspace.cs:46:        var bar = new CompanionWindow(_session, launcher: this);
src/Kl.App/MainWindow.Workspace.cs:62:        if (_session.InspectGame(project.Folder) is GameState.Starting or GameState.Running)
src/Kl.App/MainWindow.Workspace.cs:71:        if (_session.WorkspaceInUse(current) || _workspace.OwnedWindows.Any(w => w.IsVisible))
src/Kl.App/WorkspaceStart.cs:32:            return new CompanionWindow(session, refreshManager: true);
src/Kl.App/WorkspaceStart.cs:66:                    if (window is CompanionWindow bar) bar.ReturnToGame();
src/Kl.App/WorkspaceWindows.cs:6:internal static class WorkspaceWindows
src/Kl.Core/Companion.cs:10:    public GameState InspectGame(string folder)
src/Kl.Core/Companion.cs:27:        switch (InspectGame(root))
src/Kl.Core/LauncherSession.DialogueLive.cs:12:        var game = InspectGame(root);
src/Kl.Core/LauncherSession.Distribution.cs:49:        StorySync.CheckCurrent(project, story);
src/Kl.Core/LauncherSession.ProjectCopy.cs:97:                StorySync.CheckCurrent(stage, story.Name);
src/Kl.Core/LauncherSession.ProjectCopy.cs:104:            foreach (var story in copy.Stories) StorySync.RenameCopy(stage, story.Name);
src/Kl.Core/LauncherSession.Reading.cs:71:            StorySync.CheckCurrent(project.Folder, request.Story!);
src/Kl.Core/LauncherSession.Starter.cs:52:            StorySync.CheckCurrent(stage, "first");
src/Kl.Core/LauncherSession.Templates.cs:155:            if (WorkspaceInUse(project.Folder)) return "게임과 편집기를 먼저 닫으세요.";
src/Kl.Core/LauncherSession.Templates.cs:166:            if (WorkspaceInUse(project.Folder)) return "게임과 편집기를 먼저 닫으세요.";
src/Kl.Core/LauncherSession.cs:440:            WorkspaceInUse(active))
src/Kl.Core/LauncherSession.cs:493:        if (Remote?.Root == folder || WorkspaceFolder == folder || Workspace && _state.Projects.FirstOrDefault() == folder && WorkspaceInUse(folder)) return;
src/Kl.Core/LauncherSession.cs:559:            try { StorySync.CheckCurrent(project.Folder, story); }
src/Kl.Core/LauncherSession.cs:686:    public RunResult OpenTool(string role, string? file = null, WorkbenchView? expected = null)
src/Kl.Core/LauncherSession.cs:717:                ? Record(Workspace ? LaunchEditor(bench, button, file) : OpenWith(role, file))
src/Kl.Core/LauncherSession.cs:728:            return Record(Workspace ? LaunchEditor(bench, button, path) : OpenWith(role, path));
src/Kl.Core/LayoutBook.cs:30:            WindowPlan.Game => (Width: 320, Height: 180),
src/Kl.Core/LayoutBook.cs:31:            _ => WindowPlan.Minimum(role)
src/Kl.Core/LayoutBook.cs:42:public sealed class LayoutBook
src/Kl.Core/LayoutBook.cs:59:    public static LayoutBook Load(string file)
src/Kl.Core/LayoutBook.cs:63:        var b = JsonSerializer.Deserialize<LayoutBook>(File.ReadAllText(file));
src/Kl.Core/LayoutBook.cs:66:            p.Windows.Any(w => w.Value == null || w.Key is not (WindowPlan.Game or WindowPlan.Stage or
src/Kl.Core/LayoutBook.cs:67:            WindowPlan.Write or ToolsFile.AssetsRole)))) throw new InvalidDataException();
src/Kl.Core/ProjectPlayback.cs:120:            StorySync.CheckCurrent(folder, story);
src/Kl.Core/ProjectPlayback.cs:154:            StorySync.CheckCurrent(folder, story);
src/Kl.Core/SceneInspection.cs:73:        if (OwnedEditor(role) == null)
src/Kl.Core/SceneInspection.cs:77:            var result = LaunchEditor(bench, tool, tool.Path, reading);
src/Kl.Core/SceneInspection.cs:80:        string reply = await ContactEditor(role, "locate", reading);
src/Kl.Core/SceneInspection.cs:87:            OwnedEditor(role)?.ShowWindow();
src/Kl.Core/TemplateStore.cs:203:                StorySync.CheckCurrent(root, m.Story);
src/Kl.Core/ToolRunner.cs:114:        if (editor != null) info.Environment[Ked.Workspace.WorkspaceWire.Variable] = editor;
src/Kl.Core/ToolRunner.cs:115:        else info.Environment.Remove(Ked.Workspace.WorkspaceWire.Variable);
src/Kl.Core/WindowPlan.cs:13:public sealed record WindowPlan(Dictionary<string, Frame> Windows, string Focus, bool SwitchOnly)
src/Kl.Core/WindowPlan.cs:45:    public static WindowPlan Stacked(string focus, WorkArea screen)
src/Kl.Core/WindowPlan.cs:64:    public static WindowPlan Arrange(string focus, WorkArea primary, WorkArea? second = null)
src/Kl.Core/WindowPlan.cs:69:        var result = new WindowPlan(windows, focus, false);
src/Kl.Core/WorkspaceSave.cs:9:    public event Action<string>? SaveStatus;
src/Kl.Core/WorkspaceSave.cs:14:    public void StopWorkspaceSave()
src/Kl.Core/WorkspaceSave.cs:25:        var port = new WorkspaceWire(key + "-save","save",editor.Path);
src/Kl.Core/WorkspaceSave.cs:34:                    OwnedEditor(ToolsFile.WriterRole) != editor.Process)
src/Kl.Core/WorkspaceSave.cs:41:                    SaveStatus?.Invoke("저장 결과를 확인하세요. 원본을 확인하기 전에는 다시 저장하지 마세요.");
src/Kl.Core/WorkspaceSave.cs:61:        var stager = OwnedEditor(ToolsFile.StagerRole);
src/Kl.Core/WorkspaceSave.cs:71:            SaveStatus?.Invoke("대사 내보내기 · 사본에서 합성 중");
src/Kl.Core/WorkspaceSave.cs:94:                OwnedEditor(ToolsFile.WriterRole) == editor.Process)
src/Kl.Core/WorkspaceSave.cs:97:            SaveStatus?.Invoke(result.Message.Split('\n')[0]);
src/Kl.Core/WorkspaceSave.cs:105:            SaveStatus?.Invoke(conflict ? "외부 변경 · 원본과 입력을 비교하세요." :
src/Kl.Core/WorkspaceSave.cs:114:                if (answer?.Result != "completed") SaveStatus?.Invoke("연출 도구의 연결과 저장 결과를 다시 확인하세요.");
src/Kl.Core/WorkspaceSave.cs:119:        if (OwnedEditor(ToolsFile.WriterRole) != editor.Process || OwnedGame(editor.Folder) == null ||
src/Kl.Core/WorkspaceSave.cs:122:            SaveStatus?.Invoke("저장·합성 완료 · 미리보기 요청 실패 · 게임 연결을 확인하세요.");
src/Kl.Core/WorkspaceSave.cs:125:        SaveStatus?.Invoke("저장·합성 완료 · 게임 응답 대기");
src/Kl.Core/WorkspaceSave.cs:134:                SaveStatus?.Invoke($"게임 표시 확인 · {line} · {clock.ElapsedMilliseconds} ms");
src/Kl.Core/WorkspaceSave.cs:138:        SaveStatus?.Invoke("저장·합성 완료 · 게임 표시 미확인");
src/Kl.Core/WorkspaceTools.cs:12:    public bool TryAttachWorkspace(string folder)
src/Kl.Core/WorkspaceTools.cs:20:    private sealed record EditorWindow(string Folder, string? Story, string Path, IStartedProcess Process, WorkspaceWire Wire)
src/Kl.Core/WorkspaceTools.cs:28:    public IStartedProcess? OwnedEditor(string role)
src/Kl.Core/WorkspaceTools.cs:41:    private RunResult LaunchEditor(WorkbenchView bench, WorkbenchTool button, string path, PlayerReading? location = null)
src/Kl.Core/WorkspaceTools.cs:45:        if (OwnedEditor(role) is { } process && _editors[role].Path == path)
src/Kl.Core/WorkspaceTools.cs:72:        string session = WorkspaceWire.NewId();
src/Kl.Core/WorkspaceTools.cs:77:        _editors[role] = new(bench.Project.Folder, bench.Current?.Name, path, result.Process, new WorkspaceWire(session, role, path));
src/Kl.Core/WorkspaceTools.cs:91:        var port = new WorkspaceWire(session + "-play", "stagePreview", editor.Path);
src/Kl.Core/WorkspaceTools.cs:103:                        OwnedEditor(ToolsFile.StagerRole) != editor.Process)
src/Kl.Core/WorkspaceTools.cs:109:                    if (InspectGame(editor.Folder) is GameState.Unknown or GameState.Starting)
src/Kl.Core/WorkspaceTools.cs:116:                    if (!play.Ok) SaveStatus?.Invoke(play.Message);
src/Kl.Core/WorkspaceTools.cs:128:    public bool WorkspaceInUse(string folder) => Remote?.Root == folder || Saving || ActiveEditors || GameRunning(folder);
src/Kl.Core/WorkspaceTools.cs:132:    public async Task<string> ContactEditor(string role, string command, PlayerReading? reading = null)
src/Kl.Core/WorkspaceTools.cs:134:        if (OwnedEditor(role) is not { } process) return "closed";
src/Kl.Core/WorkspaceTools.cs:137:        if (hello == null && command == "hello" && OwnedEditor(role) == process)
src/Kl.Core/WorkspaceTools.cs:139:        if (OwnedEditor(role) != process) return "closed";
src/Kl.Core/WorkspaceTools.cs:152:        return OwnedEditor(role) == process ? answer?.Result ?? "timeout" : "closed";
src/Kl.Core/WorkspaceTools.cs:158:    public string? WorkspaceStory(string folder) => _state.SelectedStory(folder);
src/Kl.Core/WorkspaceTools.cs:173:    public async Task<string?> FollowPlayerLine()
src/Kl.Core/WorkspaceTools.cs:184:            if (OwnedEditor(role) == null) continue;
src/Kl.Core/WorkspaceTools.cs:202:                if (OwnedEditor(role) != editor.Process) return null;
src/Kl.Core/WorkspaceTools.cs:206:                if (OwnedEditor(role) != editor.Process) return null;
src/Kl.Core/WorkspaceWire.cs:14:internal sealed class WorkspaceWire(string session, string role, string target)
tests/Kl.App.Tests/CatalogTests.cs:84:            var bar = new CompanionWindow(session);
tests/Kl.App.Tests/CompanionProjectTests.cs:13:    private static void ClickBar(CompanionWindow bar, string title)
tests/Kl.App.Tests/CompanionProjectTests.cs:20:    private static void CheckTemplate(CompanionWindow bar, string name, Avalonia.Media.IBrush color, string? command = null, string managerLabel = "게임 구성")
tests/Kl.App.Tests/CompanionProjectTests.cs:43:            var bar = new CompanionWindow(bench.Open());
tests/Kl.App.Tests/CompanionProjectTests.cs:83:            var bar = new CompanionWindow(session);
tests/Kl.App.Tests/CompanionProjectTests.cs:123:            var bar = new CompanionWindow(session);
tests/Kl.App.Tests/CompanionTests.cs:17:            var bar = new CompanionWindow(bench.Open());
tests/Kl.App.Tests/CompanionTests.cs:31:        Assert.Equal(new Avalonia.PixelPoint(-480, 40), CompanionWindow.Fit(work, new(480, 80), new(300, -50), false));
tests/Kl.App.Tests/CompanionTests.cs:32:        Assert.Equal(new Avalonia.PixelPoint(-960, 56), CompanionWindow.Fit(work, new(480, 80), default, true));
tests/Kl.App.Tests/CompanionTests.cs:45:            var bar = new CompanionWindow(session);
tests/Kl.App.Tests/CompanionTests.cs:77:            var bar = new CompanionWindow(session);
tests/Kl.App.Tests/CompanionTests.cs:82:                Assert.True(session.OpenTool(Kl.Core.ToolsFile.WriterRole).Ok);
tests/Kl.App.Tests/CompanionTests.cs:85:                Assert.NotNull(session.OwnedEditor(Kl.Core.ToolsFile.WriterRole));
tests/Kl.App.Tests/EditorConflictTests.cs:26:            var bar = new CompanionWindow(session);
tests/Kl.App.Tests/ManagerTests.cs:113:            var bar = new CompanionWindow(bench.Open(), manage: true, refreshManager: true);
tests/Kl.App.Tests/ManagerTests.cs:146:            var bar = new CompanionWindow(session, manage: true);
tests/Kl.App.Tests/ManagerTests.cs:211:            var bar = new CompanionWindow(session);
tests/Kl.App.Tests/ProjectWindowTests.cs:337:                HeadlessUi.Pump(dialog.Saving);
tests/Kl.App.Tests/ProjectWindowTests.cs:351:                HeadlessUi.Pump(again.Saving);
tests/Kl.App.Tests/RemoteWorkbenchTests.cs:71:                Assert.Null(window.WorkspaceWindow);
tests/Kl.App.Tests/TemplateStartupTests.cs:26:            var bar = new CompanionWindow(bench.Open(new(0, 9, 1)), manage);
tests/Kl.App.Tests/TemplateStartupTests.cs:69:                    Assert.Null(manager.WorkspaceWindow);
tests/Kl.App.Tests/TemplateStartupTests.cs:75:                    var bar = Assert.IsType<CompanionWindow>(start);
tests/Kl.App.Tests/TemplateStartupTests.cs:91:            var again = new CompanionWindow(bench.Open(new(0, 9, 1)));
tests/Kl.App.Tests/TemplateStartupTests.cs:101:        static bool TemplateReady(CompanionWindow bar) =>
tests/Kl.App.Tests/TemplateStartupTests.cs:115:            var bar = new CompanionWindow(session);
tests/Kl.App.Tests/TemplateStartupTests.cs:157:            var bar = new CompanionWindow(session);
tests/Kl.App.Tests/TemplateStartupTests.cs:217:            var bar = new CompanionWindow(bench.Open(new(0, 9, 1)));
tests/Kl.App.Tests/TemplateWindowTests.cs:26:            var bar = new CompanionWindow(session);
tests/Kl.App.Tests/TemplateWindowTests.cs:116:            var bar = new CompanionWindow(session, manage: true);
tests/Kl.App.Tests/TemplateWindowTests.cs:158:            var bar = new CompanionWindow(session, manage: true);
tests/Kl.App.Tests/TemplateWindowTests.cs:217:            var bar = new CompanionWindow(session, manage: true);
tests/Kl.App.Tests/TemplateWindowTests.cs:269:                Assert.Equal(GameState.Closed, session.InspectGame(project.Folder));
tests/Kl.App.Tests/ToolbarGripTests.cs:17:            var bar = new CompanionWindow(bench.Open());
tests/Kl.App.Tests/ToolbarKeyTests.cs:19:        Assert.Equal(custom, CompanionWindow.ReadKeys(file));
tests/Kl.App.Tests/ToolbarKeyTests.cs:20:        CompanionWindow.WriteKeys(file, custom);
tests/Kl.App.Tests/ToolbarKeyTests.cs:21:        Assert.Equal(custom, CompanionWindow.ReadKeys(file));
tests/Kl.App.Tests/ToolbarKeyTests.cs:22:        Assert.Throws<ArgumentException>(() => CompanionWindow.WriteKeys(file, [1,1,2,3,4,5,6]));
tests/Kl.App.Tests/ToolbarKeyTests.cs:23:        Assert.Equal(custom, CompanionWindow.ReadKeys(file));
tests/Kl.App.Tests/ToolbarKeyTests.cs:24:        Assert.False(CompanionWindow.ValidKeys([0,1,2,3,4,5,10]));
tests/Kl.App.Tests/ToolbarKeyTests.cs:26:        Assert.Equal(Enumerable.Range(1, 7), CompanionWindow.ReadKeys(file));
tests/Kl.App.Tests/ToolbarKeyTests.cs:39:            var bar = new CompanionWindow(session);
tests/Kl.App.Tests/ToolbarSettingsTests.cs:21:            var bar = new CompanionWindow(bench.Open());
tests/Kl.App.Tests/ToolbarSettingsTests.cs:81:            var bar = new CompanionWindow(session);
tests/Kl.App.Tests/WorkspaceStartTests.cs:32:                var bar = Assert.IsType<CompanionWindow>(window.WorkspaceWindow);
tests/Kl.App.Tests/WorkspaceStartTests.cs:40:                Assert.Same(bar, window.WorkspaceWindow);
tests/Kl.App.Tests/WorkspaceStartTests.cs:46:                Assert.Null(window.WorkspaceWindow);
tests/Kl.App.Tests/WorkspaceStartTests.cs:50:            finally { window.WorkspaceWindow?.Close(); window.Close(); }
tests/Kl.App.Tests/WorkspaceStartTests.cs:78:                var bar = Assert.IsType<CompanionWindow>(w.WorkspaceWindow);
tests/Kl.App.Tests/WorkspaceStartTests.cs:94:                Assert.Same(bar, w.WorkspaceWindow);
tests/Kl.App.Tests/WorkspaceStartTests.cs:100:                Assert.NotSame(bar, w.WorkspaceWindow);
tests/Kl.App.Tests/WorkspaceStartTests.cs:103:            finally { w.WorkspaceWindow?.Close(); w.Close(); }
tests/Kl.App.Tests/WorkspaceStartTests.cs:121:                Assert.Null(window.WorkspaceWindow);
tests/Kl.Core.Tests/CompanionLayoutTests.cs:1:using static Kl.Core.WindowPlan;
tests/Kl.Core.Tests/CompanionTests.cs:48:        Assert.False(session.OpenTool(ToolsFile.StagerRole).Ok);
tests/Kl.Core.Tests/CompanionTests.cs:53:            Assert.True(session.OpenTool(tool.Role, expected: work).Ok);
tests/Kl.Core.Tests/CompanionTests.cs:54:            Assert.NotNull(session.OwnedEditor(tool.Role));
tests/Kl.Core.Tests/CompanionTests.cs:55:            Assert.False(session.OpenTool(tool.Role, expected: work).Ok);
tests/Kl.Core.Tests/CompanionTests.cs:64:        Assert.NotNull(session.OwnedEditor(ToolsFile.AssetsRole));
tests/Kl.Core.Tests/CompanionTests.cs:65:        Assert.False(session.OpenTool(ToolsFile.AssetsRole).Ok);
tests/Kl.Core.Tests/CompanionTests.cs:69:        Assert.Null(session.OwnedEditor(ToolsFile.AssetsRole));
tests/Kl.Core.Tests/LayoutBookTests.cs:3:public class LayoutBookTests
tests/Kl.Core.Tests/LayoutBookTests.cs:12:        var rescued = stored.Resolve(WindowPlan.Stage,[a]);
tests/Kl.Core.Tests/LayoutBookTests.cs:15:        Assert.Equal(original,stored.Resolve(WindowPlan.Stage,[a,b]));
tests/Kl.Core.Tests/LayoutBookTests.cs:24:            var b = new LayoutBook();
tests/Kl.Core.Tests/LayoutBookTests.cs:25:            var key = LayoutBook.Project("private-project");
tests/Kl.Core.Tests/LayoutBookTests.cs:27:            b.Presets["내 배치"] = new(new(){[WindowPlan.Game]=frame},WindowPlan.Game,"Off",false,true,frame);
tests/Kl.Core.Tests/LayoutBookTests.cs:31:            b = LayoutBook.Load(path);
tests/Kl.Core.Tests/LayoutBookTests.cs:35:            b = LayoutBook.Load(path);
tests/Kl.Core.Tests/LayoutBookTests.cs:37:            Assert.False(b.Startup.ContainsKey(LayoutBook.Project("copy")));
tests/Kl.Core.Tests/ProjectSessionTests.cs:258:        Assert.True(session.OpenTool(ToolsFile.StagerRole).Ok);
tests/Kl.Core.Tests/ProjectSessionTests.cs:262:        Assert.False(session.OpenTool(ToolsFile.WriterRole).Ok);
tests/Kl.Core.Tests/ProjectSessionTests.cs:273:        Assert.False(session.OpenTool(ToolsFile.WriterRole).Ok);
tests/Kl.Core.Tests/ProjectSessionTests.cs:274:        Assert.False(session.OpenTool(ToolsFile.StagerRole).Ok);
tests/Kl.Core.Tests/ProjectSessionTests.cs:334:        Assert.False(session.OpenTool(ToolsFile.WriterRole).Ok);
tests/Kl.Core.Tests/ProjectSessionTests.cs:335:        Assert.False(session.OpenTool(ToolsFile.WriterRole, Path.Combine(project, "other.vnproject.json"), menu).Ok);
tests/Kl.Core.Tests/ProjectSessionTests.cs:337:        Assert.False(session.OpenTool(ToolsFile.WriterRole, more, menu).Ok);
tests/Kl.Core.Tests/ProjectSessionTests.cs:339:        Assert.False(session.OpenTool(ToolsFile.WriterRole, expected: initial).Ok);
tests/Kl.Core.Tests/ProjectSessionTests.cs:342:        Assert.False(session.OpenTool(ToolsFile.StagerRole).Ok);
tests/Kl.Core.Tests/ProjectSessionTests.cs:345:        Assert.True(session.OpenTool(ToolsFile.StagerRole).Ok);
tests/Kl.Core.Tests/StorySyncTests.cs:31:        Assert.Throws<InvalidDataException>(() => StorySync.CheckCurrent(root, Tale));
tests/Kl.Core.Tests/StorySyncTests.cs:33:        StorySync.CheckCurrent(root, Tale);
tests/Kl.Core.Tests/StorySyncTests.cs:68:        StorySync.CheckCurrent(root, Tale);
tests/Kl.Core.Tests/StorySyncTests.cs:184:        Assert.Throws<InvalidDataException>(() => StorySync.CheckCurrent(root, Tale));
tests/Kl.Core.Tests/StorySyncTests.cs:187:        StorySync.CheckCurrent(root, Tale);
tests/Kl.Core.Tests/StorySyncTests.cs:189:        Assert.Throws<InvalidDataException>(() => StorySync.CheckCurrent(root, Tale));
tests/Kl.Core.Tests/TemplateIntegrationTests.cs:522:        var wire = new Ked.Workspace.WorkspaceWire(starter.EditorSession!, ToolsFile.StagerRole, starter.Arguments.Last()[0]);
tests/Kl.Core.Tests/TemplateIntegrationTests.cs:533:            Assert.Null(await session.FollowPlayerLine());
tests/Kl.Core.Tests/TemplateIntegrationTests.cs:536:            Assert.Null(await session.FollowPlayerLine());
tests/Kl.Core.Tests/TemplateIntegrationTests.cs:537:            Assert.Null(await session.FollowPlayerLine());
tests/Kl.Core.Tests/TemplateIntegrationTests.cs:542:            Assert.Null(await session.FollowPlayerLine());
tests/Kl.Core.Tests/TemplateIntegrationTests.cs:556:        var stage = new Ked.Workspace.WorkspaceWire(starter.EditorSession! + "-play", "stagePreview", starter.Arguments.Last()[0]);
tests/Kl.Core.Tests/TemplateIntegrationTests.cs:566:        session.StopWorkspaceSave();
tests/Kl.Core.Tests/TemplateIntegrationTests.cs:568:        Assert.Equal(GameState.Unknown, session.InspectGame(root));
tests/Kl.Core.Tests/WorkspaceWireTests.cs:5:public sealed class WorkspaceWireTests
tests/Kl.Core.Tests/WorkspaceWireTests.cs:10:        var session = WorkspaceWire.NewId();
tests/Kl.Core.Tests/WorkspaceWireTests.cs:11:        var wire = new WorkspaceWire(session, "writer", ".");
```
