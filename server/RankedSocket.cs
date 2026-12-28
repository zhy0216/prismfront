using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;

namespace Prismfront;

internal static class RankedSocket
{
    public static async Task Handle(HttpContext context, RankedLobby lobby, EmailCodes codes,
        IConfiguration config, IHostApplicationLifetime lifetime)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }
        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, lifetime.ApplicationStopping);
        var outbox = Channel.CreateBounded<byte[]>(16);
        byte[] buffer = new byte[4096];
        async Task WaitForClose()
        {
            // Godot discards queued frames on close. Let it read the final packet first.
            stop.CancelAfter(TimeSpan.FromSeconds(2));
            await socket.ReceiveAsync(buffer.AsMemory(), stop.Token);
        }
        void Send(JsonObject packet)
        {
            if (!outbox.Writer.TryWrite(JsonSerializer.SerializeToUtf8Bytes(packet))) stop.Cancel();
        }
        async Task Write()
        {
            try
            {
                await foreach (var bytes in outbox.Reader.ReadAllAsync(stop.Token))
                    await socket.SendAsync(bytes, WebSocketMessageType.Text, true, stop.Token);
                if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                    await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", stop.Token);
            }
            catch (Exception ex) when (ex is OperationCanceledException or WebSocketException or IOException)
            {
                stop.Cancel();
            }
        }

        var writer = Write();
        RankedLobby.Player? player = null;
        try
        {
            stop.CancelAfter(TimeSpan.FromSeconds(8));
            if (await Read(socket, buffer, stop.Token) is not { } hello) return;
            if (hello["version"] is not JsonValue v || !v.TryGetValue<int>(out var version)
                || version != RankedProtocol.Version || RankedProtocol.Text(hello["bundle"]) != GameMatch.BundleId)
                Send(new() { ["error"] = "协议或卡组版本不匹配，请更新游戏" });
            else if (RankedProtocol.Text(hello["cmd"]) == "emailCode")
            {
                stop.CancelAfter(TimeSpan.FromSeconds(12));
                string? source = EmailSource(context, config["PRISMFRONT_PROXY_SECRET"]);
                if (source == null) Send(new() { ["error"] = "请通过指定的服务器地址获取验证码" });
                else
                {
                    var result = await codes.IssueAsync(RankedProtocol.Text(hello["email"]) ?? "", source, stop.Token);
                    Send(new() { ["challenge"] = result.Challenge, ["error"] = result.Error });
                }
            }
            else if (RankedProtocol.Text(hello["cmd"]) == "emailVerify")
                Send(lobby.VerifyEmail(hello, codes));
            else if (RankedProtocol.Text(hello["cmd"]) == "deckSync")
                Send(lobby.SyncDecks(hello));
            else if (RankedProtocol.Text(hello["cmd"]) == "storySync")
                Send(lobby.SyncStory(hello));
            else player = lobby.Login(hello, Send);
            if (player == null)
            {
                await WaitForClose();
                return;
            }
            stop.CancelAfter(Timeout.Infinite);
            long start = Environment.TickCount64;
            int count = 0;
            while (await Read(socket, buffer, stop.Token) is { } message)
            {
                if (Environment.TickCount64 - start >= 1000)
                {
                    start = Environment.TickCount64;
                    count = 0;
                }
                if (++count > 32) break;
                lobby.Receive(player, message);
                if (player.LoggedOut)
                {
                    await WaitForClose();
                    break;
                }
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or WebSocketException or IOException or JsonException)
        {
            // A malformed frame or a dropped connection only closes its own seat.
        }
        finally
        {
            if (player != null) lobby.Leave(player);
            outbox.Writer.TryComplete();
            stop.CancelAfter(TimeSpan.FromSeconds(2));
            await writer;
        }
    }

    // Direct installations rate-limit the peer. Only trust forwarded client IPs
    // when the Worker authenticates itself to the public origin.
    private static string? EmailSource(HttpContext context, string? secret)
    {
        if (string.IsNullOrWhiteSpace(secret)) return context.Connection.RemoteIpAddress?.ToString();
        var headers = context.Request.Headers;
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(secret),
                Encoding.UTF8.GetBytes(headers["X-Prismfront-Proxy"].ToString()))) return null;
        return IPAddress.TryParse(headers["X-Prismfront-IP"].ToString(), out var address) ? address.ToString() : null;
    }

    private static async Task<JsonObject?> Read(WebSocket socket, byte[] buffer, CancellationToken token)
    {
        int offset = 0;
        for (int fragment = 0; fragment < 32 && offset < buffer.Length; fragment++)
        {
            var frame = await socket.ReceiveAsync(buffer.AsMemory(offset), token);
            if (frame.MessageType != WebSocketMessageType.Text) return null;
            offset += frame.Count;
            if (frame.EndOfMessage) return RankedProtocol.Parse(buffer.AsSpan(0, offset));
        }
        return null;
    }
}
