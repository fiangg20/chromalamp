using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Net;
using System.Windows.Forms;

namespace Chromalamp;

internal sealed partial class MainForm
{
    private HeroCard hero = null!;
    private PillButton btnToggle = null!;
    private StatTiles tiles = null!;
    private PaletteStrip palette = null!;
    private HistoryStrip history = null!;
    private InfoRows lampInfo = null!;
    private InputBox ipBox = null!;
    private InputBox portBox = null!;
    private LampList lampList = null!;
    private Card connectionCard = null!;
    private SettingRow scanRow = null!;
    private PillButton scanButton = null!;
    private SelectBox monitorSelect = null!;
    private LogList logList = null!;
    private List<MonitorInfo> monitorList = new();

    private static PillButton Btn(string label, int width, ButtonKind kind = ButtonKind.Secondary)
    {
        return new PillButton { Label = label, Kind = kind, Width = Theme.Px(width) };
    }

    private static Card NewCard(string title, string subtitle = "")
    {
        return new Card { Title = title, Subtitle = subtitle, Grouped = true, BackColor = Theme.Bg };
    }

    private static Control ButtonRow(params PillButton[] buttons)
    {
        var panel = new Panel { BackColor = Theme.Bg, Height = Theme.Px(34) };
        int x = 0;
        foreach (var b in buttons)
        {
            b.Location = new Point(x, 0);
            panel.Controls.Add(b);
            x += b.Width + Theme.Px(10);
        }
        return panel;
    }

    private void AddSlider(Card card, string title, string desc, double min, double max, double step, int decimals, string unit, Func<double> get, Action<double> set)
    {
        var slider = new SliderBar { Minimum = min, Maximum = max, Step = step };
        var row = new SettingRow { Title = title, Desc = desc, Stacked = true, Inner = slider };
        string Format(double v) => v.ToString("F" + decimals, CultureInfo.InvariantCulture) + unit;
        void Pull()
        {
            slider.SetValue(get(), false);
            row.ValueText = Format(get());
            row.Invalidate();
        }
        slider.ValueChanged += () =>
        {
            if (silent) return;
            set(slider.Value);
            row.ValueText = Format(slider.Value);
            row.Invalidate();
            Commit();
        };
        refreshers.Add(Pull);
        Pull();
        card.Add(row, 86);
    }

    private void AddToggle(Card card, string title, string desc, Func<bool> get, Action<bool> set, Action? after = null)
    {
        var toggle = new ToggleSwitch();
        var row = new SettingRow { Title = title, Desc = desc, Inner = toggle };
        toggle.CheckedChanged += () =>
        {
            if (silent) return;
            set(toggle.Checked);
            after?.Invoke();
            Commit();
        };
        refreshers.Add(() => toggle.SetSilently(get()));
        toggle.SetSilently(get());
        card.Add(row, 66);
    }

    private void AddSegment(Card card, string title, string desc, string[] items, Func<int> get, Action<int> set)
    {
        var segment = new SegmentedControl { Items = items };
        var row = new SettingRow { Title = title, Desc = desc, Inner = segment };
        segment.SelectedChanged += () =>
        {
            if (silent) return;
            set(segment.SelectedIndex);
            Commit();
        };
        refreshers.Add(() => segment.SetSelectedSilently(get()));
        segment.SetSelectedSilently(get());
        card.Add(row, 68);
    }

    private void AddSelect(Card card, string title, string desc, string[] items, Func<int> get, Action<int> set)
    {
        var select = new SelectBox { Items = items };
        var row = new SettingRow { Title = title, Desc = desc, Inner = select };
        select.SelectedChanged += () =>
        {
            if (silent) return;
            set(select.SelectedIndex);
            Commit();
        };
        refreshers.Add(() => select.SetSelectedSilently(get()));
        select.SetSelectedSilently(get());
        card.Add(row, 68);
    }

    private void AddHotkey(Card card, string title, string desc, Func<string> get, Action<string> set)
    {
        var box = new HotkeyBox();
        var row = new SettingRow { Title = title, Desc = desc, Inner = box };
        box.ValueChanged += () =>
        {
            if (silent) return;
            set(box.Value);
            Commit(hotkeys: true);
        };
        refreshers.Add(() => box.Value = get());
        box.Value = get();
        card.Add(row, 68);
    }

