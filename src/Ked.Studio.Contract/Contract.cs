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
    IView<T> Open(Project project, Action<Change> notify, PlayerPort player);
}

public interface IView<out T> : IDisposable
{
    T Body { get; }
    bool ReadOnly { get; }
    bool Activate(Target? target);
    ViewState Deactivate();
    bool TryClose(CloseChoice choice, CancellationToken cancellation);
}

// 계약 2. 탭은 실행 파일이나 임의 인수 대신 현재 작품에서 수행할 동작만 요청한다.
public sealed record PlayerInfo(string Label, Version? BuiltInVersion, string? Problem);
public abstract record Playback;
public sealed record StartStory : Playback;
public sealed record PreviewLine(string Id) : Playback;
public sealed record Stand(string Character, string? Outfit, string? Expression, string? Background,
    string? Beside, DateTime? PreviousRequest) : Playback;
public sealed record PlaybackReply(bool Ok, string Message);
public sealed record PlayerPort(Func<PlayerInfo> Inspect, Func<Playback, PlaybackReply> Send);

// 계약 3. 원본 교체는 호스트만 한다. 내보내기와 합성에는 임시 작품만 넘긴다.
public sealed record LineEdit(string Id, string Previous, string Text, bool Preview, string? Confirmation = null);
public sealed record SaveReply(bool Saved, string Message, string? Confirmation = null);
public interface IDialogueView
{
    bool Pending { get; }
    void Bind(Func<LineEdit, SaveReply> save);
}
public interface IDialogueExporter
{
    void Export(Project draft, LineEdit edit);
}
public sealed record Composition(string[] Conflicts, string? Comparison, string[] Reviews);
public interface IStagingComposer
{
    Composition Compose(Project draft);
}

// 계약 4. 합성 뒤 화면을 다시 만들 때만 줄 ID를 넘긴다. 탭 복귀는 살아 있는 화면이 맡는다.
public interface ILinePosition
{
    string? CurrentLine { get; }
}

// 사용처에서 열려는 이야기와 줄을 호스트가 검증한다. 성공하면 null, 실패하면 안내 문구를 돌려준다.
public interface IUsageLinks
{
    void BindUsage(Func<string, string?, string?> open);
}
