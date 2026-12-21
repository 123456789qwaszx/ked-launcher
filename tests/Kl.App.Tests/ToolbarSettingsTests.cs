using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    private static Button SettingAction(Window dialog, string text) =>
        dialog.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, text));

    [Fact]
    public void ToolbarSettingsReplacesOverflowAndLayoutMenus()
    {
        using Bench bench = new();
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(bench.Open());
            bar.Show();
            try
            {
                var buttons = bar.GetVisualDescendants().OfType<Button>().ToArray();
                Assert.DoesNotContain(buttons, b => b.Content is "•••" or "배치 ˅");
                var settings = buttons.Single(b => AutomationProperties.GetName(b) == "설정");
                Assert.Contains("Ctrl+Shift+7", ToolTip.GetTip(settings)?.ToString());
                RenderShots.Save(bar, "settings-button");
                settings.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                var dialog = Assert.IsType<Window>(bar.SettingsWindow);
                dialog.UpdateLayout();
                var controls = dialog.GetVisualDescendants().ToArray();
                Assert.Empty(controls.OfType<RadioButton>());
                Assert.DoesNotContain(controls.OfType<TextBlock>(), t =>
                    t.Text is "게임 앞으로" or "이전 배치로" or "런처 시작 방식" || t.Text?.Contains("이번 실행") == true);
                var mode = controls.OfType<ComboBox>().Single(b => AutomationProperties.GetName(b) == "배치 방식");
                Assert.Equal("한 화면 · 위아래", mode.SelectedItem);
                Assert.False(SettingAction(dialog, "배치 적용").IsEnabled);
                Assert.True(SettingAction(dialog, "단축키…").IsVisible);
                Assert.True(SettingAction(dialog, "게임과 도구 함께 종료…").IsVisible);
                var pin = controls.OfType<CheckBox>().Single(c => Equals(c.Content, "항상 위에 고정"));
                RenderShots.Save(dialog, "settings");
                pin.IsChecked = true;
                SettingAction(dialog, "세로로 전환").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.False(dialog.IsVisible);
                Assert.True(bar.InvokeShortcut(Key.D7, KeyModifiers.Control | KeyModifiers.Shift));
                Dispatcher.UIThread.RunJobs();
                var again = Assert.IsType<Window>(bar.SettingsWindow);
                Assert.True(SettingAction(again, "가로로 전환").IsVisible);
                Assert.True(again.GetVisualDescendants().OfType<CheckBox>().Single().IsChecked);
                again.Close();
                Assert.Empty(bench.Starter.Started);
            }
            finally { bar.SettingsWindow?.Close(); bar.Close(); }
        });
    }
}