    private void BuildDashboard()
    {
        var page = new ScrollPage();
        page.Add(new PageHeader { Title = "Dashboard" });

        hero = new HeroCard();
        btnToggle = Btn("Start", 120, ButtonKind.Primary);
        var btnTest = Btn("Test lamp", 112);
        var btnPower = Btn("Power", 96);
        btnToggle.Click += (s, e) => ToggleSync();
        btnTest.Click += async (s, e) => await engine.TestAsync();
        btnPower.Click += (s, e) => engine.TogglePower();
        foreach (var b in new Control[] { btnTest, btnPower, btnToggle })
        {
            hero.Controls.Add(b);
            hero.Buttons.Add(b);
        }
        page.Add(hero);

        tiles = new StatTiles();
        page.Add(tiles);

        var paletteCard = new Card { Title = "Live palette", Subtitle = "The dominant hues on your screen right now", AutoHeight = false, Height = Theme.Px(232) };
        palette = new PaletteStrip();
        paletteCard.Controls.Add(palette);
        paletteCard.Resize += (s, e) => palette.SetBounds(
            paletteCard.Pad,
            paletteCard.HeaderHeight,
            Math.Max(10, paletteCard.Width - paletteCard.Pad * 2),
            Math.Max(10, paletteCard.Height - paletteCard.HeaderHeight - paletteCard.Pad));
        page.Add(paletteCard);

        var historyCard = new Card { Title = "Color history", Subtitle = "The last half minute of lamp colors", AutoHeight = false, Height = Theme.Px(176) };
        history = new HistoryStrip();
        historyCard.Controls.Add(history);
        historyCard.Resize += (s, e) => history.SetBounds(
            historyCard.Pad,
            historyCard.HeaderHeight,
            Math.Max(10, historyCard.Width - historyCard.Pad * 2),
            Math.Max(10, historyCard.Height - historyCard.HeaderHeight - historyCard.Pad));
        page.Add(historyCard);

        AddPage(page);
    }

    private void RebuildMonitorItems()
    {
        monitorList = MonitorInfo.ListPhysical();
        var items = new List<string> { "All displays together" };
        for (int i = 0; i < monitorList.Count; i++) items.Add(monitorList[i].Describe(i));
        monitorSelect.Items = items.ToArray();
        monitorSelect.SetSelectedSilently(settings.Monitor == -1 ? 0 : Math.Clamp(Math.Max(1, settings.Monitor), 1, Math.Max(1, monitorList.Count)));
    }

