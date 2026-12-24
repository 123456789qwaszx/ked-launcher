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
                Assert.DoesNotContain(controls.OfType<Button>(), b => b.Content is "게임과 도구 함께 종료…" or "닫기");
                var reset = SettingAction(dialog, "배치 초기화");
                Assert.True(reset.IsEnabled);
                var pin = controls.OfType<CheckBox>().Single(c => Equals(c.Content, "항상 위에 고정"));
                var follow = controls.OfType<CheckBox>().Single(c => Equals(c.Content, "플레이어의 현재 줄 따라가기"));
                Assert.True(follow.IsChecked);
                follow.IsChecked = false;
                RenderShots.Save(dialog, "settings");
                reset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.True(dialog.IsVisible);
                Assert.True(reset.IsEnabled);
                Assert.Same(dialog, bar.SettingsWindow);
                pin.IsChecked = true;
                SettingAction(dialog, "세로로 전환").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.False(dialog.IsVisible);
                Assert.True(bar.InvokeShortcut(Key.D7, KeyModifiers.Control | KeyModifiers.Shift));
                Dispatcher.UIThread.RunJobs();
                var again = Assert.IsType<Window>(bar.SettingsWindow);
                Assert.True(SettingAction(again, "가로로 전환").IsVisible);
                var boxes = again.GetVisualDescendants().OfType<CheckBox>().ToArray();
                Assert.True(boxes.Single(c => Equals(c.Content, "항상 위에 고정")).IsChecked);
                Assert.False(boxes.Single(c => Equals(c.Content, "플레이어의 현재 줄 따라가기")).IsChecked);
                again.Close();
                Assert.Empty(bench.Starter.Started);
            }
            finally { bar.SettingsWindow?.Close(); bar.Close(); }
        });
    }

    [Fact]
    public async Task ToolbarSettingsStaysOpenForRepeatedApply()
    {
        using Bench bench = new();
        var session = bench.Open();
        await bench.InstallAsync(session, Player, "Player");
        Bundle(bench, "0.1.0", "day");
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(session);
            bar.Show();
            try
            {
                ClickBar(bar, "게임 구성");
                var manager = Assert.IsType<MainWindow>(bar.Manager);
                manager.OpenProjectFolder(session.OpenSample().Project!.Folder);
                manager.Close();
                Dispatcher.UIThread.RunJobs();
                ClickBar(bar, "게임 열기");
                Assert.True(bar.InvokeShortcut(Key.D7, KeyModifiers.Control | KeyModifiers.Shift));
                Dispatcher.UIThread.RunJobs();
                var dialog = Assert.IsType<Window>(bar.SettingsWindow);
                var picker = dialog.GetVisualDescendants().OfType<ComboBox>()
                    .Single(b => AutomationProperties.GetName(b) == "작업 공간");
                foreach (int index in new[] { 1, 0 })
                {
                    picker.SelectedIndex = index;
                    var apply = SettingAction(dialog, "배치 적용");
                    Assert.True(apply.IsEffectivelyEnabled);
                    apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Dispatcher.UIThread.RunJobs();
                    Assert.Same(dialog, bar.SettingsWindow);
                    Assert.True(dialog.IsVisible);
                    Assert.Equal(index, picker.SelectedIndex);
                    Assert.True(apply.IsEffectivelyEnabled);
                }
            }
            finally { bar.SettingsWindow?.Close(); bar.Close(); }
        });
    }
}
