using System.Net.Sockets;

namespace BeatRecorder.Util;

/// <summary>
/// One-off connection checks for the setup wizard, independent of the running handlers
/// </summary>
internal static class ConnectionTester
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    private static async Task<bool> CanConnect(string host, int port)
    {
        try
        {
            using TcpClient client = new();
            var connect = client.ConnectAsync(host, port);

            if (await Task.WhenAny(connect, Task.Delay(Timeout)) != connect)
                return false;

            await connect;
            return client.Connected;
        }
        catch (Exception)
        {
            return false;
        }
    }

    internal static async Task<(bool Ok, string Message)> TestBeatSaber(string host, string port)
    {
        if (!int.TryParse(port, out var number))
            return (false, "The port isn't a number.");

        return await CanConnect(host, number)
            ? (true, "Found the mod.")
            : (false, "Nothing is listening there. Is Beat Saber running with the mod installed?");
    }

    internal static async Task<(bool Ok, string Message)> TestObs(string host, string modernPort, string legacyPort, string password)
    {
        if (!int.TryParse(modernPort, out var modern) || !int.TryParse(legacyPort, out var legacy))
            return (false, "A port isn't a number.");

        try
        {
            using CancellationTokenSource cts = new(Timeout);
            using ClientWebSocket socket = new();

            await socket.ConnectAsync(new Uri($"ws://{host}:{modern}"), cts.Token);

            var hello = JObject.Parse(await Receive(socket, cts.Token));
            var authentication = hello["d"]?["authentication"];

            JObject identify = new() { ["rpcVersion"] = 1 };

            if (authentication is not null)
            {
                if (string.IsNullOrWhiteSpace(password))
                    return (false, "OBS needs a password.");

                var secret = (password + (string)authentication["salt"]).HashEncode();
                identify["authentication"] = (secret + (string)authentication["challenge"]).HashEncode();
            }

            await Send(socket, new JObject { ["op"] = 1, ["d"] = identify }.ToString(Formatting.None), cts.Token);

            // A wrong password makes OBS close the socket instead of answering
            return (int)JObject.Parse(await Receive(socket, cts.Token))["op"] == 2
                ? (true, "Connected to OBS.")
                : (false, "OBS didn't accept the login.");
        }
        catch (Exception ex)
        {
            // The socket opened but OBS hung up afterwards: it rejected the login
            if (ex is WebSocketException && await CanConnect(host, modern))
                return (false, "OBS closed the connection. Is the password right?");

            return await CanConnect(host, legacy)
                ? (true, "Found OBS with the old websocket (v4). It works, but v5 is recommended.")
                : (false, "Couldn't reach OBS. Is it running with the websocket server enabled (Tools > WebSocket Server Settings)?");
        }
    }

    private static async Task<string> Receive(ClientWebSocket socket, CancellationToken token)
    {
        var buffer = new byte[16 * 1024];
        using MemoryStream stream = new();

        WebSocketReceiveResult result;
        do
        {
            result = await socket.ReceiveAsync(buffer, token);

            if (result.MessageType == WebSocketMessageType.Close)
                throw new WebSocketException("Closed by OBS");

            stream.Write(buffer, 0, result.Count);
        }
        while (!result.EndOfMessage);

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static Task Send(ClientWebSocket socket, string text, CancellationToken token)
        => socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, token);
}
