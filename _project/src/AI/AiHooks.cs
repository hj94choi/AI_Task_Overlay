using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using static Codex_Buddy.UiLanguage;

namespace Codex_Buddy;

// Opt-in user settings only. No project hook files, policy changes or shell scripts.
internal static class AiHooks
{
    private sealed record Provider(string Id,string Label,string Home,string Subdirectory,
                                  (string Event,string Signal)[] Events);
    private static readonly Provider[] Providers=[
        new("claude","Claude Code","CLAUDE_CONFIG_DIR",".claude",
            [("UserPromptSubmit","start"),("Stop","done"),("StopFailure","stop"),("Interrupt","stop"),("SessionEnd","end")]),
        new("gemini","Gemini CLI","GEMINI_CLI_HOME",".gemini",
            [("BeforeAgent","start"),("AfterAgent","done"),("SessionEnd","end")]),
        new("copilot","GitHub Copilot CLI · VS Code","COPILOT_HOME",".copilot",
            [("userPromptSubmitted","start"),("agentStop","done"),("errorOccurred","stop"),("sessionEnd","end")])
    ];
    private sealed record Plan(string Path,bool Connect,byte[]? Before,byte[]? After);
    private static readonly UTF8Encoding Utf8=new(false,true);
    private const int MaxBytes=4*1024*1024;
    private static InvalidDataException Conflict()=>new(T("기존 연결이나 설정 형식을 확인해 주세요.",
        "Check the existing connection and settings format.","既存の連携と設定形式を確認してください。"));

    private static string Title(Provider p)=>T(p.Label+" 연결 관리","Manage "+p.Label,p.Label+" の連携を管理");

    public static void Populate(ToolStripMenuItem root,Form owner)
    {
        foreach(var provider in Providers)
        {
            var item=new ToolStripMenuItem(Title(provider)+"…");
            item.Click+=(_,_)=>owner.BeginInvoke((Action)(()=>Manage(provider,owner)));
            root.DropDownItems.Add(item);
        }
    }

