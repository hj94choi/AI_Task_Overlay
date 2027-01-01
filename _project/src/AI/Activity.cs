using System;
using System.Collections.Generic;
using static Codex_Buddy.UiLanguage;

namespace Codex_Buddy;

internal enum Pose { Idle, Working, Done, Stopped, Offline }

// Text is the complete readable status for the tray, menu and accessibility.
// The painted badge uses numeric fields directly, independent of localization.
internal readonly record struct Face(Pose Pose, string Text,
    int Running=0, int Completed=0, int Interrupted=0, string? Provider=null,
    Allowance Allowance=default, long? TaskTokens=null, UsageDrop Drop=default)
{
    public int UsageRows => (Allowance.Primary.HasValue ? 1 : 0) +
        (Allowance.Secondary.HasValue ? 1 : 0);
    public int DamageRows => (Allowance.Primary.HasValue && Drop.Primary is > 0 ? 1 : 0) +
                             (Allowance.Secondary.HasValue && Drop.Secondary is > 0 ? 1 : 0);
    public static Face Idle => new(Pose.Idle, T("대기 중","Idle","待機中"));
    public static Face Checking => new(Pose.Offline, T("확인 중","Checking","確認中"));
    public bool Mixed => (Running>0 && (Completed>0 || Interrupted>0)) || (Completed>0 && Interrupted>0);
    // The localized state already names each row. The adjacent count is
    // always the same numeric column in every language and menu.
    public static string CountLabel(int count)=>count>99?"99+":count.ToString(System.Globalization.CultureInfo.InvariantCulture);
    public int Rows=>Mixed?(Running>0 && Completed>0 && Interrupted>0?3:2):
        Provider!=null && (Running>1 || Completed>1 || Interrupted>1 || Text.Length>13)?2:1;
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
            if (Running == 0 && Completed == 0 && Interrupted == 0) return Face.Idle;
            var parts = new List<string>(3);
            int types = (Running > 0 ? 1 : 0) + (Completed > 0 ? 1 : 0) + (Interrupted > 0 ? 1 : 0);
            void Add(string label, int count)
            {
                if (count > 0) parts.Add(count == 1 && types == 1 ? label :
                    label + " " + Face.CountLabel(count));
            }
            Add(Working, Running);
            Add(Done, Completed);
            Add(Stopped, Interrupted);
            Pose pose = Running > 0 ? Pose.Working : Interrupted > 0 ? Pose.Stopped : Pose.Done;
            return new(pose, string.Join(" · ", parts),Running,Completed,Interrupted);
        }
    }

    public static void Test()
    {
        var a = new Activity();
        void Expect(Pose pose, string text)
        {
            if (a.Display.Pose!=pose || a.Display.Text!=text) throw new InvalidOperationException(a.Display.Text);
        }
        Expect(Pose.Offline, "확인 중");
        a.Update(new(0, 0, 0, true)); Expect(Pose.Idle, "대기 중");
        a.Update(new(2, 0, 0, true)); Expect(Pose.Working, "작업 중 2");
        a.Update(new(1, 1, 0, true)); Expect(Pose.Working, "작업 중 1 · 완료 1");
        if(a.Display is not { Mixed:true,Running:1,Completed:1,Interrupted:0 })
            throw new InvalidOperationException("Mixed badge counts");
        a.Acknowledge(); Expect(Pose.Working, "작업 중");
        a.Update(new(0, 1, 0, true)); Expect(Pose.Done, "완료");
        a.Update(new(0, 0, 0, true)); Expect(Pose.Done, "완료");
        a.Update(new(1, 0, 0, true)); Expect(Pose.Working, "작업 중");
        a.Update(new(0, 0, 1, true)); Expect(Pose.Stopped, "중단");
        a.Update(new(0, 0, 0, false)); Expect(Pose.Offline, "연결 확인");
        a.Acknowledge(); a.Update(new(0, 0, 0, true)); Expect(Pose.Idle, "대기 중");
    }
}