    private void BuildSyncPage()
    {
        var page = new ScrollPage();
        page.Add(new PageHeader { Title = "Sync" });

        var source = NewCard("Source", "What gets captured and how it turns into a color");
        AddSegment(source, "Sync mode", "SYNC_MODE · Auto switches between color and white on its own",
            new[] { "Auto", "Color only", "White only" },
            () => (int)settings.SyncMode, i => settings.SyncMode = (SyncMode)i);
        AddSegment(source, "Palette", "PALETTE_MODE · Dominant hue, or the plain average of the screen",
            new[] { "Dominant", "Average" },
            () => (int)settings.PaletteMode, i => settings.PaletteMode = (PaletteMode)i);

        monitorSelect = new SelectBox();
        var monitorRow = new SettingRow { Title = "Display", Desc = "MONITOR · Which screen to watch", Inner = monitorSelect };
        monitorSelect.SelectedChanged += () =>
        {
            if (silent) return;
            settings.Monitor = monitorSelect.SelectedIndex == 0 ? -1 : monitorSelect.SelectedIndex;
            Commit();
        };
        refreshers.Add(() => monitorSelect.SetSelectedSilently(settings.Monitor == -1 ? 0 : Math.Clamp(Math.Max(1, settings.Monitor), 1, Math.Max(1, monitorList.Count))));
        source.Add(monitorRow, 68);
        RebuildMonitorItems();

        AddToggle(source, "Ignore black bars", "IGNORE_BLACK_BARS · Skip letterbox bars when averaging the screen",
            () => settings.IgnoreBlackBars, v => settings.IgnoreBlackBars = v);

        var presets = new SegmentedControl { Items = Presets.Names };
        presets.SetSelectedSilently(-1);
        presets.SelectedChanged += () =>
        {
            int i = presets.SelectedIndex;
            if (i < 0) return;
            Presets.Apply(settings, i);
            presets.SetSelectedSilently(-1);
            Log.Info($"Applied the {Presets.Names[i]} preset");
            RefreshAll();
            Commit();
        };
        source.Add(new SettingRow { Title = "Presets", Desc = "Quick starting points for the sliders below", Inner = presets }, 68);
        page.Add(source);

        var response = NewCard("Color response", "How quickly and how vividly the lamp follows the screen");
        AddSlider(response, "Smoothing", "SMOOTHING · Lower is softer, higher reacts faster", 0.02, 1, 0.01, 2, "",
            () => settings.Smoothing, v => settings.Smoothing = v);
        AddSlider(response, "Saturation boost", "SATURATION_BOOST · Makes colors more vivid", 0.5, 2.5, 0.05, 2, "x",
            () => settings.SaturationBoost, v => settings.SaturationBoost = v);
        AddSlider(response, "Brightness gain", "BRIGHTNESS_GAIN · How strongly screen brightness drives the lamp", 0.5, 3, 0.05, 2, "x",
            () => settings.BrightnessGain, v => settings.BrightnessGain = v);
        AddSlider(response, "Minimum brightness", "MIN_DIMMING · The dimmest the lamp may get", 10, 100, 1, 0, "%",
            () => settings.MinDimming, v => settings.MinDimming = (int)Math.Round(v));
        AddSlider(response, "Maximum brightness", "MAX_DIMMING · The brightest the lamp may get", 10, 100, 1, 0, "%",
            () => settings.MaxDimming, v => settings.MaxDimming = (int)Math.Round(v));
        page.Add(response);

        var whiteCard = NewCard("White mode", "Used when the screen has very little color, like black, gray or white");
        AddSlider(whiteCard, "Switch to white below", "CHROMA_ENTER · Color amount that triggers white mode", 0, 120, 1, 0, "",
            () => settings.ChromaEnter, v => settings.ChromaEnter = (int)Math.Round(v));
        AddSlider(whiteCard, "Switch back to color above", "CHROMA_EXIT · Color amount that leaves white mode", 0, 160, 1, 0, "",
            () => settings.ChromaExit, v => settings.ChromaExit = (int)Math.Round(v));
        AddSlider(whiteCard, "White temperature", "WHITE_TEMP_CENTER · Base white of the lamp", 2700, 6500, 50, 0, "K",
            () => settings.WhiteTempCenter, v => settings.WhiteTempCenter = (int)Math.Round(v));
        AddSlider(whiteCard, "Warm and cool range", "WHITE_TEMP_RANGE · How far a warm or cool tint can move the white", 0, 3800, 100, 0, "K",
            () => settings.WhiteTempRange, v => settings.WhiteTempRange = (int)Math.Round(v));
        AddSlider(whiteCard, "Temperature step", "TEMP_THRESHOLD · Smallest white change that gets sent", 0, 1000, 10, 0, "K",
            () => settings.TempThreshold, v => settings.TempThreshold = (int)Math.Round(v));
        page.Add(whiteCard);

        var timing = NewCard("Timing", "Lower numbers feel more live but use more CPU and network");
        AddSlider(timing, "Send interval", "SEND_INTERVAL_MS · How often updates go to the lamp", 40, 1000, 10, 0, " ms",
            () => settings.SendIntervalMs, v => settings.SendIntervalMs = (int)Math.Round(v));
        AddSlider(timing, "Capture interval", "CAPTURE_INTERVAL_MS · How often the screen is sampled", 16, 1000, 2, 0, " ms",
            () => settings.CaptureIntervalMs, v => settings.CaptureIntervalMs = (int)Math.Round(v));
        AddSlider(timing, "Color step", "COLOR_THRESHOLD · Smallest color change that gets sent", 0, 40, 1, 0, "",
            () => settings.ColorThreshold, v => settings.ColorThreshold = (int)Math.Round(v));
        AddSlider(timing, "Brightness step", "DIMMING_THRESHOLD · Smallest brightness change that gets sent", 0, 30, 1, 0, "",
            () => settings.DimmingThreshold, v => settings.DimmingThreshold = (int)Math.Round(v));
        page.Add(timing);

        AddPage(page);
    }

