using System;
using System.Collections.Generic;
using static Codex_Buddy.UiLanguage;

namespace Codex_Buddy;

internal enum Pose { Idle, Working, Done, Stopped, Offline }

internal readonly record struct Face(Pose Pose, string Text)
{
    public static Face Idle => new(Pose.Idle, T("대기 중","Idle","待機中"));
    public static Face Checking => new(Pose.Offline, T("확인 중","Checking","確認中"));
}

// Completion notices are sticky. An incoming job clears notices from a previous idle period.
internal sealed class Activity
{
    public int Running { get; private set; }
    public int Completed { get; private set; }
    public int Interrupted { get; private set; }
    public bool Available { get; private set; }
    public bool Initialized { get; private set; }

    public void Update(MonitorSnapshot sample)
    {
        Initialized = true;
        Available = sample.Available;
        if (sample.Available)
        {
            if (Running == 0 && sample.Running > 0) Acknowledge();
            Running = sample.Running;
        }
        Completed += sample.Completed;
        Interrupted += sample.Interrupted;
    }

    public void Acknowledge() => Completed = Interrupted = 0;

    public Face Display
    {
        get
        {
            if (!Initialized) return Face.Checking;
            if (!Available) return new(Pose.Offline, T("연결 확인","Check connection","接続を確認"));
            if (Running + Completed + Interrupted == 0) return Face.Idle;
            var parts = new List<string>(3);
            int types = (Running > 0 ? 1 : 0) + (Completed > 0 ? 1 : 0) + (Interrupted > 0 ? 1 : 0);
            void Add(string label, int count)
            {
                if (count > 0) parts.Add(count == 1 && types == 1 ? label :
                    label + " " + (count > 99 ? "99+" : count.ToString()));
            }
            Add(types == 3 ? T("진행","Run","実行") : types==2 ? T("작업 중","Busy","作業中") : Working, Running);
            Add(types == 3 ? T("완료","OK","完了") : Done, Completed);
            Add(types > 1 ? T("중단","Stop","中断") : Stopped, Interrupted);
            Pose pose = Running > 0 ? Pose.Working : Interrupted > 0 ? Pose.Stopped : Pose.Done;
            return new(pose, string.Join(" · ", parts));
        }
    }

    public static void Test()
    {
        var a = new Activity();
        void Expect(Pose pose, string text)
        {
            if (a.Display != new Face(pose, text)) throw new InvalidOperationException(a.Display.Text);
        }
        Expect(Pose.Offline, "확인 중");
        a.Update(new(0, 0, 0, true)); Expect(Pose.Idle, "대기 중");
        a.Update(new(2, 0, 0, true)); Expect(Pose.Working, "작업 중 2");
        a.Update(new(1, 1, 0, true)); Expect(Pose.Working, "작업 중 1 · 완료 1");
        a.Acknowledge(); Expect(Pose.Working, "작업 중");
        a.Update(new(0, 1, 0, true)); Expect(Pose.Done, "완료");
        a.Update(new(0, 0, 0, true)); Expect(Pose.Done, "완료");
        a.Update(new(1, 0, 0, true)); Expect(Pose.Working, "작업 중");
        a.Update(new(0, 0, 1, true)); Expect(Pose.Stopped, "중단");
        a.Update(new(0, 0, 0, false)); Expect(Pose.Offline, "연결 확인");
        a.Acknowledge(); a.Update(new(0, 0, 0, true)); Expect(Pose.Idle, "대기 중");
    }
}
