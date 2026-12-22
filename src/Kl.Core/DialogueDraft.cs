namespace Kl.Core;

public sealed record DialogueRange(int Default, int Min, int Max, string? Apply = null)
{
    public bool Allows(int value) => value >= Min && value <= Max;
}

public sealed record DialogueSpec(string Format, DialogueRange Bottom, DialogueRange Size, bool Ultrawide,
    string? Background = null, string? Portrait = null, string? Speaker = null, string? Sample = null,
    DialogueRange? DateTop = null, DialogueRange? InitialRapport = null);
public sealed record DialogueDesign(DialogueSpec Spec, DialoguePicture Frame, DialoguePicture Plate,
    byte[]? Background, byte[]? Portrait);

public sealed record DialogueValues(DialoguePicture? Image = null, int? Bottom = null, int? Size = null, int? DateTop = null, int? InitialRapport = null)
{
    // 손상된 참조는 편집기에서만 자리 표시로 유지한다. 명시적 복원 또는 새 그림 선택으로 해소한다.
    public string? BrokenImage { get; init; }
    public DialogueValues Inherit(DialogueDesign design) => new(Image?.Hash == design.Frame.Hash ? null : Image,
        Bottom == design.Spec.Bottom.Default ? null : Bottom, Size == design.Spec.Size.Default ? null : Size,
        DateTop == design.Spec.DateTop?.Default ? null : DateTop,
        InitialRapport == design.Spec.InitialRapport?.Default ? null : InitialRapport)
        { BrokenImage = Image == null ? BrokenImage : null };

    internal bool Same(DialogueValues other) => BrokenImage == other.BrokenImage && Image?.Hash == other.Image?.Hash && Bottom == other.Bottom && Size == other.Size &&
        DateTop == other.DateTop && InitialRapport == other.InitialRapport;
}

// 직접 입력과 드래그의 중간값은 확정 시점까지 이력에 넣지 않는다.
public sealed class DialogueDraft(DialogueDesign design, DialogueValues saved)
{
    private readonly List<DialogueValues> _undo = [], _redo = [];
    public DialogueDesign Design => design;
    public DialogueValues Saved { get; private set; } = saved.Inherit(design);
    public DialogueValues Current { get; private set; } = saved.Inherit(design);
    public bool Dirty => !Current.Same(Saved);
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    internal void MarkSaved() => Saved = Current;
    public void Change(DialogueValues value)
    {
        if (value.Bottom is int b && !design.Spec.Bottom.Allows(b) ||
            value.Size is int s && !design.Spec.Size.Allows(s) ||
            value.DateTop is int d && design.Spec.DateTop?.Allows(d) != true ||
            value.InitialRapport is int r && design.Spec.InitialRapport?.Allows(r) != true) throw new ArgumentOutOfRangeException(nameof(value));
        var next = value.Inherit(design);
        if (Current.Same(next)) return;
        if (_undo.Count == 64) _undo.RemoveAt(0);
        _undo.Add(Current);
        Current = next;
        _redo.Clear();
    }

    private void Move(List<DialogueValues> from, List<DialogueValues> to)
    {
        if (from.Count == 0) return;
        to.Add(Current);
        Current = from[^1];
        from.RemoveAt(from.Count - 1);
    }
    public void Undo() => Move(_undo, _redo);
    public void Redo() => Move(_redo, _undo);
}