    private void BuildLampPage()
    {
        var page = new ScrollPage();
        page.Add(new PageHeader { Title = "Lamp" });

        connectionCard = NewCard("Connection", "Your WiZ lamp talks over UDP on your local network");

        ipBox = new InputBox { Text = settings.LampIp };
        ipBox.Committed += CommitIp;
        refreshers.Add(() =>
        {
            if (!ipBox.ContainsFocus) ipBox.Text = settings.LampIp;
        });
        connectionCard.Add(new SettingRow { Title = "Lamp IP address", Desc = "LAMP_IP · Shown in the WiZ app, or use Scan below", Inner = ipBox }, 68);

        portBox = new InputBox { Text = settings.LampPort.ToString(CultureInfo.InvariantCulture), DigitsOnly = true, Width = Theme.Px(120) };
        portBox.Committed += CommitPort;
        refreshers.Add(() =>
        {
            if (!portBox.ContainsFocus) portBox.Text = settings.LampPort.ToString(CultureInfo.InvariantCulture);
        });
        connectionCard.Add(new SettingRow { Title = "Port", Desc = "LAMP_PORT · WiZ lamps use 38899", Inner = portBox }, 68);

        scanButton = Btn("Scan network", 150);
        scanButton.Click += async (s, e) => await ScanAsync();
        scanRow = new SettingRow { Title = "Find lamps", Desc = "Looks for WiZ lamps on your network", Inner = scanButton };
        connectionCard.Add(scanRow, 68);

        lampList = new LampList { Visible = false, Current = settings.LampIp };
        lampList.Picked += ip =>
        {
            settings.LampIp = ip;
            ipBox.Text = ip;
            lampList.Current = ip;
            lampList.Invalidate();
            Log.Ok($"Using lamp {ip}");
            Commit(lamp: true);
        };
        connectionCard.Add(lampList, 4);
        page.Add(connectionCard);

        var behavior = NewCard("Reliability", "How patiently Chromalamp waits for the lamp");
        AddSlider(behavior, "First reply wait", "HELLO_TIMEOUT_MS · Time before warning that the lamp is silent", 500, 20000, 100, 0, " ms",
            () => settings.HelloTimeoutMs, v => settings.HelloTimeoutMs = (int)Math.Round(v));
        AddSlider(behavior, "Lost connection after", "REPLY_TIMEOUT_MS · Silence that counts as the lamp going offline", 1000, 60000, 500, 0, " ms",
            () => settings.ReplyTimeoutMs, v => settings.ReplyTimeoutMs = (int)Math.Round(v));
        AddSelect(behavior, "When syncing stops", "STOP_BEHAVIOR · What the lamp does when you pause or quit",
            new[] { "Restore its previous state", "Turn the lamp off", "Leave it as it is" },
            () => (int)settings.StopBehavior, i => settings.StopBehavior = (StopBehavior)i);
        page.Add(behavior);

        var status = NewCard("Lamp status", "Live details reported by the lamp");
        lampInfo = new InfoRows();
        status.Add(lampInfo, 196);
        var test = Btn("Test lamp", 120);
        var power = Btn("Toggle power", 140);
        var refresh = Btn("Refresh", 110);
        test.Click += async (s, e) => await engine.TestAsync();
        power.Click += (s, e) => engine.TogglePower();
        refresh.Click += (s, e) => engine.Lamp.RequestPilot();
        status.Add(ButtonRow(test, power, refresh), 40);
        page.Add(status);

        AddPage(page);
    }

    private void CommitIp()
    {
        if (silent) return;
        string text = ipBox.Text.Trim();
        if (text == settings.LampIp) return;
        if (text.Split('.').Length != 4 || !IPAddress.TryParse(text, out _))
        {
            Log.Warn($"'{text}' is not a valid IP address");
            ipBox.Text = settings.LampIp;
            return;
        }
        settings.LampIp = text;
        lampList.Current = text;
        lampList.Invalidate();
        Commit(lamp: true);
    }

