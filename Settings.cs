using System.Text.Json;
using System.Text.Json.Serialization;

namespace Chromalamp;

internal enum SyncMode
{
    Auto,
    ColorOnly,
    WhiteOnly
}

internal enum PaletteMode
{
    Dominant,
    Average
}

internal enum StopBehavior
{
    Restore,
    TurnOff,
    Leave
}

internal sealed class Settings
{
    [JsonPropertyName("LAMP_IP")] public string LampIp { get; set; } = "192.168.1.4";
    [JsonPropertyName("LAMP_PORT")] public int LampPort { get; set; } = 38899;
    [JsonPropertyName("SEND_INTERVAL_MS")] public int SendIntervalMs { get; set; } = 100;
    [JsonPropertyName("CAPTURE_INTERVAL_MS")] public int CaptureIntervalMs { get; set; } = 118;
    [JsonPropertyName("SMOOTHING")] public double Smoothing { get; set; } = 0.3;
    [JsonPropertyName("SATURATION_BOOST")] public double SaturationBoost { get; set; } = 1.3;
    [JsonPropertyName("MIN_DIMMING")] public int MinDimming { get; set; } = 50;
    [JsonPropertyName("MAX_DIMMING")] public int MaxDimming { get; set; } = 100;
    [JsonPropertyName("COLOR_THRESHOLD")] public int ColorThreshold { get; set; } = 4;
    [JsonPropertyName("DIMMING_THRESHOLD")] public int DimmingThreshold { get; set; } = 3;
    [JsonPropertyName("CHROMA_ENTER")] public int ChromaEnter { get; set; } = 30;
    [JsonPropertyName("CHROMA_EXIT")] public int ChromaExit { get; set; } = 45;
    [JsonPropertyName("WHITE_TEMP_CENTER")] public int WhiteTempCenter { get; set; } = 4500;
    [JsonPropertyName("WHITE_TEMP_RANGE")] public int WhiteTempRange { get; set; } = 2000;
    [JsonPropertyName("TEMP_THRESHOLD")] public int TempThreshold { get; set; } = 100;
    [JsonPropertyName("LIVE_STATUS")] public bool LiveStatus { get; set; } = true;
    [JsonPropertyName("HELLO_TIMEOUT_MS")] public int HelloTimeoutMs { get; set; } = 3000;
    [JsonPropertyName("REPLY_TIMEOUT_MS")] public int ReplyTimeoutMs { get; set; } = 5000;

    [JsonPropertyName("BRIGHTNESS_GAIN")] public double BrightnessGain { get; set; } = 1.5;
    [JsonPropertyName("SYNC_MODE")] public SyncMode SyncMode { get; set; } = SyncMode.Auto;
    [JsonPropertyName("PALETTE_MODE")] public PaletteMode PaletteMode { get; set; } = PaletteMode.Dominant;
    [JsonPropertyName("IGNORE_BLACK_BARS")] public bool IgnoreBlackBars { get; set; } = false;
    [JsonPropertyName("MONITOR")] public int Monitor { get; set; } = 0;
    [JsonPropertyName("STOP_BEHAVIOR")] public StopBehavior StopBehavior { get; set; } = StopBehavior.Restore;

    [JsonPropertyName("START_WITH_WINDOWS")] public bool StartWithWindows { get; set; } = false;
    [JsonPropertyName("START_MINIMIZED")] public bool StartMinimized { get; set; } = false;
    [JsonPropertyName("AUTO_START_SYNC")] public bool AutoStartSync { get; set; } = true;
    [JsonPropertyName("CLOSE_TO_TRAY")] public bool CloseToTray { get; set; } = true;
    [JsonPropertyName("PAUSE_WHEN_LOCKED")] public bool PauseWhenLocked { get; set; } = true;
    [JsonPropertyName("NOTIFICATIONS")] public bool Notifications { get; set; } = true;
    [JsonPropertyName("HOTKEYS_ENABLED")] public bool HotkeysEnabled { get; set; } = true;
    [JsonPropertyName("TOGGLE_HOTKEY")] public string ToggleHotkey { get; set; } = "Ctrl+Alt+L";
    [JsonPropertyName("MODE_HOTKEY")] public string ModeHotkey { get; set; } = "Ctrl+Alt+M";

