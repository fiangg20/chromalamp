using System.Diagnostics;
using System.Drawing;

namespace Chromalamp;

internal sealed class EngineSnapshot
{
    public bool Active;
    public bool Online;
    public bool HasFrame;
    public Color Screen = Color.FromArgb(20, 22, 30);
    public Color Lamp = Color.FromArgb(20, 22, 30);
    public string ModeLabel = "";
    public string Detail = "";
    public int Dimming;
    public double CaptureFps;
    public double SendsPerSec;
    public int LatencyMs = -1;
    public double[] Weights = new double[Analyzer.Buckets];
    public Color[] BucketColors = new Color[Analyzer.Buckets];
    public int Dominant = -1;
    public double Chroma;

    public EngineSnapshot Clone()
    {
        return (EngineSnapshot)MemberwiseClone();
    }
}

internal sealed class SyncEngine : IDisposable
{
    private readonly Settings s;
    private readonly ScreenCapture capture = new();
    private readonly ManualResetEventSlim gate = new(false);
    private readonly object sync = new();
    private readonly object tickLock = new();
    private readonly Thread thread;

    private volatile bool stop;
    private volatile bool enabled;
    private volatile EngineSnapshot latest = new();
    private volatile Frame? frame;

    private PilotState? saved;
    private bool awaitingSnapshot;
    private long snapshotDeadline;
    private long enabledAt;
    private long suspendUntil;
    private long lastRejectAt;
    private bool helloOk;
    private bool helloWarned;
    private bool lampSilent;
    private bool captureFailed;
    private bool firstFrameLogged;
    private bool reachableLogged;
    private bool hasFrame;
    private bool white;
    private bool testing;
    private double curR;
    private double curG;
    private double curB;
    private double curLum;
    private string lastMode = "";
    private int lastTemp = -9999;
    private int lastR = -999;
    private int lastG = -999;
    private int lastB = -999;
    private int lastDimming = -999;
    private int frames;
    private int sends;
    private double captureFps;
    private double sendRate;
    private List<MonitorInfo> monitors = new();
    private long monitorsStamp;

    public LampClient Lamp { get; }
    public EngineSnapshot Latest => latest;
    public bool Active => enabled;

    public event Action<bool>? ActiveChanged;
    public event Action<string>? Notice;

    public SyncEngine(Settings settings)
    {
        s = settings;
        Lamp = new LampClient(settings);
        Lamp.PilotReceived += OnPilot;
        Lamp.Replied += OnReplied;
        Lamp.Rejected += OnRejected;
        Lamp.Reconfigure();
        Lamp.RequestPilot();

        thread = new Thread(Run) { IsBackground = true, Name = "Chromalamp.Engine" };
        thread.Start();
    }

    private void OnPilot(PilotState pilot)
    {
        if (awaitingSnapshot)
        {
            saved = pilot;
            awaitingSnapshot = false;
            Log.Ok($"Saved lamp state: {pilot.Describe()}");
        }
        if (!reachableLogged)
        {
            reachableLogged = true;
            Log.Ok($"Lamp reachable at {s.LampIp}");
        }
    }

    private void OnReplied()
    {
        helloOk = true;
        if (lampSilent)
        {
            lampSilent = false;
            Log.Ok("Lamp is replying again");
            Notice?.Invoke("Lamp is back online");
        }
    }

    private void OnRejected(string message)
    {
        long now = Environment.TickCount64;
        if (now - lastRejectAt < 5000) return;
        lastRejectAt = now;
        Log.Error($"Lamp rejected a command: {message}");
    }

    public void ReconfigureLamp()
    {
        reachableLogged = false;
        helloOk = false;
        Lamp.Reconfigure();
        Lamp.RequestPilot();
    }

    public void SetActive(bool on, bool applyStopBehavior = true)
    {
        lock (sync)
        {
            if (on == enabled) return;

            if (on)
            {
                BeginSession();
                enabled = true;
                gate.Set();
                Log.Ok("Sync started");
            }
            else
            {
                enabled = false;
                gate.Reset();
                lock (tickLock)
                {
                    EndSession(applyStopBehavior);
                }
                Log.Info("Sync paused");
            }
        }
        ActiveChanged?.Invoke(on);
    }

