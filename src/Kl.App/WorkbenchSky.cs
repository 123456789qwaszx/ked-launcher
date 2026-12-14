using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Kl.App;

/// <summary>작업대 표지의 밤 풍경. 오른쪽에 고정하고 왼쪽은 글이 놓이는 바탕색으로 잇는다.</summary>
internal sealed class WorkbenchSky : Control
{
    private static readonly IBrush Night = Look.Brush("#21283D");
    private static readonly IBrush Near = Look.Brush("#171F35");
    private static readonly IBrush Glow = Look.Brush("#0FFFF4DE");
    private static readonly IBrush Reflection = Look.Brush("#60FFD5AC");
    private static readonly IBrush Light = Look.Brush("#FFF1CF");
    private static readonly IBrush Sky = Gradient(false, "#222A55", "#515997", "#C18EA1", "#FFBD96");
    private static readonly IBrush Water = Gradient(false, "#877FA0", "#565E8B", "#343D66");
    private static readonly IBrush Shade = Gradient(true, "#FF21283D", "#F621283D", "#A121283D", "#0021283D");
    private static readonly Geometry Range = Geometry.Parse("M0,109 L158,84 220,95 273,77 306,88 368,59 413,81 441,78 482,94 529,84 576,99 646,74 706,90 784,61 800,67 V130 H0Z");
    private static readonly Geometry Hills = Geometry.Parse("M0,75 L160,50 248,87 280,83 321,99 380,92 416,102 465,107 504,116 636,115 696,94 722,95 800,63 V128 H0Z");
    private static readonly Geometry Coast = Geometry.Parse("M0,90 Q240,75 365,127 L452,138 396,144 502,169 540,180 H0Z M800,85 Q752,115 695,125 L650,137 725,140 620,155 568,180 H800Z");
    private static readonly Geometry Pine = Geometry.Parse("M0,0 L-5,23 -2,21 -10,41 -5,38 -14,56 -8,53 -17,74 -10,71 -20,91 -2,87 -2,100 2,100 2,87 20,91 10,71 17,74 8,53 14,56 5,38 10,41 2,21 5,23Z");

    private static LinearGradientBrush Gradient(bool horizontal, params string[] colors)
    {
        LinearGradientBrush brush = new() { EndPoint = horizontal ? new RelativePoint(1, 0, RelativeUnit.Relative) : new RelativePoint(0, 1, RelativeUnit.Relative) };
        for (int i = 0; i < colors.Length; i++)
        {
            brush.GradientStops.Add(new GradientStop(Color.Parse(colors[i]), (double)i / (colors.Length - 1)));
        }
        return brush;
    }

    public override void Render(DrawingContext context)
    {
        double width = Bounds.Width;
        double scale = Bounds.Height / 180;
        context.FillRectangle(Night, new Rect(Bounds.Size));
        if (scale <= 0)
        {
            return;
        }

        // 좁은 창에서는 달과 오른쪽 능선이 단추 뒤로 오지 않게 풍경을 옮긴다.
        double offset = Math.Max(width - 800 * scale, width * .8 - 578 * scale);
        using var transform = context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(offset, 0));
        context.FillRectangle(Sky, new Rect(0, 0, 800, 126));
        Random random = new(17);
        for (int i = 0; i < 85; i++)
        {
            double size = random.NextDouble() * .95 + .25;
            context.DrawEllipse(Light, null, new Point(random.Next(240, 800), random.Next(4, 92)), size, size);
        }

        for (int radius = 66; radius > 22; radius -= 11)
        {
            context.DrawEllipse(Glow, null, new Point(578, 59), radius, radius);
        }
        context.DrawEllipse(Light, null, new Point(578, 59), 21, 21);
        context.DrawGeometry(Look.Brush("#686498"), null, Range);
        context.DrawGeometry(Look.Brush("#3B456F"), null, Hills);
        context.FillRectangle(Water, new Rect(0, 123, 800, 57));
        for (int i = 0; i < 54; i++)
        {
            int y = random.Next(124, 180);
            int spread = (y - 115) / 2;
            context.FillRectangle(Reflection, new Rect(573 + random.Next(-spread, spread), y, random.Next(3, 18), .9));
        }
        for (int i = 0; i < 32; i++)
        {
            context.FillRectangle(Light, new Rect(random.Next(430, 681), random.Next(117, 122), random.Next(1, 4), 1.4));
        }
        context.DrawGeometry(Near, null, Coast);
        for (int x = 668; x < 811; x += random.Next(6, 14))
        {
            double size = (x - 630) * random.NextDouble() / 180 + .12;
            using var tree = context.PushTransform(Matrix.CreateScale(size, size) * Matrix.CreateTranslation(x, 141 - size * 95));
            context.DrawGeometry(Near, null, Pine);
        }
        double fade = Math.Clamp(420 / scale - offset, 260, 430);
        context.FillRectangle(Night, new Rect(0, 0, fade - 260, 180));
        context.FillRectangle(Shade, new Rect(fade - 260, 0, 510 - (fade - 260), 180));
    }
}