    private void CommitPort()
    {
        if (silent) return;
        if (!int.TryParse(portBox.Text.Trim(), out int port) || port < 1 || port > 65535)
        {
            Log.Warn("The port must be a number from 1 to 65535");
            portBox.Text = settings.LampPort.ToString(CultureInfo.InvariantCulture);
            return;
        }
        if (port == settings.LampPort) return;
        settings.LampPort = port;
        Commit(lamp: true);
    }

    private async Task ScanAsync()
    {
        scanButton.Enabled = false;
        scanButton.Label = "Scanning";
        scanButton.Invalidate();
        scanRow.Desc = "Listening for lamps for a couple of seconds";
        scanRow.Invalidate();
        Log.Info("Scanning the network for WiZ lamps");
        try
        {
            var found = await LampClient.DiscoverAsync(settings.LampPort, 2200);
            lampList.Items.Clear();
            lampList.Items.AddRange(found);
            lampList.Current = settings.LampIp;
            bool any = found.Count > 0;
            lampList.Visible = any;
            connectionCard.SetRowHeight(lampList, any ? found.Count * 52 + 4 : 4);
            lampList.Invalidate();
            scanRow.Desc = any
                ? $"Found {found.Count} lamp(s). Click one to use it"
                : "No lamps found. Check Wi-Fi and Allow local communication in the WiZ app";
            if (any) Log.Ok($"Found {found.Count} lamp(s): {string.Join(", ", found.Select(l => l.Ip))}");
            else Log.Warn("No lamps answered the scan");
        }
        catch (Exception ex)
        {
            scanRow.Desc = "The scan failed";
            Log.Error($"Scan failed: {ex.Message}");
        }
        finally
        {
            scanButton.Enabled = true;
            scanButton.Label = "Scan network";
            scanButton.Invalidate();
            scanRow.Invalidate();
        }
    }

    private void BuildGeneralPage()
    {
        var page = new ScrollPage();
        page.Add(new PageHeader { Title = "General" });

        var startup = NewCard("Startup", "How Chromalamp starts and stays out of your way");
        AddToggle(startup, "Start with Windows", "START_WITH_WINDOWS · Launches quietly in the tray when you sign in",
            () => settings.StartWithWindows, v => settings.StartWithWindows = v,
            () => Autostart.Set(settings.StartWithWindows));
        AddToggle(startup, "Start minimized", "START_MINIMIZED · Open in the tray instead of showing the window",
            () => settings.StartMinimized, v => settings.StartMinimized = v);
        AddToggle(startup, "Start syncing on launch", "AUTO_START_SYNC · Begin matching the lamp as soon as the app opens",
            () => settings.AutoStartSync, v => settings.AutoStartSync = v);
        AddToggle(startup, "Close button hides to tray", "CLOSE_TO_TRAY · Keeps syncing when you close the window",
            () => settings.CloseToTray, v => settings.CloseToTray = v);
        page.Add(startup);

        var behavior = NewCard("Behavior");
        AddToggle(behavior, "Pause when the PC is locked", "PAUSE_WHEN_LOCKED · Resumes automatically when you unlock",
            () => settings.PauseWhenLocked, v => settings.PauseWhenLocked = v);
        AddToggle(behavior, "Tray notifications", "NOTIFICATIONS · Short pop-ups while the window is hidden",
            () => settings.Notifications, v => settings.Notifications = v);
        AddToggle(behavior, "Live preview", "LIVE_STATUS · Animate the dashboard. Turn off to save a little CPU",
            () => settings.LiveStatus, v => settings.LiveStatus = v);
        page.Add(behavior);

        var hotkeys = NewCard("Hotkeys", "Press the box, then your shortcut. Backspace clears it");
        AddToggle(hotkeys, "Enable hotkeys", "HOTKEYS_ENABLED · Global shortcuts that work in any app",
            () => settings.HotkeysEnabled, v => settings.HotkeysEnabled = v,
            () => RegisterHotkeys());
        AddHotkey(hotkeys, "Pause or resume sync", "TOGGLE_HOTKEY",
            () => settings.ToggleHotkey, v => settings.ToggleHotkey = v);
        AddHotkey(hotkeys, "Cycle sync mode", "MODE_HOTKEY · Auto, color only, white only",
            () => settings.ModeHotkey, v => settings.ModeHotkey = v);
        page.Add(hotkeys);

        var data = NewCard("Data", SettingsStore.FilePath);
        var openFolder = Btn("Open folder", 140);
        var openLog = Btn("Open log file", 150);
        var reset = Btn("Reset settings", 150, ButtonKind.Danger);
        openFolder.Click += (s, e) => OpenPath(SettingsStore.Dir, true);
        openLog.Click += (s, e) => OpenPath(Log.FilePath, false);
        reset.Click += (s, e) => ResetSettings();
        data.Add(ButtonRow(openFolder, openLog, reset), 40);
        page.Add(data);

        AddPage(page);
    }