    private void BeginSession()
    {
        long now = Environment.TickCount64;
        frame = null;
        hasFrame = false;
        saved = null;
        awaitingSnapshot = true;
        snapshotDeadline = now + 800;
        enabledAt = now;
        helloOk = false;
        helloWarned = false;
        lampSilent = false;
        captureFailed = false;
        firstFrameLogged = false;
        white = false;
        lastMode = "";
        lastTemp = -9999;
        lastR = lastG = lastB = -999;
        lastDimming = -999;
        frames = 0;
        sends = 0;

        var snap = latest.Clone();
        snap.Active = true;
        snap.HasFrame = false;
        latest = snap;

        Lamp.RequestPilot();
    }

    private void EndSession(bool applyStopBehavior)
    {
        var snap = latest.Clone();
        snap.Active = false;
        snap.HasFrame = false;
        snap.CaptureFps = 0;
        snap.SendsPerSec = 0;
        latest = snap;

        if (!applyStopBehavior) return;

        switch (s.StopBehavior)
        {
            case StopBehavior.Restore:
                if (saved != null)
                {
                    Lamp.Restore(saved);
                    Log.Ok($"Lamp restored to: {saved.Describe()}");
                }
                else
                {
                    Log.Warn("No saved lamp state, leaving the lamp as it is");
                }
                break;
            case StopBehavior.TurnOff:
                Lamp.SetPower(false);
                Log.Info("Lamp turned off");
                break;
            default:
                Log.Info("Leaving the lamp as it is");
                break;
        }
    }

    public void SetPower(bool on)
    {
        if (!on && enabled) SetActive(false, false);
        Lamp.SetPower(on);
        Log.Info(on ? "Lamp turned on" : "Lamp turned off");
        _ = Task.Delay(400).ContinueWith(_ => Lamp.RequestPilot());
    }

    public void ManualColor(int r, int g, int b, int dimming)
    {
        if (enabled) return;
        Lamp.SetColor(r, g, b, Math.Clamp(dimming, 10, 100));
    }

    public void ManualWhite(int temp, int dimming)
    {
        if (enabled) return;
        Lamp.SetWhite(Math.Clamp(temp, 2700, 6500), Math.Clamp(dimming, 10, 100));
    }

    public void TogglePower()
    {
        bool isOn = Lamp.LastPilot?.State ?? true;
        SetPower(!isOn);
    }

    public async Task TestAsync()
    {
        if (testing) return;
        testing = true;
        try
        {
            var before = Lamp.LastPilot;
            suspendUntil = Environment.TickCount64 + 3400;
            Log.Info("Testing the lamp with red, green, blue and white");
            var steps = new[] { (255, 0, 0), (0, 255, 0), (0, 0, 255) };
            foreach (var (r, g, b) in steps)
            {
                Lamp.SetColor(r, g, b, 100);
                await Task.Delay(550);
            }
            Lamp.SetWhite(4000, 100);
            await Task.Delay(550);
            suspendUntil = 0;
            if (!enabled && before != null) Lamp.Restore(before);
        }
        finally
        {
            testing = false;
        }
    }

    private Rectangle GetRegion()
    {
        long now = Environment.TickCount64;
        if (monitors.Count == 0 || now - monitorsStamp > 2000)
        {
            monitors = MonitorInfo.List();
            monitorsStamp = now;
        }
        if (monitors.Count == 0) throw new InvalidOperationException("No display found");

        int m = s.Monitor;
        if (m == -1)
        {
            var all = monitors[0].Bounds;
            foreach (var mi in monitors) all = Rectangle.Union(all, mi.Bounds);
            return all;
        }
        if (m >= 1 && m <= monitors.Count) return monitors[m - 1].Bounds;
        return monitors[0].Bounds;
    }

