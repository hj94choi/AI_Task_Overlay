using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Codex_Buddy;

// One client and one browser, connected by inherited anonymous pipes only.
// No TCP port, discovery of existing browsers, logs or externally supplied commands.
internal sealed class BrowserPipe : IDisposable
{
    private readonly Stream reader,writer;
    private readonly BlockingCollection<byte[]> frames=new(96);
    private int serial;
    private volatile bool closed;
    private Task writing=Task.CompletedTask;
    private const int Maximum=2*1024*1024;

    internal BrowserPipe(Stream reader,Stream writer)
    {
        this.reader=reader;
        this.writer=writer;
        new Thread(Receive){IsBackground=true,Name="Buddy browser replies"}.Start();
    }
    private void Receive()
    {
        try
        {
            byte[] block=new byte[16384];
            using var pending=new MemoryStream();
            while(!closed)
            {
                int n=reader.Read(block,0,block.Length);
                if(n==0)break;
                int start=0;
                for(int i=0;i<n;i++)
                {
                    if(block[i]!=0)continue;
                    pending.Write(block,start,i-start);
                    if(pending.Length>Maximum || !frames.TryAdd(pending.ToArray()))return;
                    pending.SetLength(0);
                    start=i+1;
                }
                pending.Write(block,start,n-start);
                if(pending.Length>Maximum)return;
            }
        }
        catch(Exception ex) when(ex is IOException or ObjectDisposedException or InvalidOperationException){}
        finally{frames.CompleteAdding();}
    }

    internal JsonDocument Call(string method,object args,string? session=null)
    {
        int id=++serial;
        byte[] packet=session==null
            ?JsonSerializer.SerializeToUtf8Bytes(new{id,method,@params=args})
            :JsonSerializer.SerializeToUtf8Bytes(new{id,method,@params=args,sessionId=session});
        // A stalled browser can block even a small synchronous pipe write.
        // Retain just one pending writer. Never interleave or replay a packet.
        if(!writing.IsCompleted)throw new TimeoutException();
        writing.GetAwaiter().GetResult();
        long deadline=Environment.TickCount64+4500;
        writing=Task.Run(()=>
        {
            writer.Write(packet,0,packet.Length);
            writer.WriteByte(0);
            writer.Flush();
        });
        writing.WaitAsync(TimeSpan.FromMilliseconds(4500)).GetAwaiter().GetResult();
        while(!closed)
        {
            int left=(int)(deadline-Environment.TickCount64);
            if(left<=0 || !frames.TryTake(out var bytes,left))
            {
                if(frames.IsCompleted)throw new EndOfStreamException();
                throw new TimeoutException();
            }
            var response=JsonDocument.Parse(bytes);
            var data=response.RootElement;
            if(data.TryGetProperty("id",out var ack) && ack.TryGetInt32(out int value) && value==id)
            {
                if(data.TryGetProperty("result",out _))return response;
                response.Dispose();
                // Navigation can invalidate a frame or isolated JavaScript context.
                throw new InvalidOperationException("Browser page changed.");
            }
            response.Dispose();
        }
        throw new EndOfStreamException();
    }
    public void Dispose()=>closed=true;
}
