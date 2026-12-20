#if K05_MODULES
using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Kl.Core;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Fact]
    public async Task 응답이_없으면_수동_탐색만_제공하고_같은_줄의_다음_표시에_옛_입력을_쓰지_않는다()
    {
        using Bench bench = new();
        var session = bench.Open();
        string root = FakeProject.Make(bench.Work, player: "0.6");
        FakeProject.AddStory(root, "day", game: true);
        string yarn = Path.Combine(root, "game", "story", "day", "test.yarn");
        File.WriteAllText(yarn, "title: First\n---\n안녕 #line:hello\n===\n");
        session.OpenProject(root);
        await bench.InstallAsync(session, Player, "Player", "0.6.0");
        HeadlessUi.Run(() =>
        {
            var window = new MainWindow(session, null, false);
            window.Show();
            try
            {
                Button Find(string label) => window.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == label);
                void Update() { window.RefreshReading(); window.UpdateLayout(); }
                window.ToolRow.Click("미리보기");
                Update();
                Assert.Contains("요청을 보냈습니다", window.StatusText);
                Assert.True(Find("스토리 열기").IsEffectivelyVisible);
                Assert.False(Find("문구 시험").IsEffectivelyVisible);

                var ticket = bench.Starter.StudioTicket!.Split(':');
                string folder = OperatingSystem.IsWindows() ? root.ToUpperInvariant() : root;
                string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(folder)));
                using var held = File.Open(Path.Combine(root, PlayerLink.LockFileName), FileMode.Create, FileAccess.Write, FileShare.None);
                using var client = new TcpClient { ReceiveTimeout = 5000 };
                client.Connect(IPAddress.Loopback, int.Parse(ticket[0]));
                using var stream = client.GetStream();
                void Send(int revision, string request)
                {
                    var bytes = JsonSerializer.SerializeToUtf8Bytes(new
                    {
                        v = 1, session = ticket[1], project = key, request, revision, story = "day", line = "line:hello",
                        mode = "play", editable = true, edit = 0, result = (string?)null
                    });
                    var size = new byte[2];
                    BinaryPrimitives.WriteUInt16BigEndian(size, (ushort)bytes.Length);
                    stream.Write(size);
                    stream.Write(bytes);
                    stream.ReadExactly(size);
                    byte[] response = new byte[BinaryPrimitives.ReadUInt16BigEndian(size)];
                    stream.ReadExactly(response);
                    Assert.Equal("{}", Encoding.UTF8.GetString(response));
                    Update();
                }

                Send(1, ticket[2]);
                Assert.True(Find("스토리에서 고치기").IsEffectivelyVisible);
                Find("문구 시험").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Update();
                var box = window.GetVisualDescendants().OfType<TextBox>().Single(b => b.PlaceholderText?.StartsWith("화면에서만") == true);
                box.Text = "이전 입력";
                Send(7, "old");
                Assert.True(Find("화면에만 적용").IsEnabled);
                Send(2, ticket[2]);
                Assert.False(Find("화면에만 적용").IsEnabled);
                Assert.Equal("이전 입력", box.Text);
                Assert.Equal(Screen.Workbench, window.Screen);
                Assert.DoesNotContain("이전 입력", File.ReadAllText(yarn));
                RenderShots.Save(window, "K062-repeat");
            }
            finally { window.Close(); }
        });
    }
}
#endif
