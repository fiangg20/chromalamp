using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace Chromalamp;

internal sealed class PilotState
{
    public bool State { get; init; }
    public int? Dimming { get; init; }
    public int? SceneId { get; init; }
    public int? Temp { get; init; }
    public int? R { get; init; }
    public int? G { get; init; }
    public int? B { get; init; }
    public string Mac { get; init; } = "";

    public string Describe()
    {
        string power = State ? "on" : "off";
        string dim = Dimming.HasValue ? $", {Dimming}% brightness" : "";
        string look = "";
        if (SceneId.HasValue && SceneId.Value > 0) look = $", scene {SceneId}";
        else if (Temp.HasValue && Temp.Value > 0) look = $", {Temp}K white";
        else if (R.HasValue && G.HasValue && B.HasValue) look = $", rgb({R}, {G}, {B})";
        return power + dim + look;
    }

    public static PilotState FromJson(JsonElement result)
    {
        return new PilotState
        {
            State = result.TryGetProperty("state", out var st) && st.ValueKind == JsonValueKind.True,
            Dimming = ReadInt(result, "dimming"),
            SceneId = ReadInt(result, "sceneId"),
            Temp = ReadInt(result, "temp"),
            R = ReadInt(result, "r"),
            G = ReadInt(result, "g"),
            B = ReadInt(result, "b"),
            Mac = result.TryGetProperty("mac", out var mac) && mac.ValueKind == JsonValueKind.String ? mac.GetString() ?? "" : ""
        };
    }

    private static int? ReadInt(JsonElement element, string name)
    {
        if (element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number))
        {
            return number;
        }
        return null;
    }
}

internal sealed class DiscoveredLamp
{
    public string Ip { get; init; } = "";
    public string Mac { get; init; } = "";
}

internal sealed class LampClient : IDisposable
{
    private readonly Settings settings;
    private readonly object gate = new();
    private UdpClient? udp;
    private IPEndPoint? endpoint;
    private CancellationTokenSource? cts;
    private long lastSendStamp;
    private bool sendFailing;

    public long LastReplyTick { get; private set; }
    public int LatencyMs { get; private set; } = -1;
    public PilotState? LastPilot { get; private set; }

    public event Action<PilotState>? PilotReceived;
    public event Action? Replied;
    public event Action<string>? Rejected;

    public LampClient(Settings settings)
    {
        this.settings = settings;
    }

    public bool IsOnline(int windowMs)
    {
        long last = LastReplyTick;
        return last > 0 && Environment.TickCount64 - last < windowMs;
    }

    public void Reconfigure()
    {
        lock (gate)
        {
            CloseSocket();
            LastReplyTick = 0;
            LastPilot = null;
            LatencyMs = -1;

            if (!IPAddress.TryParse(settings.LampIp.Trim(), out var ip))
            {
                endpoint = null;
                Log.Error($"'{settings.LampIp}' is not a valid IP address");
                return;
            }

            endpoint = new IPEndPoint(ip, settings.LampPort);

            try
            {
                var client = new UdpClient(0, AddressFamily.InterNetwork);
                try
                {
                    client.Client.IOControl((IOControlCode)2550136844L, new byte[] { 0, 0, 0, 0 }, null);
                }
                catch
                {
                }
                udp = client;
                cts = new CancellationTokenSource();
                var token = cts.Token;
                _ = Task.Run(() => ReceiveLoop(client, token));
                Log.Info($"Target lamp {settings.LampIp}:{settings.LampPort}");
            }
            catch (Exception ex)
            {
                Log.Error($"Could not open the network socket: {ex.Message}");
            }
        }
    }

    private void CloseSocket()
    {
        try
        {
            cts?.Cancel();
        }
        catch
        {
        }
        try
        {
            udp?.Dispose();
        }
        catch
        {
        }
        udp = null;
        cts = null;
    }

