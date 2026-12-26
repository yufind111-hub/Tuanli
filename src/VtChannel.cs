using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Message = System.Collections.Generic.Dictionary<string, object>;

namespace Tuanli
{
    // Single-user Open-LLM-VTuber v1.2.1 client. A fresh connection per turn avoids
    // idle connections and stale audio after interruption. Resume only a history created by this role on this service.
    internal sealed class VtChannel : IDisposable
    {
        const int MaxMessage = 8 * 1024 * 1024;
        readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        readonly SemaphoreSlim gate = new SemaphoreSlim(1, 1);
        readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = MaxMessage, RecursionLimit = 24 };
        static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        string lastConfig, history;
        Uri lastEndpoint;

        internal void RestoreContext(ChatRecord record,ChatOptions options){
            if(options.Mode!=ChatMode.VTuber||record.VtHistory==""||!ChatProfile.ValidVt(options.Vt))return;
            var uri=new Uri(options.Vt);
            lastEndpoint=new Uri("ws://127.0.0.1:"+uri.Port+"/client-ws");
            lastConfig=record.VtConfig;history=record.VtHistory;
        }
        internal void SaveContext(ChatRecord record){
            if(history==null||String.IsNullOrEmpty(lastConfig)||lastConfig.Length>1024)return;
            record.VtHistory=history;record.VtConfig=lastConfig;
        }

        static VtChannel() { WebSocket.RegisterPrefixes(); }
        public void Dispose() { lifetime.Cancel(); }

