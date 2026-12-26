using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Tuanli;

internal static class VtTests
{
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
    static readonly CancellationTokenSource Deadline = new CancellationTokenSource(20000);
    static readonly string[] Warnings = { "start-mic", "mic-audio-end", "ignore" };
    static void Check(bool ok, string msg) { if (!ok) throw new Exception(msg); }
    static void Frame(BinaryWriter writer, byte code, byte[] b, int offset, int count)
    {
        writer.Write(code);
        if (count < 126) writer.Write((byte)count);
        else
        {
            writer.Write((byte)126);
            writer.Write((byte)(count >> 8));
            writer.Write((byte)count);
        }
        writer.Write(b, offset, count);
    }

    static void Send(Stream ws, object message)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(Json.Serialize(message));
        // Split every message across frames, including the base64 and Unicode payloads.
        int mid = bytes.Length / 2;
        var writer = new BinaryWriter(ws);
        Frame(writer, 1, bytes, 0, mid);
        Frame(writer, 128, bytes, mid, bytes.Length-mid);
    }

    static Dictionary<string,object> Expect(Stream ws, string type)
    {
        var reader = new BinaryReader(ws);
        Check(reader.ReadByte() == 129, "Expected text frame " + type);
        int length = reader.ReadByte();
        Check(length >= 128 && length < 254, "Expected short masked frame");
        byte[] mask = reader.ReadBytes(4), bytes = reader.ReadBytes(length-128);
        for (int i=0; i<bytes.Length; ++i) bytes[i] ^= mask[i % 4];
        var msg = Json.Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(bytes));
        Check((string)msg["type"] == type, "Expected " + type + " but got " + msg["type"]);
        return msg;
    }

    static byte[] Wave()
    {
        using (var ms = new MemoryStream())
        using (var writer = new BinaryWriter(ms))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36+32000);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(16000);
            writer.Write(32000);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(32000);
            writer.Write(new byte[32000]);
            return ms.ToArray();
        }
    }

    static void Respond(TcpListener server, int turn)
    {
        var next = server.AcceptTcpClientAsync();
        next.Wait(Deadline.Token);
        using (var peer = next.Result)
        using (var ws = peer.GetStream())
        {
            peer.NoDelay = true;
            ws.ReadTimeout = ws.WriteTimeout = 5000;
            var lines = new StreamReader(ws, Encoding.ASCII);
            Check(lines.ReadLine() == "GET /client-ws HTTP/1.1", "Request path");
            string key = "", line;
            while (!string.IsNullOrEmpty(line = lines.ReadLine()))
                if (line.StartsWith("Sec-WebSocket-Key:", StringComparison.OrdinalIgnoreCase)) key = line.Substring(18).Trim();
            Check(key.Length == 24, "Missing nonce");
            string response;
            using (var sha = SHA1.Create())
                response = Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(key+"258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
            byte[] header = Encoding.ASCII.GetBytes(turn == 5 ?
                "HTTP/1.1 302 Found\r\nLocation: http://"+server.LocalEndpoint+"/client-ws\r\nContent-Length: 0\r\n\r\n" :
                "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: "+response+"\r\n\r\n");
            ws.Write(header, 0, header.Length);
            if (turn == 5) return;
            Send(ws, new { type="full-text", text="Connection established" });
            Send(ws, new { type="set-model-and-conf", conf_uid=turn < 2 ? "a" : "b",
                model_info=new { emotionMap=new { joy=3, anger=2 } } });
            foreach (string flag in Warnings) Send(ws, new { type="control", text=flag });
            if (turn == 0 || turn == 2)
            {
                Check(Expect(ws, "create-new-history").Count == 1, "No role override");
                Send(ws, new { type="new-history-created", history_uid="test_" + turn });
            }
            else
            {
                var msg = Expect(ws, "fetch-and-set-history");
                Check((string)msg["history_uid"] == (turn == 1 ? "test_0" : "test_2"), "Isolated history");
                Send(ws, new { type="history-data", messages=new[] { new { text="old" } } });
            }
            var input = Expect(ws, "text-input");
            Check(input.Count == 2 && (string)input["text"] == "你好 " + turn, "Only typed text");
            Send(ws, new { type="control", text="conversation-chain-start" });
            Send(ws, new { type="full-text", text="Thinking..." });
            if (turn == 3)
            {
                Send(ws, new { type="error", message="PRIVATE" });
                return;
            }
            if (turn == 4)
            {
                Send(ws, new { type="audio", display_text=new { text=new string('x', 32769) } });
                return;
            }
            Send(ws, new { type="audio", display_text=new { text="你好呀" }, audio=(string)null,
                actions=new { expressions=new[]{3}, pictures=new[]{"ignore"} } });
            if (turn == 1)
            {
                Check((string)Expect(ws, "interrupt-signal")["text"] == "你好呀", "Partial transcript");
                return;
            }
            Send(ws, new { type="audio", display_text=new { text="嗯" }, audio=Convert.ToBase64String(Wave()),
                actions=new { expressions=new[]{"surprise"} } });
            Expect(ws, "audio-play-start");
            Send(ws, new { type="audio", display_text=new { text="！" }, audio=Convert.ToBase64String(new byte[256]),
                actions=new { expressions=new[]{"../bad"} } });
            for (int i=0; i<2; ++i)
            {
                Send(ws, new { type="backend-synth-complete" });
                Expect(ws, "frontend-playback-complete");
            }
            Send(ws, new { type="force-new-message" });
            Send(ws, new { type="control", text="conversation-chain-end" });
        }
    }

    static int Main()
    {
        try { return Run(); }
        catch (Exception ex)
        {
            for (; ex != null; ex=ex.InnerException)
                Console.Error.WriteLine(ex.GetType().Name+" "+ex.Message+" "+ex.StackTrace);
            return 1;
        }
    }

    static int Run()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using (var channel = new VtChannel())
        {
            string url = "ws://localhost:" + port + "/client-ws";
            foreach (string bad in new[] { "wss://localhost/client-ws", "ws://other.invalid/client-ws",
                     "ws://localhost@other.invalid/client-ws", url+"?x=1", "ws://127.0.0.2/client-ws" })
            {
                try { channel.AskAsync(bad, "x", delegate {}, Deadline.Token).GetAwaiter().GetResult(); return 1; }
                catch (ArgumentException) { }
            }
            for (int i=0; i<6; ++i)
            using (var stop = CancellationTokenSource.CreateLinkedTokenSource(Deadline.Token))
            {
                int turn = i;
                var server = Task.Run(() => {
                    try { Respond(listener, turn); }
                    catch (Exception e) { Console.Error.WriteLine(e.Message + " " + e.StackTrace); throw; }
                });
                var received = new List<string>();
                try
                {
                    channel.AskAsync(url, "你好 " + turn, (text, emotion, audio) => {
                        received.Add(text + "/" + emotion + "/" + (audio == null ? 0 : audio.Length));
                        if (turn == 1) stop.Cancel();
                    }, stop.Token).GetAwaiter().GetResult();
                    Check(turn == 0 || turn == 2, "Unexpected success");
                    Check(string.Join("|", received) == "你好呀/joy/0|嗯/surprise/32044|！//0", "Segment validation");
                }
                catch (OperationCanceledException) { Check(turn == 1 && received.Count == 1, "Cancellation"); }
                catch (InvalidDataException e) { Check(turn >= 3 && !e.Message.Contains("PRIVATE") && received.Count == 0, "Safe errors"); }
                server.GetAwaiter().GetResult();
            }
            listener.Stop();
        }
        Console.WriteLine("VtTests OK: loopback, history, isolation, segments, WAV, acknowledgements, interrupt, limits, redirect");
        return 0;
    }
}
