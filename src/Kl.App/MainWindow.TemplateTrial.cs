using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    // 설치 전에도 비교할 수 있는 짧은 진행 예시. 게임 실행, 원고와 저장 파일에 접근하지 않는다.
    private sealed record TemplateTrial(int Day = 0, int Calls = 0);

    private void StartTrial(string id)
    {
        var current = _catalogSelection;
        _catalogSelection = new(id, current?.Id == id ? current.Fingerprint : null, new TemplateTrial());
        Navigate(Screen.Templates);
    }

    private void TrialPage(StackPanel page, CatalogTemplate item, TemplateTrial trial)
    {
        var head = TemplateHead;
        var scene = new StackPanel { Margin = new Thickness(24, 22), Spacing = 14 };
        var choices = new WrapPanel();
        void Option(string text, TemplateTrial next)
        {
            var button = head.AddButton(text, () =>
            {
                if (head != TemplateHead || _catalogSelection == null) return;
                _catalogSelection = _catalogSelection with { Trial = next };
                Rebuild();
            });
            button.Margin = new Thickness(0, 4, 10, 0);
            choices.Children.Add(button);
        }
        string chapter, line, effect;
        string speaker = "서하";
        int day = trial.Day, calls = trial.Calls;
        if (item.Id == CatalogTemplate.Classic)
        {
            if (day == 0)
            {
                chapter = "생방송";
                line = "전화가 왔어요. 지금 방송에 연결할까요?";
                effect = "선택에 따라 바로 다음 장면이 달라집니다.";
                Option("방송에 연결한다", new(1, 1));
                Option("그대로 진행한다", new(1));
            }
            else
            {
                chapter = calls == 1 ? "바다에서 온 전화" : "끊어진 전화";
                if (calls == 1) speaker = "청취자";
                line = calls == 1 ? "지금 등대 아래에 있어요. 불을 두 번 깜빡여 볼게요."
                    : "끊어졌어요. 그런데 등대 쪽에서 불빛이 두 번 깜빡였어요.";
                effect = calls == 1 ? "청취자의 목소리를 먼저 듣는 갈래입니다." : "서하가 먼저 불빛을 발견하는 갈래입니다.";
                Option("다른 선택 보기", new(1, 1 - calls));
                Option("다시 시작", new());
            }
        }
        else if (day < 3)
        {
            chapter = $"1회차 · {day + 1}일차";
            line = day switch
            {
                0 => "방송할 수 있는 날은 사흘이에요. 첫날은 무엇으로 채울까요?",
                1 => calls == 1 ? "어제 통화한 분이 또 전화를 주셨어요. 오늘도 받을까요?"
                    : "어제 읽은 사연에 답장이 왔어요. 오늘은 뭘 할까요?",
                _ => "마지막 방송이에요. 오늘 한 번 더 선택할 수 있어요."
            };
            effect = $"통화 {calls}회　·　사연 소개 {day - calls}회　·　선택할 때마다 하루가 지납니다.";
            Option("청취자와 통화하기", new(day + 1, calls + 1));
            Option("사연 읽기", new(day + 1, calls));
        }
        else if (day == 3)
        {
            chapter = "1회차 · 마지막 방송";
            line = calls >= 2 ? "전화를 자주 받았더니 이제 제 이름을 다들 아시더라고요."
                : "책상에 쌓여 있던 사연이 다 사라졌어요. 마지막 편지는 제가 쓸래요.";
            effect = $"사흘 동안의 일정에 따라 마지막 대사가 달라집니다. 통화 {calls}회, 사연 소개 {3 - calls}회.";
            Option("다음 회차 시작", new(4));
            Option("다시 시작", new());
        }
        else
        {
            chapter = "2회차 · 1일차";
            line = "다시 첫날이네요. 이번엔 다른 방송을 해 볼까요?";
            effect = "이 예시에서는 방송 기록을 초기화하고 첫날로 돌아갑니다.";
            Option("체험 다시 시작", new());
        }
        scene.Children.Add(ActionBar(head.AddLine("등대 방송실", Look.Detail, Look.Soft),
            head.AddLine(chapter, Look.Detail, Look.Soft)));
        scene.Children.Add(head.AddLine(speaker, 14, Look.LinkText, FontWeight.SemiBold));
        scene.Children.Add(head.AddLine(line, 17, Look.Text));
        scene.Children.Add(choices);
        page.Children.Add(Look.Frame(scene, Look.Panel));
        page.Children.Add(head.AddLine(effect, 14, Look.Soft));
    }
}