        internal async Task AskAsync(string url, string text, Action<string,string,byte[]> segment, CancellationToken token)
        {
            Uri uri;
            if (url == null || url.Length > 96 ||
                !Regex.IsMatch(url, @"\Aws://(?:localhost|127\.0\.0\.1)(?::[0-9]{1,5})?/client-ws\z",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) ||
                !Uri.TryCreate(url, UriKind.Absolute, out uri) || uri.Port <= 0)
                throw new ArgumentException("请使用本机地址，例如 ws://127.0.0.1:12393/client-ws");
            if (string.IsNullOrWhiteSpace(text) || text.Length > 8192)
                throw new ArgumentException("请输入 1 到 8192 个字符。");
            if (segment == null) throw new ArgumentNullException("segment");

            // Pin localhost to IPv4 loopback even when hosts or DNS rules are customized.
            uri = new Uri("ws://127.0.0.1:" + uri.Port + "/client-ws");
            using (var stop = CancellationTokenSource.CreateLinkedTokenSource(token, lifetime.Token))
            {
                await gate.WaitAsync(stop.Token).ConfigureAwait(false);
                try
                {
                    stop.CancelAfter(15000);
                    var request = (HttpWebRequest)WebRequest.Create(uri);
                    request.AllowAutoRedirect = false;
                    request.Proxy = null;
                    using (var response = await Connect(request, stop.Token).ConfigureAwait(false))
                    using (var socket = Upgrade(request, response))
                    {
                        await Converse(socket, uri, text, segment, stop).ConfigureAwait(false);
                        using (var close = new CancellationTokenSource(750))
                        {
                            try { await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", close.Token).ConfigureAwait(false); }
                            catch (WebSocketException) { }
                            catch (OperationCanceledException) { }
                        }
                    }
                }
                catch (Exception e)
                {
                    token.ThrowIfCancellationRequested();
                    lifetime.Token.ThrowIfCancellationRequested();
                    if (stop.IsCancellationRequested) throw new TimeoutException("本机 VTuber 服务响应超时。");
                    if (e is InvalidDataException) throw;
                    if (e is WebException || e is WebSocketException || e is IOException)
                        throw new IOException("无法连接本机 VTuber 服务，请检查服务和端口。", e);
                    throw;
                }
                finally { gate.Release(); }
            }
        }

        // Framework ClientWebSocket follows HTTP redirects. Use the same framework
        // upgrade and framing APIs with redirection explicitly disabled.
        static async Task<HttpWebResponse> Connect(HttpWebRequest request, CancellationToken token)
        {
            using (token.Register(request.Abort))
                return (HttpWebResponse)await request.GetResponseAsync().ConfigureAwait(false);
        }

        static WebSocket Upgrade(HttpWebRequest request, HttpWebResponse response)
        {
            string nonce = request.Headers["Sec-WebSocket-Key"];
            using (var sha = SHA1.Create())
            {
                byte[] key = Encoding.ASCII.GetBytes(nonce + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11");
                if (response.StatusCode != HttpStatusCode.SwitchingProtocols || string.IsNullOrEmpty(nonce) ||
                    !string.Equals(response.Headers["Upgrade"], "websocket", StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(response.Headers["Connection"], "Upgrade", StringComparison.OrdinalIgnoreCase) ||
                    response.Headers["Sec-WebSocket-Accept"] != Convert.ToBase64String(sha.ComputeHash(key)))
                    throw new InvalidDataException("本机服务未接受 WebSocket 连接。");
            }
            return WebSocket.CreateClientWebSocket(response.GetResponseStream(), null, 16384, 4096,
                TimeSpan.FromSeconds(20), false, WebSocket.CreateClientBuffer(16384, 4096));
        }

        async Task Send(WebSocket socket, object message, CancellationToken token)
        {
            byte[] data = Utf8.GetBytes(json.Serialize(message));
            await socket.SendAsync(new ArraySegment<byte>(data), WebSocketMessageType.Text, true, token).ConfigureAwait(false);
        }

        static object Value(Message m, string key)
        {
            object v;
            return m != null && m.TryGetValue(key, out v) ? v : null;
        }

        static string Field(Message m, string key) { return Value(m, key) as string ?? ""; }

        async Task Converse(WebSocket socket, Uri endpoint, string text, Action<string,string,byte[]> segment,
                            CancellationTokenSource stop)
        {
            CancellationToken token = stop.Token;
            Task canceled = Task.Delay(Timeout.Infinite, token);
            var received = new StringBuilder();
            var buffer = new ArraySegment<byte>(new byte[16384]);
            int remaining = 32 * 1024 * 1024, count = 0;
            string config = null, expected = "set-model-and-conf";
            Message emotions = null;
            for (int index = 0; index < 512; ++index)
            {
                // Canceling ReceiveAsync would abort the socket before interrupt-signal.
                Task<byte[]> read = Read(socket, buffer);
                await Task.WhenAny(read, canceled).ConfigureAwait(false);
                if (token.IsCancellationRequested)
                {
                    if (expected == null)
                        using (var interrupt = new CancellationTokenSource(750))
                        {
                            await Send(socket, new { type = "interrupt-signal", text = received.ToString() },
                                interrupt.Token).ConfigureAwait(false);
                        }
                    socket.Abort();
                    try { await read.ConfigureAwait(false); } catch (Exception) { }
                    token.ThrowIfCancellationRequested();
                }
                byte[] payload = await read.ConfigureAwait(false);
                remaining -= payload.Length;
                if (remaining < 0) throw new InvalidDataException("本机 VTuber 回复过长。");
                Message m;
                try { m = json.DeserializeObject(Utf8.GetString(payload)) as Message; }
                catch (Exception ex) { throw new InvalidDataException("本机 VTuber 消息格式有误。", ex); }
                string type = Field(m, "type");
                if (type == "error") throw new InvalidDataException("本机 VTuber 生成回复失败，请查看服务日志。");
                var members = Value(m, "members") as object[];
                if (type == "group-update" && members != null && members.Length > 1)
                    throw new InvalidDataException("请使用单人 VTuber 会话。");
                if (expected != null)
                {
                    if (type != expected) continue;
                    if (type == "set-model-and-conf")
                    {
                        config = Field(m, "conf_uid");
                        emotions = Value(Value(m, "model_info") as Message, "emotionMap") as Message;
                        bool resume = history != null && lastEndpoint == endpoint && lastConfig == config && config.Length > 0;
                        expected = resume ? "history-data" : "new-history-created";
                        if (resume)
                            await Send(socket, new { type = "fetch-and-set-history", history_uid = history }, token).ConfigureAwait(false);
                        else
                            await Send(socket, new { type = "create-new-history" }, token).ConfigureAwait(false);
                    }
                    else
                    {
                        if (type == "new-history-created")
                        {
                            string id = Field(m, "history_uid");
                            if (!Regex.IsMatch(id, @"\A[a-zA-Z0-9_-]{1,128}\z"))
                                throw new InvalidDataException("本机 VTuber 无法创建会话。");
                            lastConfig = config;
                            lastEndpoint = endpoint;
                            history = id;
                        }
                        expected = null;
                        stop.CancelAfter(120000);
                        await Send(socket, new { type = "text-input", text = text }, token).ConfigureAwait(false);
                    }
                    continue;
                }
                if (type == "audio" && !object.Equals(Value(m, "forwarded"), true))
                {
                    var display = Value(m, "display_text") as Message;
                    string part = display == null ? Field(m, "display_text") : Field(display, "text");
                    if (string.IsNullOrWhiteSpace(part)) continue;
                    if (received.Length + part.Length > 32768 || ++count > 128)
                        throw new InvalidDataException("本机 VTuber 回复过长。");
                    byte[] wave = Wave(Field(m, "audio"));
                    token.ThrowIfCancellationRequested();
                    segment(part, Emotion(Value(m, "actions") as Message, emotions), wave);
                    received.Append(part);
                    if (wave != null && !token.IsCancellationRequested)
                        await Send(socket, new { type = "audio-play-start", display_text = new { text = part } }, token).ConfigureAwait(false);
                }
                else if (type == "backend-synth-complete")
                {
                    // v1.2.1 can signal twice, installing its waiter only after the second.
                    await Send(socket, new { type = "frontend-playback-complete" }, token).ConfigureAwait(false);
                }
                else if (type == "control" && Field(m, "text") == "conversation-chain-end")
                {
                    if (count == 0) throw new InvalidDataException("本机 VTuber 没有返回文字。");
                    return;
                }
            }
            throw new InvalidDataException("本机 VTuber 消息过多。");
        }

        static async Task<byte[]> Read(WebSocket socket, ArraySegment<byte> buffer)
        {
            using (var stream = new MemoryStream())
            {
                while (true)
                {
                    var frame = await socket.ReceiveAsync(buffer, CancellationToken.None).ConfigureAwait(false);
                    if (frame.MessageType == WebSocketMessageType.Close) throw new IOException();
                    if (frame.MessageType != WebSocketMessageType.Text || stream.Length + frame.Count > MaxMessage)
                        throw new InvalidDataException("本机 VTuber 消息格式或大小不符合限制。");
                    stream.Write(buffer.Array, 0, frame.Count);
                    if (frame.EndOfMessage) return stream.ToArray();
                }
            }
        }

        static string Emotion(Message actions, Message map)
        {
            var values = Value(actions, "expressions") as object[];
            if (values == null || values.Length == 0) return "";
            object id = values[0];
            string label = id as string;
            if (map != null)
                foreach (var item in map)
                    if (object.Equals(item.Value, id)) { label = item.Key; break; }
            return label != null && Regex.IsMatch(label, @"\A[\p{L}_-]{1,32}\z") ? label.ToLowerInvariant() : "";
        }

        // pydub exports a canonical PCM WAV. Bad audio must not suppress the subtitle.
        static byte[] Wave(string data)
        {
            if (data.Length < 60 || data.Length > MaxMessage) return null;
            byte[] b;
            try { b = Convert.FromBase64String(data); } catch (FormatException) { return null; }
            if (b.Length < 45 || Encoding.ASCII.GetString(b, 0, 4) != "RIFF" ||
                BitConverter.ToInt32(b, 4) != b.Length - 8 || Encoding.ASCII.GetString(b, 8, 8) != "WAVEfmt " ||
                BitConverter.ToInt32(b, 16) != 16 || BitConverter.ToInt16(b, 20) != 1 ||
                Encoding.ASCII.GetString(b, 36, 4) != "data" || BitConverter.ToInt32(b, 40) != b.Length - 44) return null;
            int channels = BitConverter.ToInt16(b, 22), rate = BitConverter.ToInt32(b, 24);
            int bits = BitConverter.ToInt16(b, 34), block = channels * bits / 8;
            if (channels < 1 || channels > 2 || rate < 8000 || rate > 96000 ||
                (bits != 8 && bits != 16 && bits != 24 && bits != 32) || BitConverter.ToInt16(b, 32) != block ||
                BitConverter.ToInt32(b, 28) != rate * block || (b.Length - 44) % block != 0 ||
                (b.Length - 44) > 90 * rate * block) return null;
            return b;
        }
    }
}
