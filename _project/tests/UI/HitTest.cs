using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Codex_Buddy;

// Test-only. A different process owns the window behind the two overlay layers.
// Neither process moves the cursor, sends clicks, or samples desktop pixels.
internal static class HitTest
{
    private const int Layered = 0x80000, Transparent = 0x20, NoActivate = 0x08000000;
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint command);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetStyle(IntPtr window, int index);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

    private sealed class Probe : Form
    {
        protected override bool ShowWithoutActivation => true;
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= NoActivate | 0x80; // WS_EX_TOOLWINDOW
                return cp;
            }
        }
    }

    public static int Backstop(string[] args)
    {
        if (args.Length != 1 || !Console.IsInputRedirected || !Console.IsOutputRedirected) return 2;
        using var probe = new Probe
        {
            ShowInTaskbar = false, FormBorderStyle = FormBorderStyle.None,
            StartPosition = FormStartPosition.Manual, AutoScaleMode = AutoScaleMode.None,
            Bounds = new Rectangle(SystemInformation.VirtualScreen.Left - 64, 0, 32, 32),
            Opacity = .02
        };
        int result = 1;
        probe.Shown += async (_, _) =>
        {
            try
            {
                Console.WriteLine(probe.Handle.ToInt64().ToString(CultureInfo.InvariantCulture));
                Console.Out.Flush();
                // EOF closes the probe even if its parent exits early. The timeout also
                // bounds its lifetime if the test runner is suspended.
                var input = await Task.Run(Console.ReadLine).WaitAsync(TimeSpan.FromSeconds(6));
                if (input == null) return;
                var fields = input.Split(' ');
                if (fields.Length != 5) return;
                long badge = long.Parse(fields[0], CultureInfo.InvariantCulture);
                Point PointAt(int i) => new(int.Parse(fields[i], CultureInfo.InvariantCulture),
                                            int.Parse(fields[i+1], CultureInfo.InvariantCulture));
                var body = PointAt(1);
                var pill = PointAt(3);
                if (!probe.ClientRectangle.Contains(body) || !probe.ClientRectangle.Contains(pill)) return;
                // Query again from outside the overlay's UI thread. A same-thread
                // WM_NCHITTEST shortcut alone must not give the test a false pass.
                bool bodyOk = WindowFromPoint(probe.PointToScreen(body)) == probe.Handle;
                bool pillOk = WindowFromPoint(probe.PointToScreen(pill)).ToInt64() == badge;
                result = (bodyOk ? 0 : 4) | (pillOk ? 0 : 8);
            }
            catch (Exception e) when (e is IOException or TimeoutException or FormatException or OverflowException)
            {
                Console.Error.WriteLine("Hit-test probe: " + e.Message);
            }
            finally { probe.Close(); }
        };
        Application.Run(probe);
        return result;
    }

    public static async Task Check(Overlay overlay, Func<Task>? showDamage = null)
    {
        string exe = Environment.ProcessPath ?? throw new InvalidOperationException("Missing executable path");
        var start = new ProcessStartInfo(exe)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true
        };
        if (string.Equals(Path.GetFileNameWithoutExtension(exe), "dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(Path.GetFullPath(Environment.GetCommandLineArgs()[0]));
        start.ArgumentList.Add("--hit-backstop");
        using var child = Process.Start(start) ?? throw new InvalidOperationException("No hit-test process");
        try
        {
            string? line = await child.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(6));
            if (!long.TryParse(line, NumberStyles.Integer, CultureInfo.InvariantCulture, out long id) || id == 0)
                throw new InvalidDataException("Backstop did not publish a window handle");
            var back = new IntPtr(id);
            if (GetWindowThreadProcessId(back, out uint pid) == 0 || pid != child.Id || pid == Environment.ProcessId)
                throw new InvalidDataException("Backstop ownership mismatch");

            // Start the brief notice only after the second process is ready.
            if (showDamage != null) await showDamage();
            Form art = overlay.Artwork;
            var bounds = overlay.Bounds;
            if (!overlay.Visible || !art.Visible || art.Bounds != bounds || GetWindow(art.Handle, 4) != overlay.Handle)
                throw new InvalidDataException("Expected aligned, visible, owned artwork and status windows");
            const int styles = Layered | Transparent | NoActivate;
            if ((GetStyle(art.Handle, -20) & styles) != styles ||
                (GetStyle(overlay.Handle, -20) & styles) != (Layered | NoActivate))
                throw new InvalidDataException("Unexpected artwork or status click-through styles");

            // SWP_NOACTIVATE | SWP_NOOWNERZORDER. Only the disposable test window moves.
            if (!SetWindowPos(back, overlay.Handle, bounds.X, bounds.Y, bounds.Width, bounds.Height, 0x210))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Positioning backstop");
            await Task.Delay(60);
            var frame = overlay.LastFrame ?? throw new InvalidDataException("Missing overlay frame");
            if (frame.Size != bounds.Size || overlay.Bounds != bounds || art.Bounds != bounds)
                throw new InvalidDataException("Window bounds changed during the hit-test probe");
            Point At(int x, int y) => overlay.LayoutInfo.BodyPoint(x,y);
            var body = At(110, 106);
            var pill = overlay.BadgePoint;
            if (frame.GetPixel(body.X, body.Y).A < 220 || frame.GetPixel(pill.X, pill.Y).A < 220)
                throw new InvalidDataException("Hit-test points must be inside opaque artwork and status fill");
            void Expect(Point local, IntPtr expected, string label)
            {
                var hit = WindowFromPoint(overlay.PointToScreen(local));
                if (hit == expected) return;
                string actual = hit == back ? "backstop" : hit == art.Handle ? "artwork" :
                    hit == overlay.Handle ? "status" : "outside test windows";
                throw new InvalidDataException($"{label} at {local} unexpectedly hit {actual}");
            }
            Expect(new Point(1, 1), back, "Transparent corner");
            Expect(body, back, "Opaque sprite");
            Expect(pill, overlay.Handle, "Status control");
            var panel=overlay.LayoutInfo.Panel;
            int bodyHeight=(int)Math.Round(BadgeLayout.HeightFor(overlay.Current.Rows)*overlay.CharacterBounds.Height/240d);
            if(overlay.Current.Mixed)
            {
                for(int row=0;row<overlay.Current.Rows;row++)
                    Expect(new Point(pill.X,panel.Y+(2*row+1)*bodyHeight/(2*overlay.Current.Rows)),
                        overlay.Handle,"Mixed status row");
            }
            var meter=overlay.LayoutInfo.Meter;
            for(int row=0;row<overlay.Current.UsageRows;row++)
            {
                var hp=new Point(meter.Left+meter.Width/2,
                    meter.Top+(row*40+27)*meter.Height/(40*overlay.Current.UsageRows));
                if (meter.Bottom>overlay.LayoutInfo.Character.Top || frame.GetPixel(hp.X,hp.Y).A<210 ||
                    overlay.OnBadge(hp)) throw new InvalidDataException("Missing passive overhead usage bar");
                Expect(hp,back,"Overhead meter passes clicks through");
            }
            if (showDamage != null)
            {
                var damage=overlay.LayoutInfo.Damage;
                if (damage.IsEmpty || damage.Bottom>meter.Top || damage.IntersectsWith(panel) ||
                    damage.Left!=meter.Left || damage.Width!=meter.Width)
                    throw new InvalidDataException("Expected a separate loss label above the meter");
                // Hit actual painted text, not a transparent gap between digits.
                Point? ink=null;
                for(int y=damage.Top;y<damage.Bottom && ink==null;y++)
                for(int x=damage.Left;x<damage.Right;x++)
                    if(frame.GetPixel(x,y).A>210){ink=new Point(x,y);break;}
                if (ink is not Point point || overlay.OnBadge(point))
                    throw new InvalidDataException("Missing passive loss text");
                Expect(point,back,"Loss text passes clicks through");
                if(!overlay.LossIsVisible(overlay.PointToScreen(point)))
                    throw new InvalidDataException("Background window blocked passive loss hover");
            }
            if (overlay.Current.Pose == Pose.Done) Expect(At(187, 53), back, "Completion check");
            await child.StandardInput.WriteLineAsync(FormattableString.Invariant(
                $"{overlay.Handle.ToInt64()} {body.X} {body.Y} {pill.X} {pill.Y}"));
            await child.StandardInput.FlushAsync();
            await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(4));
            if (child.ExitCode != 0)
                throw new InvalidDataException($"Backstop hit test failed ({child.ExitCode}, body=4, pill=8)");
            Console.WriteLine($"PASS {overlay.Current.Pose} cross-process hit test: sprite passes through, status receives input");
        }
        finally
        {
            child.StandardInput.Close();
            await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(7));
        }
    }
}
