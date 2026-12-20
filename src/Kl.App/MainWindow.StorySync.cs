#if K05_MODULES
using Avalonia.Controls;
using Ked.Studio.Contract;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private bool PendingDialogue => _tabs.GetValueOrDefault(Tool.Director)?.View is IDialogueView { Pending: true };
    private StorySync? _sync;
    private long _nextSourceCheck;

    private void CheckDialogue()
    {
        if (_sync == null || Environment.TickCount64 < _nextSourceCheck ||
            !_tabs.TryGetValue(Tool.Director, out var tab)) return;
        _nextSourceCheck = Environment.TickCount64 + 1500;
        try
        {
            if (_sync.Changed) tab.Note.Text = "외부 변경 · 입력을 보관하고 원본을 다시 여세요.";
        }
        catch (Exception) { tab.Note.Text = "원본 상태를 확인하지 못했습니다."; }
    }

    private void ReloadDialogue()
    {
        if (PendingDialogue) { SetStatus("입력을 보관하고 입력 취소를 누른 뒤 다시 여세요."); return; }
        _navButtons["스토리"].Focus();
        foreach (var tool in new[] { Tool.Director, Tool.Tools })
            if (_tabs.Remove(tool, out var tab))
            {
                if (_active == tab) { _active = null; _body.Child = null; }
                tab.View.Dispose();
            }
        _sync = null;
        Rebuild();
    }

    private SaveReply SaveDialogue(Project project, IView<Control> view, IDialogueExporter director, LineEdit edit)
    {
        if (_sync == null || _active?.View != view || _opened != project || project.Story == null ||
            _session!.Workbench() is not { } bench || bench.Project.Folder != project.Root ||
            bench.Current?.Name != project.Story) return new(false, "현재 작품과 탭을 다시 확인하세요.");

        SyncResult result;
        try
        {
            IStagingComposer? tools = null;
            Packages.Mount(Tool.Tools, (module, _) => tools = (IStagingComposer)module);
            result = _sync.Save(edit.Id, edit.Text, edit.Confirmation,
                copy => director.Export(project with { Root = copy }, edit),
                copy =>
                {
                    var run = tools!.Compose(project with { Root = copy });
                    return new(run.Conflicts, run.Comparison, run.Reviews);
                });
        }
        catch (Exception ex)
        {
            result = new(false, $"미반영 · {ex.GetBaseException().Message}");
        }
        if (!result.Saved)
        {
            _active.Note.Text = "저장 보류 · 최신 게임에 반영되지 않았습니다.";
            SetStatus(_active.Note.Text);
            return new(false, result.Message, result.Confirmation);
        }
        _active.Note.Text = _active.Title + " · 저장됨";
        if (_tabs.Remove(Tool.Tools, out var old)) old.View.Dispose();
        string message = result.Message;
        if (edit.Preview)
        {
            try
            {
                var play = _session.PreviewLine(project.Root, project.Story, edit.Id);
                message += (play.Ok ? " · " : " · 미리보기 실패 · ") + play.Message;
            }
            catch (Exception) { message += " · 저장 후 Player 연결 실패"; }
        }
        SetStatus(message);
        return new(true, message);
    }
}
#endif