    public void CopyFrom(Settings source)
    {
        foreach (var property in typeof(Settings).GetProperties())
        {
            if (property.CanRead && property.CanWrite) property.SetValue(this, property.GetValue(source));
        }
    }

    public bool Normalize()
    {
        string before = JsonSerializer.Serialize(this);

        LampIp = (LampIp ?? "").Trim();
        LampPort = Math.Clamp(LampPort, 1, 65535);
        SendIntervalMs = Math.Clamp(SendIntervalMs, 40, 1000);
        CaptureIntervalMs = Math.Clamp(CaptureIntervalMs, 16, 1000);
        Smoothing = Math.Round(Math.Clamp(Smoothing, 0.02, 1.0), 3);
        SaturationBoost = Math.Round(Math.Clamp(SaturationBoost, 0.5, 2.5), 3);
        BrightnessGain = Math.Round(Math.Clamp(BrightnessGain, 0.5, 3.0), 3);
        MinDimming = Math.Clamp(MinDimming, 10, 100);
        MaxDimming = Math.Clamp(MaxDimming, 10, 100);
        if (MinDimming > MaxDimming) MinDimming = MaxDimming;
        ColorThreshold = Math.Clamp(ColorThreshold, 0, 40);
        DimmingThreshold = Math.Clamp(DimmingThreshold, 0, 30);
        ChromaEnter = Math.Clamp(ChromaEnter, 0, 120);
        ChromaExit = Math.Clamp(ChromaExit, 0, 160);
        if (ChromaExit < ChromaEnter) ChromaExit = ChromaEnter;
        WhiteTempCenter = Math.Clamp(WhiteTempCenter, 2700, 6500);
        WhiteTempRange = Math.Clamp(WhiteTempRange, 0, 3800);
        TempThreshold = Math.Clamp(TempThreshold, 0, 1000);
        HelloTimeoutMs = Math.Clamp(HelloTimeoutMs, 500, 20000);
        ReplyTimeoutMs = Math.Clamp(ReplyTimeoutMs, 1000, 60000);
        if (Monitor < -1) Monitor = 0;
        ToggleHotkey ??= "";
        ModeHotkey ??= "";

        return before != JsonSerializer.Serialize(this);
    }
}

internal static class Presets
{
    public static readonly string[] Names = { "Balanced", "Cinema", "Gaming", "Calm" };

    public static void Apply(Settings s, int index)
    {
        var d = new Settings();
        s.SendIntervalMs = d.SendIntervalMs;
        s.CaptureIntervalMs = d.CaptureIntervalMs;
        s.Smoothing = d.Smoothing;
        s.SaturationBoost = d.SaturationBoost;
        s.BrightnessGain = d.BrightnessGain;
        s.MinDimming = d.MinDimming;
        s.MaxDimming = d.MaxDimming;
        s.ColorThreshold = d.ColorThreshold;
        s.DimmingThreshold = d.DimmingThreshold;

        switch (index)
        {
            case 1:
                s.Smoothing = 0.12;
                s.SaturationBoost = 1.2;
                s.BrightnessGain = 1.3;
                s.ColorThreshold = 3;
                break;
            case 2:
                s.Smoothing = 0.55;
                s.SaturationBoost = 1.45;
                s.SendIntervalMs = 80;
                s.CaptureIntervalMs = 66;
                s.ColorThreshold = 3;
                break;
            case 3:
                s.Smoothing = 0.08;
                s.SaturationBoost = 1.1;
                s.MaxDimming = 60;
                s.BrightnessGain = 1.2;
                s.ColorThreshold = 6;
                break;
        }
        s.Normalize();
    }
}

internal static class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Chromalamp");
    public static string FilePath => Path.Combine(Dir, "settings.json");

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var loaded = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Options);
                if (loaded != null)
                {
                    loaded.Normalize();
                    return loaded;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"Could not read settings, using defaults: {ex.Message}");
        }
        var fresh = new Settings();
        Save(fresh);
        return fresh;
    }

    public static void Save(Settings settings)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(settings, Options));
        }
        catch (Exception ex)
        {
            Log.Warn($"Could not save settings: {ex.Message}");
        }
    }
}