    private void OpenPath(string path, bool folder)
    {
        try
        {
            if (folder) Directory.CreateDirectory(path);
            if (!folder && !File.Exists(path))
            {
                Log.Warn("There is no log file yet");
                return;
            }
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Warn($"Could not open {path}: {ex.Message}");
        }
    }

    private void ResetSettings()
    {
        var answer = MessageBox.Show(this, "Reset every setting to its default?", "Chromalamp", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes) return;
        settings.CopyFrom(new Settings());
        Autostart.Set(false);
        engine.ReconfigureLamp();
        RegisterHotkeys();
        RebuildMonitorItems();
        RefreshAll();
        Commit();
        Log.Info("Settings were reset to the defaults");
    }

    private void BuildLogsPage()
    {
        var page = new Panel
        {
            BackColor = Theme.Bg,
            Padding = new Padding(Theme.Px(36), Theme.Px(20), Theme.Px(36), Theme.Px(28))
        };

        var listHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Border, Padding = new Padding(1) };
        logList = new LogList { Dock = DockStyle.Fill };
        listHost.Controls.Add(logList);

        var toolbar = new Panel { Dock = DockStyle.Top, Height = Theme.Px(64), BackColor = Theme.Bg };
        var title = new Label
        {
            Text = "Activity",
            Font = Theme.H1,
            ForeColor = Theme.Fg,
            BackColor = Theme.Bg,
            AutoSize = true,
            Location = new Point(0, Theme.Px(6))
        };
        var clear = Btn("Clear", 90, ButtonKind.Danger);
        var copy = Btn("Copy all", 104);
        var open = Btn("Open file", 110);
        clear.Click += (s, e) => Log.Clear();
        copy.Click += (s, e) =>
        {
            try
            {
                Clipboard.SetText(Log.AllText());
            }
            catch
            {
            }
        };
        open.Click += (s, e) => OpenPath(Log.FilePath, false);
        toolbar.Controls.Add(title);
        toolbar.Controls.Add(clear);
        toolbar.Controls.Add(copy);
        toolbar.Controls.Add(open);
        toolbar.Resize += (s, e) =>
        {
            int x = toolbar.Width;
            foreach (var b in new[] { open, copy, clear })
            {
                x -= b.Width;
                b.Location = new Point(x, Theme.Px(8));
                x -= Theme.Px(10);
            }
        };

        page.Controls.Add(listHost);
        page.Controls.Add(toolbar);
        AddPage(page);
    }

    private void OnLogAdded(LogEntry entry)
    {
        UI(() =>
        {
            if (pageIndex == 4 && Visible) AppendLog(entry);
        });
    }

    private void OnLogCleared()
    {
        UI(() => logList.Items.Clear());
    }

    private void FillLogs()
    {
        logList.BeginUpdate();
        logList.Items.Clear();
        foreach (var entry in Log.Snapshot()) logList.Items.Add(entry);
        logList.EndUpdate();
        ScrollLogsToEnd();
    }

    private void AppendLog(LogEntry entry)
    {
        int visible = Math.Max(1, logList.ClientSize.Height / Math.Max(1, logList.ItemHeight));
        bool atBottom = logList.TopIndex >= logList.Items.Count - visible - 1;
        logList.Items.Add(entry);
        while (logList.Items.Count > 600) logList.Items.RemoveAt(0);
        if (atBottom) ScrollLogsToEnd();
    }

    private void ScrollLogsToEnd()
    {
        int visible = Math.Max(1, logList.ClientSize.Height / Math.Max(1, logList.ItemHeight));
        if (logList.Items.Count > 0) logList.TopIndex = Math.Max(0, logList.Items.Count - visible);
    }
}