    private static void Manage(Provider provider,Form owner)
    {
        if(owner.IsDisposed) return;
        string title=Title(provider);
        try
        {
            string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string path=Location(provider,home,Environment.GetEnvironmentVariable(provider.Home));
            string exe=Environment.ProcessPath ?? throw Conflict();
            var plan=Prepare(provider,path,exe);
            string action=plan.Connect
                ? T(provider.Label+" 연결할까요?","Connect "+provider.Label+"?",provider.Label+" と連携しますか？")
                : T(provider.Label+" 연결을 해제할까요?","Disconnect "+provider.Label+"?",provider.Label+" の連携を解除しますか？");
            string detail=plan.Connect
                ? T("작업 상태가 바뀌면 아래 프로그램을 실행합니다.",
                    "The tool will run this program when a task changes state.",
                    "タスクの状態が変わると、次のプログラムが実行されます。")+"\n"+exe+"\n\n"+
                  T("도구가 프롬프트를 포함한 이벤트를 이 프로그램으로 전달할 수 있습니다. 대화 내용은 저장하지 않습니다.",
                    "The tool may send events containing prompts to this program. Buddy does not save conversations.",
                    "ツールはプロンプトを含むイベントをこのプログラムに送ることがあります。Buddy は会話内容を保存しません。")
                : T("이 프로그램이 추가한 작업 상태 명령만 제거합니다.",
                    "Only the task status commands added by Buddy will be removed.",
                    "Buddy が追加したタスク通知コマンドだけを削除します。");
            string message=action+"\n\n"+T("현재 사용자 설정을 변경합니다.",
                "This will change your user settings.","このユーザーの設定を変更します。")+"\n"+path+"\n\n"+detail+
                "\n\n"+T("다른 프로젝트에도 적용됩니다. 변경 후 해당 도구를 다시 시작하세요.",
                    "This applies to all your projects. Restart the tool after making this change.",
                    "ほかのプロジェクトにも適用されます。変更後にツールを再起動してください。");
            if(MessageBox.Show(owner,message,title,MessageBoxButtons.YesNo,MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            Apply(plan);
            MessageBox.Show(owner,(plan.Connect?
                T("연결 설정을 저장했습니다.","Connection settings saved.","連携設定を保存しました。"):
                T("연결 설정을 제거했습니다.","Connection settings removed.","連携設定を削除しました。"))+
                "\n"+T("도구를 다시 시작하고 필요한 경우 도구에서 연결을 승인해 주세요.",
                    "Restart the tool and approve the connection if prompted.",
                    "ツールを再起動し、必要に応じて連携を承認してください。"),
                title,MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or
            ArgumentException or NotSupportedException or JsonException or InvalidOperationException)
        {
            MessageBox.Show(owner,T("설정을 변경할 수 없습니다. 사용자 설정의 JSON 형식, 기존 연결과 쓰기 권한을 확인해 주세요.",
                "Couldn’t change the settings. Check the JSON format, existing connections and write permissions.",
                "設定を変更できませんでした。設定の JSON 形式、既存の連携、書き込み権限を確認してください。"),
                title,MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
    }

    private static string Location(Provider p,string home,string? custom)
    {
        // GEMINI_CLI_HOME replaces the parent of .gemini. The other two
        // environment variables replace the entire tool configuration directory.
        string dir=string.IsNullOrWhiteSpace(custom) ? Path.Combine(home,p.Subdirectory) :
            p.Id=="gemini" ? Path.Combine(custom,p.Subdirectory) : custom;
        if(!Path.IsPathFullyQualified(dir)) throw Conflict();
        return Path.GetFullPath(p.Id=="copilot" ? Path.Combine(dir,"hooks","Codex_Buddy.json") :
            Path.Combine(dir,"settings.json"));
    }

    private static JsonObject Definitions(Provider p,string exe)
    {
        if(!Path.IsPathFullyQualified(exe) || !exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) ||
           exe.StartsWith(@"\\",StringComparison.Ordinal) || exe.IndexOfAny(['\r','\n','"','$'])>=0 ||
           Path.GetFileName(exe).Equals("dotnet.exe",StringComparison.OrdinalIgnoreCase))
            throw Conflict();
        var events=new JsonObject();
        foreach(var (name,signal) in p.Events)
        {
            var command=new JsonObject { ["type"]="command" };
            if(p.Id=="gemini")
            {
                // Gemini CLI invokes PowerShell on Windows. Keep the path literal
                // and pipe output so PowerShell waits even for a GUI executable.
                if(exe.IndexOfAny(['\u2018','\u2019','\u201a','\u201b'])>=0) throw Conflict();
                command["command"]="& '"+exe.Replace("'","''")+"' --ai-hook gemini "+signal+" | Write-Output";
                command["timeout"]=5000;
            }
            else
            {
                // Both support direct exec. Each arg is passed separately and
                // there is no shell quoting or expansion of the executable path.
                command[p.Id=="claude" ? "command" : "exec"]=exe;
                command["args"]=new JsonArray("--ai-hook",p.Id,signal);
                command[p.Id=="claude" ? "timeout" : "timeoutSec"]=5;
            }
            events[name]=p.Id=="copilot" ? new JsonArray(command) :
                new JsonArray(new JsonObject { ["hooks"]=new JsonArray(command) });
        }
        return events;
    }

    private static void CheckUnique(JsonElement node)
    {
        if(node.ValueKind==JsonValueKind.Object)
        {
            var seen=new HashSet<string>(StringComparer.Ordinal);
            foreach(var property in node.EnumerateObject())
            {
                if(!seen.Add(property.Name)) throw Conflict();
                CheckUnique(property.Value);
            }
        }
        else if(node.ValueKind==JsonValueKind.Array)
            foreach(var item in node.EnumerateArray()) CheckUnique(item);
    }

    private static bool HasMarker(JsonNode? node)
    {
        if(node is JsonValue value && value.TryGetValue<string>(out var text))
            return text.Contains("--ai-hook",StringComparison.OrdinalIgnoreCase) ||
                   text.Contains("Codex_Buddy.exe",StringComparison.OrdinalIgnoreCase);
        if(node is JsonObject obj)
            foreach(var pair in obj) { if(HasMarker(pair.Value)) return true; }
        if(node is JsonArray array)
            foreach(var item in array) { if(HasMarker(item)) return true; }
        return false;
    }

    private static Plan Prepare(Provider provider,string path,string exe)
    {
        var expected=Definitions(provider,exe);
        byte[]? before=Read(path);
        bool bom=before!=null && before.AsSpan().StartsWith(Encoding.UTF8.Preamble);
        string text=before==null ? "{}" : Utf8.GetString(before.AsSpan(bom?3:0));
        using var parsed=JsonDocument.Parse(text);
        CheckUnique(parsed.RootElement);
        var root=JsonNode.Parse(text) as JsonObject ?? throw Conflict();
        byte[] Encode(JsonObject data)
        {
            string result=data.ToJsonString(new JsonSerializerOptions { WriteIndented=true });
            byte[] encoded=Utf8.GetBytes((bom?"\uFEFF":"")+result+Environment.NewLine);
            if(encoded.Length>MaxBytes) throw Conflict();
            return encoded;
        }
        if(provider.Id=="copilot")
        {
            // This is one dedicated file among many user hook files.
            var owned=new JsonObject { ["version"]=1,["hooks"]=expected };
            if(before==null) return new(path,true,null,Encode(owned));
            if(!JsonNode.DeepEquals(root,owned)) throw Conflict();
            return new(path,false,before,null);
        }
        if(!root.ContainsKey("hooks")) root["hooks"]=new JsonObject();
        var hooks=root["hooks"] as JsonObject ?? throw Conflict();
        int matches=0;
        foreach(var pair in expected)
        {
            if(!hooks.TryGetPropertyValue(pair.Key,out var entry)) continue;
            if(entry is not JsonArray groups) throw Conflict();
            int found=-1;
            for(int i=0;i<groups.Count;i++)
            {
                if(groups[i] is not JsonObject group || group["hooks"] is not JsonArray) throw Conflict();
                if(!JsonNode.DeepEquals(group,pair.Value![0])) continue;
                if(found!=-1) throw Conflict();
                found=i;
            }
            if(found<0) continue;
            matches++;
            groups.RemoveAt(found);
            if(groups.Count==0) hooks.Remove(pair.Key);
        }
        // Partial installs, hand-edited entries and old executable locations
        // require manual review. Never append duplicates or delete such entries.
        if(HasMarker(hooks) || (matches!=0 && matches!=expected.Count)) throw Conflict();
        if(matches==0)
        {
            foreach(var pair in expected)
            {
                if(!hooks.ContainsKey(pair.Key)) hooks[pair.Key]=new JsonArray();
                hooks[pair.Key]!.AsArray().Add(pair.Value![0]!.DeepClone());
            }
        }
        else if(hooks.Count==0) root.Remove("hooks");
        return new(path,matches==0,before,Encode(root));
    }

    private static byte[]? Read(string path)
    {
        if(!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\",StringComparison.Ordinal)) throw Conflict();
        string current=Path.GetPathRoot(path)!;
        if(new DriveInfo(current).DriveType!=DriveType.Fixed) throw Conflict();
        try
        {
            foreach(var part in path[current.Length..].Split(Path.DirectorySeparatorChar))
            {
                current=Path.Combine(current,part);
                if((File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0) throw Conflict();
            }
            using var input=File.OpenRead(path);
            if(input.Length>MaxBytes) throw Conflict();
            byte[] data=new byte[(int)input.Length];
            input.ReadExactly(data);
            return data;
        }
        catch(FileNotFoundException) { return null; }
        catch(DirectoryNotFoundException) { return null; }
    }

    private static void Apply(Plan plan)
    {
        void Verify(byte[]? expected)
        {
            var actual=Read(plan.Path);
            if(expected==null ? actual!=null : actual==null || !expected.AsSpan().SequenceEqual(actual))
                throw Conflict();
        }
        Verify(plan.Before);
        string parent=Path.GetDirectoryName(plan.Path)!;
        string? pending=null;
        try
        {
            if(plan.After!=null)
            {
                Directory.CreateDirectory(parent);
                string temp=Path.Combine(parent,".buddy-"+Guid.NewGuid().ToString("N")+".tmp");
                using var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                pending=temp;
                output.Write(plan.After);
                output.Flush(true);
            }
            if(plan.Before==null) File.Move(pending!,plan.Path);
            else
            {
                using var guard=new FileStream(plan.Path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
                Verify(plan.Before);
                if(pending==null) File.Delete(plan.Path);
                else File.Replace(pending,plan.Path,null);
            }
            pending=null;
            Verify(plan.After);
        }
        finally { if(pending!=null) File.Delete(pending); }
    }

    internal static void Test()
    {
        var dir=Directory.CreateTempSubdirectory("Buddy_Hooks_");
        string exe=Path.Combine(dir.FullName,"한 명's folder","Codex_Buddy.exe");
        void Reject(Action action)
        {
            try { action(); }
            catch(Exception e) when(e is InvalidDataException or JsonException) { return; }
            throw new InvalidOperationException("Expected hook conflict");
        }
        try
        {
            foreach(var p in Providers)
            {
                string path=Location(p,dir.FullName,null);
                var connect=Prepare(p,path,exe);
                if(!connect.Connect || File.Exists(path)) throw Conflict();
                Apply(connect);
                var active=JsonNode.Parse(File.ReadAllBytes(path))!["hooks"]!;
                foreach(var (name,signal) in p.Events)
                {
                    var entry=active[name]![0]!;
                    if(p.Id!="copilot") entry=entry["hooks"]![0]!;
                    if(p.Id=="gemini")
                    {
                        if(!entry["command"]!.GetValue<string>().Contains("한 명''s folder") ||
                           !entry["command"]!.GetValue<string>().Contains("--ai-hook gemini "+signal)) throw Conflict();
                    }
                    else if(entry[p.Id=="copilot"?"exec":"command"]!.GetValue<string>()!=exe ||
                        !JsonNode.DeepEquals(entry["args"],new JsonArray("--ai-hook",p.Id,signal))) throw Conflict();
                }
                Reject(()=>Prepare(p,path,exe+"-changed.exe"));
                var disconnect=Prepare(p,path,exe);
                if(disconnect.Connect) throw Conflict();
                File.AppendAllText(path," ");
                Reject(()=>Apply(disconnect));
                Apply(Prepare(p,path,exe));
                if(p.Id=="copilot")
                {
                    if(File.Exists(path)) throw Conflict();
                    File.WriteAllText(path,"{}");
                    Reject(()=>Prepare(p,path,exe));
                    continue;
                }
                var original=new JsonObject { ["other"]=true,["hooks"]=new JsonObject {
                    [p.Events[0].Event]=new JsonArray(new JsonObject { ["hooks"]=new JsonArray(
                        new JsonObject { ["type"]="command",["command"]="unrelated" }) }) } };
                File.WriteAllText(path,original.ToJsonString());
                Apply(Prepare(p,path,exe));
                Apply(Prepare(p,path,exe));
                if(!JsonNode.DeepEquals(original,JsonNode.Parse(File.ReadAllBytes(path)))) throw Conflict();
                foreach(string bad in new[]{"{","{\"hooks\":[],\"hooks\":{}}","{\"hooks\":null}"})
                {
                    File.WriteAllText(path,bad);
                    Reject(()=>Prepare(p,path,exe));
                    if(File.ReadAllText(path)!=bad) throw Conflict();
                }
            }
            Console.WriteLine("PASS opt-in AI hook paths, event commands, merge, conflict rejection and disconnect");
        }
        finally { dir.Delete(true); }
    }
}