    private void Run()
    {
        try
        {
            Native.SetThreadDpiAwarenessContext(new IntPtr(-4));
        }
        catch
        {
        }

        var clock = Stopwatch.StartNew();
        long nextCapture = 0;
        long nextSend = 0;
        long nextStats = 1000;
        long nextProbe = 0;

        while (!stop)
        {
            try
            {
                if (!enabled)
                {
                    long idleNow = clock.ElapsedMilliseconds;
                    if (idleNow >= nextProbe)
                    {
                        Lamp.RequestPilot();
                        nextProbe = idleNow + 5000;
                    }
                    PublishIdle();
                    gate.Wait(250);
                    continue;
                }

                long now = clock.ElapsedMilliseconds;
                if (now >= nextCapture)
                {
                    DoCapture();
                    nextCapture = now + Math.Max(10, s.CaptureIntervalMs);
                }
                if (now >= nextSend)
                {
                    DoTick();
                    nextSend = now + Math.Max(20, s.SendIntervalMs);
                }
                if (now >= nextStats)
                {
                    DoStats();
                    nextStats = now + 1000;
                }

                long wait = Math.Min(nextCapture, nextSend) - clock.ElapsedMilliseconds;
                if (wait > 0) Thread.Sleep((int)Math.Min(wait, 50));
            }
            catch (Exception ex)
            {
                Log.Error($"Engine error: {ex.Message}");
                Thread.Sleep(500);
            }
        }
    }

    private void PublishIdle()
    {
        var snap = latest.Clone();
        snap.Active = false;
        snap.Online = Lamp.IsOnline(8000);
        snap.LatencyMs = Lamp.LatencyMs;
        snap.CaptureFps = 0;
        snap.SendsPerSec = 0;
        latest = snap;
    }

    private void DoCapture()
    {
        try
        {
            var region = GetRegion();
            var raw = capture.Grab(region);
            var f = Analyzer.Analyze(raw, ScreenCapture.Pixels, s.PaletteMode == PaletteMode.Average, s.IgnoreBlackBars);
            frame = f;
            frames++;
            captureFailed = false;
            if (!firstFrameLogged)
            {
                firstFrameLogged = true;
                Log.Ok($"First frame captured: rgb({Analyzer.ClampByte(f.R)}, {Analyzer.ClampByte(f.G)}, {Analyzer.ClampByte(f.B)}), brightness {Math.Round(f.Lum * 100)}%");
            }
        }
        catch (Exception ex)
        {
            if (!captureFailed)
            {
                captureFailed = true;
                Log.Error($"Capture failed: {ex.Message}");
            }
        }
    }

