namespace Kl.Core;

public readonly record struct Frame(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
}
public sealed record WorkArea(Frame Area, double Scale)
{
    public int Px(double value) => (int)Math.Ceiling(value * Scale);
    public bool Fits(int width, int height) => Area.Width >= Px(width) && Area.Height >= Px(height);
}
public sealed record WindowPlan(Dictionary<string, Frame> Windows, string Focus, bool SwitchOnly)
{
    public const string Game = ToolsFile.PlayerRole;
    public const string Write = ToolsFile.WriterRole;
    public const string Stage = ToolsFile.StagerRole;
    public static (int Width, int Height) Minimum(string role) => role switch
    {
        Write => (1000, 640), Stage => (420, 560), ToolsFile.AssetsRole => (280, 420), Game => (800, 450),
        _ => throw new ArgumentException("알 수 없는 도구입니다.")
    };

    // 저장한 배치와 무관하게 현재 모니터에서 편집 가능한 크기로 복구한다.
    public static Frame ResetFrame(string role, WorkArea screen)
    {
        var (width, height) = role switch
        {
            Game => (1280, 720), Write => (1440, 860), Stage => (1660, 860),
            ToolsFile.AssetsRole => (480, 760), _ => throw new ArgumentException(nameof(role))
        };
        var a = screen.Area;
        var min = Minimum(role);
        int w = Math.Min(a.Width, Math.Clamp((int)(a.Width * .92), screen.Px(min.Width), screen.Px(width)));
        int h = Math.Min(a.Height, Math.Clamp((int)(a.Height * .90), screen.Px(min.Height), screen.Px(height)));
        if (role == Game)
        {
            h = Math.Min(h, w * 9 / 16);
            w = h * 16 / 9;
        }
        return new(a.X + (a.Width - w) / 2, a.Y + (a.Height - h) / 2, w, h);
    }

    // 편집기의 실제 최소 크기는 유지한다. 위쪽 게임 창은 남은 공간에 맞춰 줄인다.
    public static WindowPlan Stacked(string focus, WorkArea screen)
    {
        if (focus is not (Write or Stage)) throw new ArgumentException(nameof(focus));
        var (width, height) = Minimum(focus);
        var a = screen.Area;
        int gap = screen.Px(8);
        int available = a.Height - gap;
        int gameHeight = Math.Min(available - screen.Px(height),
            Math.Min((int)(available * 0.48), (int)(a.Width * 9L / 16)));
        if (a.Width < screen.Px(width) || gameHeight < screen.Px(180))
            return new([], focus, true);
        int gameWidth = (int)(gameHeight * 16L / 9);
        return new(new()
        {
            [Game] = new(a.X + (a.Width - gameWidth) / 2, a.Y, gameWidth, gameHeight),
            [focus] = new(a.X, a.Y + gameHeight + gap, a.Width, available - gameHeight)
        }, focus, false);
    }

    public static WindowPlan Arrange(string focus, WorkArea primary, WorkArea? second = null)
    {
        var (width, height) = Minimum(focus);
        Frame a = primary.Area;
        var windows = new Dictionary<string, Frame>();
        var result = new WindowPlan(windows, focus, false);
        if (focus == Game) return result;
        if (focus is not (Stage or Write)) throw new ArgumentException(nameof(focus));
        bool stage = focus == Stage;
        if (second != null && (stage ? primary.Fits(800, 450) && second.Fits(width, height)
            : primary.Fits(width, height) && second.Fits(800, 450)))
        {
            Frame b = second.Area;
            int w = Math.Min(b.Width, second.Px(460));
            windows[Game] = stage ? a : b;
            windows[focus] = stage ? new(b.X < a.X ? b.Right - w : b.X, b.Y, w, b.Height) : a;
            return result;
        }
        int gap = primary.Px(12);
        int remaining = a.Width - gap;
        if (remaining < primary.Px(width) + primary.Px(800) || a.Height < primary.Px(height))
            return result with { SwitchOnly = true };
        int editor = stage ? Math.Min(primary.Px(460), remaining - primary.Px(800))
            : Math.Clamp((int)(remaining * 0.56), primary.Px(width), remaining - primary.Px(800));
        int game = remaining - editor;
        windows[Game] = new(stage ? a.X : a.Right - game, a.Y, game, a.Height);
        windows[focus] = new(stage ? a.Right - editor : a.X, a.Y, editor, a.Height);
        return result;
    }
}