    private async Task ReceiveLoop(UdpClient client, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                var result = await client.ReceiveAsync(token);
                Handle(result.Buffer);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException)
            {
                try
                {
                    await Task.Delay(50, token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
            catch (Exception)
            {
            }
        }
    }

    private void Handle(byte[] data)
    {
        try
        {
            using var doc = JsonDocument.Parse(data);
            var root = doc.RootElement;
            LastReplyTick = Environment.TickCount64;

            string method = root.TryGetProperty("method", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() ?? "" : "";

            if (method == "setPilot" && lastSendStamp != 0)
            {
                LatencyMs = (int)Stopwatch.GetElapsedTime(lastSendStamp).TotalMilliseconds;
            }

            if (root.TryGetProperty("error", out var err))
            {
                Rejected?.Invoke(err.ToString());
            }
            else if (method == "getPilot" && root.TryGetProperty("result", out var res))
            {
                var pilot = PilotState.FromJson(res);
                LastPilot = pilot;
                PilotReceived?.Invoke(pilot);
            }

            Replied?.Invoke();
        }
        catch (JsonException)
        {
        }
    }

    private void Send(object payload, bool timed)
    {
        UdpClient? client;
        IPEndPoint? target;
        lock (gate)
        {
            client = udp;
            target = endpoint;
        }
        if (client == null || target == null) return;

        try
        {
            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(payload);
            if (timed) lastSendStamp = Stopwatch.GetTimestamp();
            client.Send(bytes, bytes.Length, target);
            if (sendFailing)
            {
                sendFailing = false;
                Log.Ok("Sending to the lamp works again");
            }
        }
        catch (Exception ex)
        {
            if (!sendFailing)
            {
                sendFailing = true;
                Log.Error($"Could not send to the lamp: {ex.Message}");
            }
        }
    }

    public void RequestPilot()
    {
        Send(new { method = "getPilot", @params = new { } }, false);
    }

    public void SetColor(int r, int g, int b, int dimming)
    {
        Send(new { method = "setPilot", @params = new { state = true, r, g, b, dimming } }, true);
    }

    public void SetWhite(int temp, int dimming)
    {
        Send(new { method = "setPilot", @params = new { state = true, temp, dimming } }, true);
    }

    public void SetPower(bool on)
    {
        Send(new { method = "setPilot", @params = new { state = on } }, true);
    }

    public void Restore(PilotState pilot)
    {
        var p = new Dictionary<string, object> { ["state"] = pilot.State };
        if (pilot.Dimming.HasValue) p["dimming"] = pilot.Dimming.Value;
        if (pilot.SceneId.HasValue && pilot.SceneId.Value > 0)
        {
            p["sceneId"] = pilot.SceneId.Value;
        }
        else if (pilot.Temp.HasValue && pilot.Temp.Value > 0)
        {
            p["temp"] = pilot.Temp.Value;
        }
        else if (pilot.R.HasValue && pilot.G.HasValue && pilot.B.HasValue)
        {
            p["r"] = pilot.R.Value;
            p["g"] = pilot.G.Value;
            p["b"] = pilot.B.Value;
        }
        Send(new { method = "setPilot", @params = p }, true);
    }

    public static async Task<List<DiscoveredLamp>> DiscoverAsync(int port, int timeoutMs)
    {
        var found = new Dictionary<string, DiscoveredLamp>();
        using var client = new UdpClient(0, AddressFamily.InterNetwork);
        client.EnableBroadcast = true;

        byte[] probe = Encoding.UTF8.GetBytes("{\"method\":\"getPilot\",\"params\":{}}");
        var targets = new HashSet<IPAddress> { IPAddress.Broadcast };

        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                foreach (var ua in nic.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork || ua.IPv4Mask == null) continue;
                    byte[] ip = ua.Address.GetAddressBytes();
                    byte[] mask = ua.IPv4Mask.GetAddressBytes();
                    var broadcast = new byte[4];
                    for (int i = 0; i < 4; i++) broadcast[i] = (byte)(ip[i] | (byte)~mask[i]);
                    targets.Add(new IPAddress(broadcast));
                }
            }
        }
        catch
        {
        }

        foreach (var target in targets)
        {
            try
            {
                await client.SendAsync(probe, probe.Length, new IPEndPoint(target, port));
            }
            catch
            {
            }
        }

        using var cts = new CancellationTokenSource(timeoutMs);
        while (!cts.IsCancellationRequested)
        {
            try
            {
                var reply = await client.ReceiveAsync(cts.Token);
                using var doc = JsonDocument.Parse(reply.Buffer);
                if (doc.RootElement.TryGetProperty("result", out var result))
                {
                    string address = reply.RemoteEndPoint.Address.ToString();
                    string mac = result.TryGetProperty("mac", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() ?? "" : "";
                    found[address] = new DiscoveredLamp { Ip = address, Mac = mac };
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (SocketException)
            {
                try
                {
                    await Task.Delay(30, cts.Token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
            catch (JsonException)
            {
            }
        }

        return found.Values.OrderBy(l => l.Ip, StringComparer.Ordinal).ToList();
    }

    public void Dispose()
    {
        lock (gate)
        {
            CloseSocket();
        }
    }
}