    private void DoTick()
    {
        var f = frame;
        if (f == null) return;

        lock (tickLock)
        {
            if (!enabled) return;

            if (!hasFrame)
            {
                curR = f.R;
                curG = f.G;
                curB = f.B;
                curLum = f.Lum;
                hasFrame = true;
            }

            double k = Math.Clamp(s.Smoothing, 0.01, 1.0);
            curR += (f.R - curR) * k;
            curG += (f.G - curG) * k;
            curB += (f.B - curB) * k;
            curLum += (f.Lum - curLum) * k;

            double hi = Math.Max(curR, Math.Max(curG, curB));
            double lo = Math.Min(curR, Math.Min(curG, curB));
            double chroma = hi - lo;

            bool wasWhite = white;
            switch (s.SyncMode)
            {
                case SyncMode.ColorOnly:
                    white = false;
                    break;
                case SyncMode.WhiteOnly:
                    white = true;
                    break;
                default:
                    if (white && chroma > s.ChromaExit) white = false;
                    else if (!white && chroma < s.ChromaEnter) white = true;
                    break;
            }
            if (wasWhite != white)
            {
                Log.Info(white
                    ? $"Little color on screen (chroma {Math.Round(chroma)}), switching to white mode"
                    : $"Color on screen (chroma {Math.Round(chroma)}), switching to color mode");
            }

            int minD = Math.Min(s.MinDimming, s.MaxDimming);
            int maxD = Math.Max(s.MinDimming, s.MaxDimming);
            int dimming = (int)Math.Round(minD + (maxD - minD) * Math.Clamp(curLum * s.BrightnessGain, 0.0, 1.0));
            bool dimChanged = Math.Abs(dimming - lastDimming) >= s.DimmingThreshold;

            long tick = Environment.TickCount64;
            bool canSend = tick >= suspendUntil && (!awaitingSnapshot || tick >= snapshotDeadline);

            string detail;
            Color swatch;

            if (white)
            {
                int temp = Math.Clamp((int)Math.Round(s.WhiteTempCenter + ((curB - curR) / 255.0) * s.WhiteTempRange), 2700, 6500);
                detail = $"white {temp}K";
                swatch = Analyzer.TempToColor(temp);

                bool changed = lastMode != "white" || Math.Abs(temp - lastTemp) >= s.TempThreshold || dimChanged;
                if (changed && canSend)
                {
                    lastMode = "white";
                    lastTemp = temp;
                    lastDimming = dimming;
                    sends++;
                    Lamp.SetWhite(temp, dimming);
                }
            }
            else
            {
                double avg = (curR + curG + curB) / 3.0;
                double r = Math.Clamp(avg + (curR - avg) * s.SaturationBoost, 0.0, 255.0);
                double g = Math.Clamp(avg + (curG - avg) * s.SaturationBoost, 0.0, 255.0);
                double b = Math.Clamp(avg + (curB - avg) * s.SaturationBoost, 0.0, 255.0);
                double scale = 255.0 / Math.Max(Math.Max(r, g), Math.Max(b, 1.0));
                int ri = (int)Math.Round(r * scale);
                int gi = (int)Math.Round(g * scale);
                int bi = (int)Math.Round(b * scale);
                detail = $"rgb({ri}, {gi}, {bi})";
                swatch = Color.FromArgb(ri, gi, bi);

                bool changed = lastMode != "color"
                    || Math.Abs(ri - lastR) >= s.ColorThreshold
                    || Math.Abs(gi - lastG) >= s.ColorThreshold
                    || Math.Abs(bi - lastB) >= s.ColorThreshold
                    || dimChanged;
                if (changed && canSend)
                {
                    lastMode = "color";
                    lastR = ri;
                    lastG = gi;
                    lastB = bi;
                    lastDimming = dimming;
                    sends++;
                    Lamp.SetColor(ri, gi, bi, dimming);
                }
            }

            latest = new EngineSnapshot
            {
                Active = true,
                Online = Lamp.IsOnline(Math.Max(s.ReplyTimeoutMs, 3000)),
                HasFrame = true,
                Screen = Color.FromArgb(Analyzer.ClampByte(curR), Analyzer.ClampByte(curG), Analyzer.ClampByte(curB)),
                Lamp = swatch,
                ModeLabel = white ? "White" : "Color",
                Detail = detail,
                Dimming = dimming,
                CaptureFps = captureFps,
                SendsPerSec = sendRate,
                LatencyMs = Lamp.LatencyMs,
                Weights = f.Weights,
                BucketColors = f.BucketColors,
                Dominant = f.Dominant,
                Chroma = chroma
            };
        }
    }

    private void DoStats()
    {
        captureFps = frames;
        sendRate = sends;
        frames = 0;
        sends = 0;

        long now = Environment.TickCount64;
        if (Lamp.LastReplyTick > 0 && !lampSilent && now - Lamp.LastReplyTick > s.ReplyTimeoutMs)
        {
            lampSilent = true;
            Log.Warn("Lamp stopped replying. Is it powered and on Wi-Fi?");
            Notice?.Invoke("The lamp stopped replying");
        }
        if (!helloOk && !helloWarned && now - enabledAt > s.HelloTimeoutMs)
        {
            helloWarned = true;
            Log.Warn($"No reply from {s.LampIp}:{s.LampPort} yet. Check the IP, that the lamp is on the same network, and that Allow local communication is on in the WiZ app security settings");
        }
    }

    public void Dispose()
    {
        stop = true;
        gate.Set();
        thread.Join(800);
        capture.Dispose();
        Lamp.Dispose();
    }
}
