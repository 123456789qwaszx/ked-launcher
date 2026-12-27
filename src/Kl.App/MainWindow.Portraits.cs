using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private Control PortraitDetail(ContentUnit unit, string? project, LibraryItem? item, string? package, bool compact = false)
    {
        var panel = new StackPanel { Spacing = 7 };
        var summary = Look.Label("", Look.Detail, Look.Soft);
        summary.TextWrapping = TextWrapping.Wrap;
        var note = Look.Label("", Look.Caption, Look.TodoText);
        note.TextWrapping = TextWrapping.Wrap;
        var picture = new Image { Stretch = Stretch.Uniform, Name = "PortraitImage" };
        var status = Look.Label("", Look.Detail, Look.Soft);
        status.TextWrapping = TextWrapping.Wrap;
        status.TextAlignment = TextAlignment.Center;
        status.VerticalAlignment = VerticalAlignment.Center;
        var frame = new Border
        {
            Background = Look.Nav, Height = _narrow ? 148 : 190, CornerRadius = new(6),
            Child = new Grid { Children = { picture, status } }
        };
        var choices = new Grid { ColumnDefinitions = new("2*,3*"), ColumnSpacing = 10 };
        ComboBox Picker(string label, string id, int column)
        {
            var box = Look.PaintCombo(new ComboBox { Name = id, HorizontalAlignment = HorizontalAlignment.Stretch });
            AutomationProperties.SetName(box, label);
            var field = new StackPanel { Spacing = 4, Children = { Look.Label(label, Look.Caption, Look.Dim), box } };
            Grid.SetColumn(field, column);
            choices.Children.Add(field);
            return box;
        }
        var outfit = Picker("의상 · 표정 수", "PortraitOutfit", 0);
        var face = Picker("표정 미리보기", "PortraitFace", 1);
        panel.Children.Add(summary);
        panel.Children.Add(note);
        panel.Children.Add(frame);
        panel.Children.Add(choices);

        PortraitPreview? data = null;
        Bitmap? current = null;
        int revision = 0;
        void Clear()
        {
            revision++;
            picture.Source = null;
            current?.Dispose();
            current = null;
        }

        async void ShowFace()
        {
            if (data is not { } selected || outfit.SelectedIndex < 0 || face.SelectedIndex < 0) return;
            Clear();
            int request = revision;
            string wear = selected.Outfits[outfit.SelectedIndex];
            string code = selected.Codes[face.SelectedIndex];
            if (!selected.Has(wear, code))
            {
                status.Text = $"의상 {wear}에 {code}번 그림이 없습니다.";
                return;
            }
            status.Text = "그림을 불러오는 중…";
            await PreviewSlots.WaitAsync();
            try
            {
                if (request != revision) return;
                var bytes = await Task.Run(() => selected.Picture(wear, code));
                if (request != revision) return;
                if (bytes == null) throw new InvalidDataException("그림 형식이나 크기를 확인하세요.");
                using var input = new MemoryStream(bytes);
                int width = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16));
                int height = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20));
                current = height >= width ? Bitmap.DecodeToHeight(input, Math.Min(480, height))
                    : Bitmap.DecodeToWidth(input, Math.Min(480, width));
                picture.Source = current;
                status.Text = "";
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                if (request == revision) status.Text = "그림을 표시할 수 없습니다. " + error.Message;
            }
            finally { PreviewSlots.Release(); }
        }
        outfit.SelectionChanged += (_, _) => ShowFace();
        face.SelectionChanged += (_, _) => ShowFace();
        panel.Loaded += async (_, _) =>
        {
            int request = ++revision;
            status.Text = "의상과 표정을 확인하는 중…";
            choices.IsVisible = note.IsVisible = false;
            try
            {
                var info = await Task.Run(() => _session!.DescribePortrait(unit, project, item, package));
                if (request != revision) return;
                summary.Text = $"인물 키  {info.Key}   ·   의상 {info.Outfits.Count}개   ·   character.json {(info.HasSettings ? "있음" : "없음")}";
                summary.Text += "\n" + string.Join("   ·   ", info.Outfits.Select(o => $"{o} 표정 {info.Count(o)}장"));
                if (compact) summary.Text = $"의상 {info.Outfits.Count}개  ·  표정 그림 {info.Outfits.Sum(info.Count)}장";
                note.Text = info.Warning;
                note.IsVisible = info.Warning != null;
                outfit.ItemsSource = info.Outfits.Select(o => $"{o}  ·  {info.Count(o)}장").ToArray();
                face.ItemsSource = info.Codes.Select(info.Label).ToArray();
                outfit.SelectedIndex = 0;
                face.SelectedIndex = Array.FindIndex(info.Codes.ToArray(), code => info.Has(info.Outfits[0], code));
                data = info;
                choices.IsVisible = true;
                ShowFace();
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
                or ArgumentException or NotSupportedException or System.Text.Json.JsonException)
            {
                if (request == revision) status.Text = "인물 정보를 읽지 못했습니다. " + error.Message;
            }
        };
        panel.Unloaded += (_, _) => { data = null; Clear(); };
        return panel;
    }
}
