namespace Ked.Studio.Contract;

// 데이터 계약에는 화면 프레임워크나 개별 도구 형식을 넣지 않는다.
public enum Tool { Assets, Director, Tools }
public sealed record Project(string Root, string? Story)
{
    public string StoryFolder => Story is { Length: > 0 } id && id is not "." and not ".." &&
        id.IndexOfAny(['/', '\\', ':']) < 0 && Path.GetFileName(id) == id
        ? Path.Combine(Root, "stories", id)
        : throw new InvalidDataException("작업대에서 이야기를 선택하세요.");
}
public sealed record Target(string? Line = null, string? Resource = null);
public sealed record Change(Project Project, Tool Tool, Target Target, string Kind, long Revision, bool Saved);
public sealed record ViewState(bool Pending = false, bool Preview = false);
public enum CloseChoice { Save, Discard, Cancel }

// 호스트와 도구만 T를 실제 화면 형식으로 정한다.
public interface IModule<T>
{
    Tool Tool { get; }
    IView<T> Open(Project project, Action<Change> notify);
}

public interface IView<out T> : IDisposable
{
    T Body { get; }
    bool ReadOnly { get; }
    bool Activate(Target? target);
    ViewState Deactivate();
    bool TryClose(CloseChoice choice, CancellationToken cancellation);
}
