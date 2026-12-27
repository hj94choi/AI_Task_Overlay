using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Codex_Buddy;

// Only change the desktop app's shared sound selection. Other notification settings,
// including turn mode, belong to Codex. Never dump the surrounding TOML to diagnostics.
internal sealed class TaskSound
{
    private readonly string path;
    private const string Section = "[desktop]";
    private const string Key = "notifications-sound";
    private const string Marker = " # Codex_Buddy:restore=";
    private const string Added = Key + " = \"none\"" + Marker;
    private static readonly UTF8Encoding Utf8 = new(false,true);
    private readonly record struct Line(int Start, int End, string Code);
    private readonly record struct Setting(string Name, Line? Header, Line? Entry, int ValueStart);

    public TaskSound(string configPath) => path = Path.GetFullPath(configPath);
    public bool HomeExists => Directory.Exists(Path.GetDirectoryName(path));
    public string SelectedName => Find(Decode(Read(),out _)).Name;
    public bool Enabled => SelectedName != "none";
    public static bool IsSettingError(Exception error) => error is
        IOException or InvalidDataException or UnauthorizedAccessException or DecoderFallbackException;
    public string Diagnostic()
    {
        try {return SelectedName;}
        catch(Exception error) when(IsSettingError(error)) {return "unsupported";}
    }

    private byte[]? Read()
    {
        try
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw Unsupported();
            return File.ReadAllBytes(path);
        }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    private static string Decode(byte[]? input, out bool bom)
    {
        bom = input != null && input.AsSpan().StartsWith(Encoding.UTF8.Preamble);
        if(input == null) return "";
        string s = Utf8.GetString(input.AsSpan(bom ? 3 : 0));
        if(s.Contains('\0') || s.Replace("\r\n","\n").Contains('\r')) throw Unsupported();
        return s;
    }

    public void Set(bool enabled) => WithSelection(enabled,static ()=>{});

    // The profile activation is the final operation. Do not interpret a second
    // toggle as an undo: a missing file, comments, and the old choice all matter.
    internal void WithSelection(bool enabled,Action commit)
    {
        ArgumentNullException.ThrowIfNull(commit);
        byte[]? original = Read();
        string text = Decode(original,out bool bom);
        var current = Find(text);
        if ((current.Name != "none") == enabled)
        {
            Verify(original);
            commit();
            return;
        }
        string updated = Change(text,current,enabled);
        if ((Find(updated).Name != "none") != enabled) throw Unsupported();
        byte[] bytes = Utf8.GetBytes(bom ? "\uFEFF" + updated : updated);
        Publish(original,bytes);
        try
        {
            Verify(bytes);
            commit();
        }
        catch
        {
            try
            {
                Publish(bytes,original);
                Verify(original);
            }
            catch(Exception error) when(IsSettingError(error))
            {
                throw new IOException(UiLanguage.T("Codex 설정이 변경되었거나 복원할 수 없습니다. 알림음 설정을 확인해 주세요.",
                    "Codex settings changed or could not be restored. Check your sound settings.",
                    "Codex の設定が変更されたか、復元できませんでした。通知音の設定を確認してください。"));
            }
            throw;
        }
    }

    private void Verify(byte[]? expected)
    {
        byte[]? actual=Read();
        if(actual==null ? expected!=null : expected==null || !actual.AsSpan().SequenceEqual(expected))
            throw new IOException(UiLanguage.T("Codex 설정이 변경되었습니다. 다시 시도해 주세요.",
                "Codex settings changed. Try again.","Codex の設定が変更されました。もう一度お試しください。"));
    }

