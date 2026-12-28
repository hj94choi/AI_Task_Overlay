using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Codex_Buddy;

// A visible, user-requested window in an app-owned profile. Never attach to a
// running personal browser. The worker holds both pipe ends for the window's
// lifetime because Chromium can close its own window when this channel ends.
internal sealed class BrowserProcess : IDisposable
{
    private readonly SafeProcessHandle process;
    public int Pid { get; }
    public Stream Reader { get; }
    public Stream Writer { get; }
    public bool HasExited => process.IsClosed || WaitForSingleObject(process,0)!=258;

    private BrowserProcess(SafeProcessHandle handle,int pid,Stream reader,Stream writer)
    {
        process=handle;
        Pid=pid;
        Reader=reader;
        Writer=writer;
    }

    public void Dispose()
    {
        try { Writer.Dispose(); }
        finally
        {
            try { Reader.Dispose(); }
            finally { process.Dispose(); }
        }
    }

    private const string ChatGpt="https://chatgpt.com/";
    private const string Gemini="https://gemini.google.com/";
    private const string Claude="https://claude.ai/";
    private static IOException Unavailable() => new("Dedicated browser profile unavailable.");

    private static void CheckPath(string path,bool create=false)
    {
        if(!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\",StringComparison.Ordinal))
            throw Unavailable();
        string current=Path.GetPathRoot(path)!;
        if(new DriveInfo(current).DriveType!=DriveType.Fixed) throw Unavailable();
        foreach(string part in path[current.Length..].Split(Path.DirectorySeparatorChar))
        {
            current=Path.Combine(current,part);
            if(create && !Directory.Exists(current)) Directory.CreateDirectory(current);
            if((File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0) throw Unavailable();
        }
    }

    private static bool PolicyAllows(string engine)
    {
        // UserDataDir policy overrides even an explicit command-line profile.
        // Refuse that configuration rather than risk opening an existing profile.
        string policy=engine=="chrome" ? @"SOFTWARE\Policies\Google\Chrome" : @"SOFTWARE\Policies\Microsoft\Edge";
        foreach(var hive in new[]{RegistryHive.LocalMachine,RegistryHive.CurrentUser})
        foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32})
        {
            using var registry=RegistryKey.OpenBaseKey(hive,view);
            using var key=registry.OpenSubKey(policy,false);
            if(key==null) continue;
            if(key.GetValueNames().Contains("UserDataDir",StringComparer.OrdinalIgnoreCase)) return false;
            if(key.GetValue("RemoteDebuggingAllowed") is object allowed && !allowed.Equals(1)) return false;
        }
        return true;
    }

