using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace Codex_Buddy;

// Only the build opts in. A standalone --guide-test still checks every
// fixture without requiring a checkout or publishing verification results.
internal sealed class DesktopEvidence
{
    internal sealed record Target(double[] rect,bool hit);
    internal sealed record Bar(double width,double height,Dictionary<string,Target> controls);
    internal sealed record States(Bar normal,Bar maximized);
    internal sealed record Effects(bool minimize,bool maximize,bool restore,bool close);
    internal sealed record Window(Effects effects,States states);
    private sealed record Build(string sha256,Dictionary<string,Window> windows);
    private sealed record Report(int version,Dictionary<string,string> inputs,Dictionary<string,Build> builds);
    private sealed record Interaction(string sha256,Dictionary<string,object> pulldowns,object[] appearance);
    private sealed record Trace(int version,Dictionary<string,string> inputs,Dictionary<string,Interaction> builds);
    private const string Plan="Desktop_Interactions.json",First="_build/Interaction_Development.json",
        Results="_build/Desktop_Interactions.json";
    private const string Inventory="Desktop_Windows.json",Development="_build/Desktop_Development.json",
        Final="_build/Desktop_Controls.json";
    private readonly string stage,executable,identity;
    private readonly Report report;
    private readonly HashSet<string> expected;
    private readonly Dictionary<string,Window> observed=new();
    private readonly Dictionary<string,int> counts=new();

    private static string Hash(string path)
    {
        using var file=File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant();
    }

    private static void Check(bool ok,string message)
    {
        if(!ok)throw new InvalidDataException("Desktop verification: "+message);
    }

    internal static DesktopEvidence? Begin()
    {
        string? stage=Environment.GetEnvironmentVariable("BUDDY_DESKTOP_BUILD");
        return string.IsNullOrEmpty(stage)?null:new DesktopEvidence(stage);
    }

    private DesktopEvidence(string stage)
    {
        Check(stage is "development" or "packaged","unknown build stage");
        this.stage=stage;
        using var inventory=JsonDocument.Parse(File.ReadAllText(Inventory));
        var spec=inventory.RootElement;
        Check(spec.GetProperty("version").GetInt32()==1,"unsupported inventory version");
        var paths=spec.GetProperty("builds");
        executable=paths.GetProperty(stage).GetString()!;
        Check(string.Equals(Path.GetFullPath(executable),Environment.ProcessPath,StringComparison.OrdinalIgnoreCase),
            $"run the actual {stage} executable at {executable} from the project root");
        identity=Hash(executable);
        expected=spec.GetProperty("windows").EnumerateObject().Select(p=>p.Name).ToHashSet();
        Check(expected.SetEquals(new[]{nameof(BrowserGuide),nameof(AiController)}),"review the window inventory");
        var inputs=new Dictionary<string,string>{{Inventory,Hash(Inventory)}};
        foreach(var item in spec.GetProperty("sources").EnumerateArray())
        {
            string source=item.GetString()!;
            Check(!Path.IsPathRooted(source) && !source.Contains('\\') && !source.Contains(':') &&
                !source.Split('/').Any(part=>part is "" or "." or ".."),"invalid source path");
            inputs.Add(source,Hash(source));
        }
        if(stage=="development")
        {
            report=new Report(1,inputs,new());
            return;
        }
        report=JsonSerializer.Deserialize<Report>(File.ReadAllBytes(Development))
            ??throw new InvalidDataException("Missing development checks");
        Check(report.version==1 && report.inputs.Count==inputs.Count &&
            inputs.All(pair=>report.inputs.TryGetValue(pair.Key,out var hash) && hash==pair.Value),
            "sources changed since the development run");
        Check(report.builds.Count==1 && report.builds.TryGetValue("development",out var dev) &&
            dev.sha256==Hash(paths.GetProperty("development").GetString()!) && expected.SetEquals(dev.windows.Keys),
            "development executable or window set changed");
    }

    internal void Record(string window,Window result)
    {
        Check(expected.Contains(window),"unknown window "+window);
        // Geometry and actual command outcomes must agree across all tested
        // locales and themes. Store one measurement only after checking each.
        if(observed.TryGetValue(window,out var prior))
            Check(JsonSerializer.Serialize(prior)==JsonSerializer.Serialize(result),window+" changed between runs");
        else observed.Add(window,result);
        counts[window]=counts.GetValueOrDefault(window)+1;
    }

    private Interaction? measured;

    internal void RecordInteractions((Dictionary<string,object> menus,object[] trace) data)
    {
        Check(measured==null,"duplicate interaction results");
        measured=new Interaction(identity,data.menus,data.trace);
    }

    internal void Complete()
    {
        Check(expected.SetEquals(observed.Keys) && counts.Values.All(n=>n==6),"incomplete language/theme matrix");
        var traces=new Dictionary<string,Interaction>();
        if(stage=="packaged")
        {
            var first=JsonSerializer.Deserialize<Trace>(File.ReadAllBytes(First))
                ??throw new InvalidDataException("Missing development interactions");
            Check(first.version==1 && first.inputs[Plan]==Hash(Plan) && first.inputs[Development]==Hash(Development)
                && first.builds.Count==1 && first.builds["development"].sha256==report.builds["development"].sha256,
                "stale development interactions");
            traces.Add("development",first.builds["development"]);
        }
        traces.Add(stage,measured ?? throw new InvalidDataException("Missing interaction results"));
        Check(Hash(executable)==identity && report.inputs.All(item=>Hash(item.Key)==item.Value),
            "source or executable changed during verification");
        report.builds.Add(stage,new Build(identity,observed));
        Directory.CreateDirectory("_build");
        string output=stage=="development"?Development:Final;
        var options=new JsonSerializerOptions{WriteIndented=true};
        using(var file=new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            JsonSerializer.Serialize(file,report,options);
        var inputs=new Dictionary<string,string>{{Plan,Hash(Plan)},{output,Hash(output)}};
        using(var file=new FileStream(stage=="development"?First:Results,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            JsonSerializer.Serialize(file,new Trace(1,inputs,traces),options);
        Console.WriteLine($"PASS {stage} controller browser menus and live appearance with simulated system changes");
        Console.WriteLine($"PASS {stage} desktop measurements for {string.Join(", ",expected)} in {output}");
    }
}
