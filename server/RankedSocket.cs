using System.Net.WebSockets;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;

namespace Prismfront;

internal static class RankedSocket
{
    public static async Task Handle(HttpContext context, RankedLobby lobby, IHostApplicationLifetime lifetime)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }
        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, lifetime.ApplicationStopping);
        var outbox = Channel.CreateBounded<byte[]>(16);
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
            byte[] buffer = new byte[4096];
            if (await Read(socket, buffer, stop.Token) is not { } hello) return;
            player = lobby.Login(hello, Send);
            if (player == null)
            {
                // Godot discards queued frames on close. Let it read the rejection
                // and hang up before closing our end of the socket.
                stop.CancelAfter(TimeSpan.FromSeconds(2));
                await socket.ReceiveAsync(buffer.AsMemory(), stop.Token);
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