    private static string? Executable(string engine,string? requested=null)
    {
        if(engine is not ("chrome" or "edge")) return null;
        string tail=engine=="chrome" ? @"Google\Chrome\Application\chrome.exe" :
                                      @"Microsoft\Edge\Application\msedge.exe";
        foreach(var id in new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86})
        {
            string directory=Environment.GetFolderPath(id);
            if(string.IsNullOrEmpty(directory)) continue;
            string file=Path.Combine(directory,tail);
            if(requested!=null && !string.Equals(requested,file,StringComparison.OrdinalIgnoreCase)) continue;
            if(!File.Exists(file)) continue;
            CheckPath(file);
            if(PolicyAllows(engine)) return file;
        }
        return null;
    }

    public static bool Available(string engine)
    {
        try { return Executable(engine)!=null; }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        { return false; }
    }

    public static BrowserProcess Start(string engine,string site)
    {
        string url=site switch {
            "chatgpt"=>ChatGpt, "gemini"=>Gemini, "claude"=>Claude, _=>throw new ArgumentOutOfRangeException(nameof(site))
        };
        string exe=Executable(engine) ?? throw Unavailable();
        string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if(!Path.IsPathFullyQualified(local)) throw Unavailable();
        string root=Path.Combine(local,"Codex_Buddy","WebProfiles",engine=="chrome"?"Chrome":"Edge");
        return Launch(exe,root,url);
    }

    private static void EnsureProfile(string root,string engine)
    {
        CheckPath(root,true);
        string marker=Path.Combine(root,".buddy-profile");
        byte[] expected=Encoding.ASCII.GetBytes("Codex_Buddy/v1/"+engine);
        if(!File.Exists(marker))
        {
            if(Directory.EnumerateFileSystemEntries(root).Any()) throw Unavailable();
            using var created=new FileStream(marker,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            created.Write(expected);
            created.Flush(true);
        }
        foreach(var item in new DirectoryInfo(root).EnumerateFileSystemInfos())
            if((item.Attributes&FileAttributes.ReparsePoint)!=0) throw Unavailable();
        using var input=File.OpenRead(marker);
        if(input.Length!=expected.Length) throw Unavailable();
        var actual=new byte[expected.Length];
        input.ReadExactly(actual);
        if(!actual.AsSpan().SequenceEqual(expected)) throw Unavailable();
    }

    private static string Quote(string value)
    {
        if(value.IndexOfAny(['"','\0','\r','\n'])>=0) throw Unavailable();
        // Escape any trailing backslashes before the closing Windows quote.
        return "\""+value+new string('\\',value.Length-value.TrimEnd('\\').Length)+"\"";
    }

    // No command-line entry accepts an executable, URL or profile path.
    // about:blank is reserved for the isolated offline integration fixture.
    private static BrowserProcess Launch(string exe,string root,string url)
    {
        if(url is not (ChatGpt or Gemini or Claude or "about:blank") || !Path.IsPathFullyQualified(root))
            throw Unavailable();
        string engine=Path.GetFileName(exe).Equals("chrome.exe",StringComparison.OrdinalIgnoreCase)?"chrome":"edge";
        exe=Executable(engine,exe) ?? throw Unavailable();
        root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        EnsureProfile(root,engine);

        var reader=new AnonymousPipeServerStream(PipeDirection.In,HandleInheritability.Inheritable);
        AnonymousPipeServerStream? writer=null;
        SafeProcessHandle? process=null;
        try
        {
            writer=new AnonymousPipeServerStream(PipeDirection.Out,HandleInheritability.Inheritable);
            int pid;
            try
            {
                // From Chromium's perspective input is the client's read end
                // of our writer. Explicit Windows handle values are uint32.
                nint input=writer.ClientSafePipeHandle.DangerousGetHandle();
                nint output=reader.ClientSafePipeHandle.DangerousGetHandle();
                static string Number(nint h)=>unchecked((uint)h).ToString(CultureInfo.InvariantCulture);
                string command=Quote(exe)+" "+Quote("--user-data-dir="+root)+
                    " --no-first-run --no-default-browser-check --disable-background-mode"+
                    " --remote-debugging-pipe --remote-debugging-io-pipes="+Number(input)+","+Number(output)+
                    " "+Quote(url);
                process=Spawn(exe,command,input,output,out pid);
            }
            finally
            {
                writer.DisposeLocalCopyOfClientHandle();
                reader.DisposeLocalCopyOfClientHandle();
            }
            return new BrowserProcess(process,pid,reader,writer);
        }
        catch
        {
            process?.Dispose();
            writer?.Dispose();
            reader.Dispose();
            throw;
        }
    }

    private static SafeProcessHandle Spawn(string exe,string command,nint input,nint output,out int pid)
    {
        const uint ExtendedStartupInfoPresent=0x80000;
        const nuint HandleList=0x20002; // PROC_THREAD_ATTRIBUTE_HANDLE_LIST
        nuint bytes=0;
        if(InitializeProcThreadAttributeList(0,1,0,ref bytes) || Marshal.GetLastWin32Error()!=122 || bytes==0)
            throw new Win32Exception(Marshal.GetLastWin32Error());
        nint list=Marshal.AllocHGlobal(checked((nint)bytes)), handles=0;
        bool initialized=false;
        try
        {
            if(!InitializeProcThreadAttributeList(list,1,0,ref bytes))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            initialized=true;
            handles=Marshal.AllocHGlobal(2*IntPtr.Size);
            Marshal.WriteIntPtr(handles,input);
            Marshal.WriteIntPtr(handles,IntPtr.Size,output);
            if(!UpdateProcThreadAttribute(list,0,HandleList,handles,(nuint)(2*IntPtr.Size),0,0))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            var startup=new StartupInfoEx { Size=(uint)Marshal.SizeOf<StartupInfoEx>(), Attributes=list,
                Flags=1, ShowWindow=1 }; // STARTF_USESHOWWINDOW, SW_SHOWNORMAL
            if(!CreateProcessW(exe,new StringBuilder(command),0,0,true,ExtendedStartupInfoPresent,
                               0,Path.GetDirectoryName(exe)!,ref startup,out var info))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            CloseHandle(info.Thread);
            pid=info.Pid;
            return new SafeProcessHandle(info.Process,true);
        }
        finally
        {
            if(initialized) DeleteProcThreadAttributeList(list);
            Marshal.FreeHGlobal(handles);
            Marshal.FreeHGlobal(list);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct StartupInfoEx
    {
        public uint Size;
        public nint Reserved,Desktop,Title;
        public uint X,Y,Width,Height,CharsX,CharsY,Fill,Flags;
        public ushort ShowWindow,ReservedBytes;
        public nint ReservedData,StdIn,StdOut,StdErr,Attributes;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInfo { public nint Process,Thread; public int Pid,ThreadId; }

    [DllImport("kernel32.dll",SetLastError=true)]
    private static extern bool InitializeProcThreadAttributeList(nint list,uint count,uint flags,ref nuint bytes);
    [DllImport("kernel32.dll",SetLastError=true)]
    private static extern bool UpdateProcThreadAttribute(nint list,uint flags,nuint attribute,nint value,
                                                         nuint bytes,nint previous,nint returned);
    [DllImport("kernel32.dll")] private static extern void DeleteProcThreadAttributeList(nint list);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
    private static extern bool CreateProcessW(string application,StringBuilder command,nint processSecurity,
        nint threadSecurity,bool inherit,uint flags,nint environment,string folder,ref StartupInfoEx startup,
        out ProcessInfo info);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(nint handle);
    [DllImport("kernel32.dll")] private static extern uint WaitForSingleObject(SafeProcessHandle handle,uint timeout);
}
