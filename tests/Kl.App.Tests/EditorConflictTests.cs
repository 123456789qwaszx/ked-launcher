using Avalonia.Controls;
using Avalonia.VisualTree;
using Kl.Core;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Theory]
    [InlineData(Writer, "스토리", "Story Director", EditorPresence.Window, "Alt+Tab")]
    [InlineData(Stager, "연출", "Story Tools", EditorPresence.ProcessOnly, "세부 정보")]
    [InlineData(Stager, "연출", "Story Tools", EditorPresence.Unknown, "조회하지 못했습니다")]
    public async Task EditorConflictNamesToolAndAllowsRetry(string tool, string label, string title,
        EditorPresence presence, string hint)
    {
        using Bench bench = new();
        var session = bench.Open();
        var root = FakeProject.Make(bench.Work);
        FakeProject.AddStory(root, "day", staging: true, game: true);
        session.OpenProject(root);
        await bench.InstallAsync(session, tool, title);
        bench.Starter.Presence = presence;
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(session);
            bar.Show();
            try
            {
                ClickBar(bar, label);
                var note = Assert.Single(bar.GetVisualDescendants().OfType<TextBlock>(),
                    t => t.IsVisible && t.Text?.Contains(hint) == true);
                Assert.Contains(title, note.Text);
                Assert.Contains(label, note.Text);
                if (presence != EditorPresence.Window)
                {
                    Assert.Contains(Fake.Run, note.Text);
                    Assert.DoesNotContain("닫은 뒤", note.Text);
                }
                if (presence == EditorPresence.ProcessOnly) Assert.Contains("2개 (PID 123, 456)", note.Text);
                Assert.Empty(bench.Starter.Started);
                RenderShots.Save(bar, "blocked-" + presence);
                bar.Flip();
                ClickBar(bar, label);
                Assert.Empty(bench.Starter.Started);
                RenderShots.Save(bar, "vertical-" + presence);
                bench.Starter.Presence = EditorPresence.None;
                bench.Starter.ExitsAtOnce = true; // 실행 횟수만 검증한다. 가짜 도구에는 통신 서버가 없다.
                ClickBar(bar, label);
                Assert.Single(bench.Starter.Started);
            }
            finally { bench.Starter.ExitsAtOnce = true; bar.Close(); }
        });
    }
}
