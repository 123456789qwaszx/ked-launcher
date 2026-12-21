using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Kl.Core;

public sealed record RelativeFrame(int Screen, double X, double Y, double Width, double Height)
{
    public static RelativeFrame Capture(Frame f, WorkArea[] screens)
    {
        int index = Enumerable.Range(0, screens.Length).MaxBy(i =>
        {
            var r = screens[i].Area;
            return Math.Max(0, Math.Min(r.Right,f.Right)-Math.Max(r.X,f.X)) *
                Math.Max(0, Math.Min(r.Bottom,f.Bottom)-Math.Max(r.Y,f.Y));
        });
        var a = screens[index].Area;
        return new(index, (double)(f.X-a.X)/a.Width, (double)(f.Y-a.Y)/a.Height,
            (double)f.Width/a.Width, (double)f.Height/a.Height);
    }

    public Frame Resolve(string role, WorkArea[] screens)
    {
        var work = Screen < 0 || Screen >= screens.Length ? screens[0] : screens[Screen];
        var a = work.Area;
        // 위아래 배치에서 저장한 작은 게임 창을 800×450으로 늘리면 아래 편집기를 가린다.
        var min = role switch
        {
            "bar" => (Width: 1, Height: 1),
            WindowPlan.Game => (Width: 320, Height: 180),
            _ => WindowPlan.Minimum(role)
        };
        int w = Math.Max(work.Px(min.Width), (int)Math.Round(Math.Clamp(Width, 0, 1)*a.Width));
        int h = Math.Max(work.Px(min.Height), (int)Math.Round(Math.Clamp(Height, 0, 1)*a.Height));
        return new(a.X+Math.Clamp((int)Math.Round(X*a.Width),0,Math.Max(0,a.Width-w)),
            a.Y+Math.Clamp((int)Math.Round(Y*a.Height),0,Math.Max(0,a.Height-h)),w,h);
    }
}
public sealed record LayoutPreset(Dictionary<string, RelativeFrame> Windows, string Focus, string Pin,
    bool Vertical, bool AutoFold, RelativeFrame Bar);

public sealed class LayoutBook
{
    public Dictionary<string,LayoutPreset> Presets { get; init; } = [];
    public Dictionary<string,string> Startup { get; init; } = [];
    public static string Project(string folder) => Convert.ToHexString(SHA256.HashData(
        Encoding.UTF8.GetBytes(OperatingSystem.IsWindows() ? folder.ToUpperInvariant() : folder)));

    public void Rename(string original, string? name)
    {
        if (name == original) return;
        if (name != null && Presets.ContainsKey(name)) throw new InvalidOperationException("같은 이름이 있습니다.");
        var layout = Presets[original];
        Presets.Remove(original);
        if (name != null) Presets[name] = layout;
        foreach (var key in Startup.Where(p => p.Value == original).Select(p => p.Key).ToArray())
            if (name == null) Startup.Remove(key); else Startup[key] = name;
    }
    public static LayoutBook Load(string file)
    {
        if (!File.Exists(file)) return new();
        if (new FileInfo(file).Length > 1024*1024) throw new InvalidDataException();
        var b = JsonSerializer.Deserialize<LayoutBook>(File.ReadAllText(file));
        if (b?.Presets == null || b.Startup == null || b.Presets.Values.Any(p =>
            p?.Windows == null || p.Bar == null || p.Focus == null || !p.Windows.ContainsKey(p.Focus) ||
            p.Windows.Any(w => w.Value == null || w.Key is not (WindowPlan.Game or WindowPlan.Stage or
            WindowPlan.Write or ToolsFile.AssetsRole)))) throw new InvalidDataException();
        return b;
    }
    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var temp = file + "." + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(this));
            _ = Load(temp);
            File.Move(temp,file,true);
        }
        finally { File.Delete(temp); }
    }
}
