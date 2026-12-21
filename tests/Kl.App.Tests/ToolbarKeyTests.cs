using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Fact]
    public void ToolbarShortcutsRejectDuplicatesAndRecoverMalformedSettings()
    {
        using Bench bench = new();
        var file = Path.Combine(bench.Work, "keys.json");
        int[] custom = [0, 0, -1, 1, 9, -9, 6];
        File.WriteAllText(file, "[0,0,-1,1,9,-9,6,7]");
        Assert.Equal(custom, CompanionWindow.ReadKeys(file));
        CompanionWindow.WriteKeys(file, custom);
        Assert.Equal(custom, CompanionWindow.ReadKeys(file));
        Assert.Throws<ArgumentException>(() => CompanionWindow.WriteKeys(file, [1,1,2,3,4,5,6]));
        Assert.Equal(custom, CompanionWindow.ReadKeys(file));
        Assert.False(CompanionWindow.ValidKeys([0,1,2,3,4,5,10]));
        File.WriteAllText(file, "{");
        Assert.Equal(Enumerable.Range(1, 7), CompanionWindow.ReadKeys(file));
    }

    [Fact]
    public void ToolbarKeyRunsSameButtonOnceAndLeavesEditorKeysAlone()
    {
        using Bench bench = new();
        var session = bench.Open();
        HeadlessUi.Run(() =>
        {
            var root = FakeProject.Make(bench.Work);
            FakeProject.AddStory(root, "day", game: true);
            session.OpenProject(root);
            var bar = new CompanionWindow(session);
            bar.Show();
            try
            {
                const KeyModifiers mods = KeyModifiers.Control | KeyModifiers.Shift;
                var button = bar.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "게임 열기"));
                int clicks = 0;
                button.Click += (_, _) => clicks++;
                Assert.Contains("Ctrl+Shift+1", ToolTip.GetTip(button)?.ToString());
                Assert.False(bar.InvokeShortcut(Key.D2, mods));
                foreach (var key in new[] { Key.F2, Key.F6, Key.Escape, Key.Space })
                    Assert.False(bar.InvokeShortcut(key, KeyModifiers.None));
                void Press() => button.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.D1, KeyModifiers = mods });
                Press();
                Press();
                Assert.Equal(1, clicks);
                Assert.False(bar.InvokeShortcut(Key.D8, mods));
                button.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.D1 });
                Press();
                Assert.Equal(2, clicks);
                Assert.Equal("게임 열기", button.Content);
                var dialog = bar.BuildKeySettings();
                dialog.Show(bar);
                Dispatcher.UIThread.RunJobs();
                dialog.UpdateLayout();
                RenderShots.Save(dialog, "W11-keys");
                var choices = dialog.GetVisualDescendants().OfType<ComboBox>().ToArray();
                Assert.Equal(7, choices.Length);
                choices[1].SelectedIndex = choices[0].SelectedIndex;
                var save = dialog.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "저장"));
                save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.True(dialog.IsVisible);
                dialog.Close();
                Assert.Empty(bench.Starter.Started);
            }
            finally { bar.Close(); }
        });
    }
}