    private void Publish(byte[]? expected,byte[]? replacement)
    {
        string? pending=null;
        try
        {
            if(replacement!=null)
            {
                string temp=Path.Combine(Path.GetDirectoryName(path)!, ".buddy-"+Guid.NewGuid().ToString("N")+".tmp");
                using var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                pending=temp;
                output.Write(replacement);
                output.Flush(true);
            }
            if(expected==null) File.Move(pending!,path); // never overwrite a new file
            else
            {
                // Exclude in-place writers during comparison and replacement.
                // The same whole-file check protects another editor on rollback.
                if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) throw Unsupported();
                using var guard=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
                Verify(expected);
                if(pending==null) File.Delete(path);
                else File.Replace(pending,path,null);
            }
            pending=null;
        }
        finally { if(pending!=null) File.Delete(pending); }
    }

    private static string Change(string text,Setting setting,bool enabled)
    {
        if (setting.Entry is not Line line)
        {
            int lf = text.IndexOf('\n');
            string nl = lf<0 ? Environment.NewLine : lf>0 && text[lf-1]=='\r' ? "\r\n" : "\n";
            if(setting.Header is Line header)
                return text.Insert(header.End,nl+Added+"key");
            string before = text.Length==0 || text.EndsWith('\n') ? "" : nl;
            string after = text.Length==0 || text.EndsWith('\n') ? nl : "";
            return text + before + Section + nl + Added + (before=="" ? "section" : "append") + after;
        }

        string raw = text[line.Start..line.End];
        if (!enabled)
            return text.Insert(line.End,Marker+setting.Name)
                       .Remove(setting.ValueStart,setting.Name.Length).Insert(setting.ValueStart,"none");

        // The marker contains only a fixed token. Restore a missing key exactly when
        // the inserted line is untouched, including files with no final newline.
        if (raw == Added+"key" || raw == Added+"section" || raw == Added+"append")
        {
            var header = setting.Header!.Value;
            int prev = BeforeNewline(text,line.Start);
            if(prev == header.End && raw != Added+"key" && text[header.Start..header.End]==Section &&
               (text[line.End..] is "" or "\r\n" or "\n"))
                return text[..(raw == Added+"append" ? BeforeNewline(text,header.Start) : header.Start)];
            return text.Remove(prev,line.End-prev);
        }

        string name = raw.EndsWith(Marker+"classic",StringComparison.Ordinal) ? "classic" : "default";
        if(raw.EndsWith(Marker+name,StringComparison.Ordinal))
            text=text.Remove(line.End-Marker.Length-name.Length,Marker.Length+name.Length);
        return text.Remove(setting.ValueStart,4).Insert(setting.ValueStart,name);
    }

    private static int BeforeNewline(string text,int i) =>
        i>=2 && text[i-2]=='\r' && text[i-1]=='\n' ? i-2 : i>0 && text[i-1]=='\n' ? i-1 : i;

    private static InvalidDataException Unsupported() =>
        new(UiLanguage.T("Codex 알림음의 설정 형식을 안전하게 확인할 수 없습니다.",
            "Couldn’t verify the Codex sound settings format.","Codex の通知音設定の形式を確認できませんでした。"));

    private static string ReadKey(ref string code)
    {
        code = code.TrimStart();
        if(code.Length == 0) throw Unsupported();
        string name;
        if(code[0] is '\'' or '"')
        {
            int end=code.IndexOf(code[0],1);
            if(end<0) throw Unsupported();
            name=code[1..end];
            if(code[0]=='"' && name.Contains('\\')) throw Unsupported();
            code=code[(end+1)..].TrimStart();
        }
        else
        {
            int end=0;
            while(end<code.Length && (char.IsAsciiLetterOrDigit(code[end]) || code[end] is '-' or '_')) end++;
            if(end==0) throw Unsupported();
            name=code[..end];
            code=code[end..].TrimStart();
        }
        return name;
    }

    private static Setting Find(string text)
    {
        Line? header=null,entry=null;
        string name="default";
        int offset=0;
        bool root=true,desktop=false;
        foreach(Line line in Statements(text))
        {
            string s=line.Code;
            if(s.StartsWith('['))
            {
                root=desktop=false;
                bool array=s.StartsWith("[[",StringComparison.Ordinal);
                s=s[(array?2:1)..];
                if(ReadKey(ref s)!="desktop") continue;
                if(array) throw Unsupported();
                if(s.StartsWith('.'))
                {
                    s=s[1..];
                    if(ReadKey(ref s)==Key) throw Unsupported();
                    continue;
                }
                if(s!="]" || header!=null) throw Unsupported();
                header=line;
                desktop=true;
                continue;
            }
            if(!root && !desktop) continue;
            string key=ReadKey(ref s);
            if(root && key=="desktop") throw Unsupported(); // inline table or dotted key
            if(!desktop || key!=Key) continue;
            if(entry!=null || !s.StartsWith('=')) throw Unsupported();
            var match=Regex.Match(s,@"^=\s*([""'])(default|classic|none)\1$");
            if(!match.Success) throw Unsupported();
            name=match.Groups[2].Value;
            offset=line.Start+text[line.Start..line.End].IndexOf('=')+match.Groups[2].Index;
            entry=line;
        }
        return new(name,header,entry,offset);
    }

    // Skip quoted text, comments, arrays and inline tables as a unit. A literal
    // [desktop] or sound assignment inside a multiline prompt must never match.
    private static IEnumerable<Line> Statements(string s)
    {
        int start=0,depth=0,comment=-1;
        char quote='\0';
        bool multi=false;
        for(int i=0;i<=s.Length;i++)
        {
            char c=i==s.Length ? '\n' : s[i];
            if(quote!='\0')
            {
                if(c=='\n' && !multi) throw Unsupported();
                if(c=='\\' && quote=='"') { i++; continue; }
                if(c!=quote) continue;
                if(multi)
                {
                    int n=1;
                    while(i+n<s.Length && s[i+n]==c) n++;
                    i+=n-1;
                    if(n<3) continue;
                    if(n>5) throw Unsupported();
                }
                quote='\0';
            }
            else if(c=='\n')
            {
                if(depth==0)
                {
                    int end=i>start && s[i-1]=='\r' ? i-1 : i;
                    string code=s[start..(comment<0 ? end : comment)].Trim();
                    if(code.Length>0) yield return new(start,end,code);
                    start=i+1;
                }
                comment=-1;
            }
            else if(comment>=0) continue;
            else if(c=='#') comment=i;
            else if(c is '"' or '\'')
            {
                quote=c;
                multi=i+2<s.Length && s[i+1]==c && s[i+2]==c;
                if(multi) i+=2;
            }
            else if(c is '[' or '{') depth++;
            else if(c is ']' or '}') { if(--depth<0) throw Unsupported(); }
        }
        if(depth!=0 || quote!='\0') throw Unsupported();
    }

    private static void TestSelection(TaskSound sound,string file)
    {
        const string classic="\uFEFF[desktop]\r\nnotifications-sound='classic' # retain\r\nnotifications-turn-mode='always'\r\n";
        const string muted="[desktop]\nnotifications-sound='none' # saved";
        var failure=new InvalidOperationException("Synthetic profile activation failure");
        void RollBack(string? initial,bool enabled,string selected)
        {
            byte[]? before=initial==null ? null : Utf8.GetBytes(initial);
            if(before==null) File.Delete(file); else File.WriteAllBytes(file,before);
            int calls=0;
            try
            {
                sound.WithSelection(enabled,()=>{
                    calls++;
                    if(sound.SelectedName!=selected) throw new InvalidDataException("Selection unavailable at commit");
                    throw failure;
                });
                throw new InvalidDataException("Commit failure was suppressed");
            }
            catch(InvalidOperationException ex) when(ReferenceEquals(ex,failure)) { }
            if(calls!=1 || (before==null ? File.Exists(file) : !before.AsSpan().SequenceEqual(File.ReadAllBytes(file))))
                throw new InvalidDataException("Incomplete sound rollback");
        }
        RollBack(null,false,"none");
        RollBack(null,true,"default");
        RollBack("",false,"none");
        RollBack("model='fixture'",false,"none");
        RollBack(classic,false,"none");
        RollBack("[desktop]\nnotifications-sound='default'\n",false,"none");
        RollBack(muted,true,"default");
        RollBack(muted,false,"none");
        File.WriteAllBytes(file,Utf8.GetBytes(classic));
        sound.Set(false);
        int count=0;
        sound.WithSelection(true,()=>{
            if(sound.SelectedName!="classic") throw new InvalidDataException("Lost previous choice");
            count++;
        });
        // A matching state must still activate the profile without reopening for writes.
        using(var readOnly=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read))
            sound.WithSelection(true,()=>count++);
        if(count!=2 || !Utf8.GetBytes(classic).AsSpan().SequenceEqual(File.ReadAllBytes(file)))
            throw new InvalidDataException("Same-state activation");
        foreach(bool absent in new[]{false,true})
        {
            if(absent) File.Delete(file);
            byte[]? concurrent=null;
            try
            {
                sound.WithSelection(false,()=>{
                    File.AppendAllText(file,"\n# unrelated edit during activation\n");
                    concurrent=File.ReadAllBytes(file);
                    throw failure;
                });
                throw new InvalidDataException("Expected rollback conflict");
            }
            catch(IOException) { }
            if(concurrent==null || !concurrent.AsSpan().SequenceEqual(File.ReadAllBytes(file)))
                throw new InvalidDataException("Concurrent edit was overwritten");
        }
        Console.WriteLine("PASS native sound selection, same-state activation, exact rollback and concurrent edits");
    }

    public static void Test()
    {
        var folder=Directory.CreateTempSubdirectory("BuddySound_");
        string file=Path.Combine(folder.FullName,"config.toml");
        var sound=new TaskSound(file);
        try
        {
            if(!sound.Enabled) throw new InvalidDataException("absent file");
            TestSelection(sound,file);
            foreach(string data in new[]{
                "", "model = 'test'", "model = 'test'\r\n", "[desktop]", "[desktop]\r\nx = 'on'\r\n",
                "[desktop]\nnotifications-sound=\"default\" # retain\nnotifications-turn-mode='always'\n",
                "\uFEFF# 메모\r\n [ desktop ] # other\r\n  'notifications-sound'  =  'classic'  # keep me  \r\n[other]\r\nnotifications-sound='none'",
                "prompt = '''\n[desktop]\nnotifications-sound='none'\n'''\n[desktop.other]\nvalues = [\n '#', # comment\n]\n"
            })
            {
                var original=Utf8.GetBytes(data);
                File.WriteAllBytes(file,original);
                if(!sound.Enabled) throw new InvalidDataException("initial selection");
                sound.Set(false);
                var muted=File.ReadAllBytes(file);
                sound.Set(false);
                if(sound.Enabled || !muted.AsSpan().SequenceEqual(File.ReadAllBytes(file)))
                    throw new InvalidDataException("mute / idempotence");
                new TaskSound(file).Set(true);
                if(!original.AsSpan().SequenceEqual(File.ReadAllBytes(file)))
                    throw new InvalidDataException("round trip");
            }
            File.WriteAllText(file,"[desktop]\nnotifications-sound='none'");
            sound.Set(true);
            if(sound.SelectedName!="default") throw new InvalidDataException("unmarked mute");
            foreach(string bad in new[]{
                "[desktop]\nnotifications-sound={file='custom'}",
                "[desktop]\nnotifications-sound='classic'\nnotifications-sound='default'",
                "[desktop.notifications-sound]\nx='test'",
                "desktop.notifications-sound=\"none\"",
                "prompt='''\n[desktop]\n"
            })
            {
                File.WriteAllText(file,bad);
                try
                {
                    sound.WithSelection(false,()=>throw new InvalidOperationException("unexpected activation"));
                    throw new InvalidOperationException("expected rejection");
                }
                catch(InvalidDataException) { }
                if(File.ReadAllText(file)!=bad) throw new InvalidDataException("modified unsupported input");
            }
        }
        finally { File.Delete(file); folder.Delete(); }
    }
}
