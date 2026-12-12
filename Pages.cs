using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Net;
using System.Windows.Forms;

namespace Chromalamp;

internal sealed partial class MainForm
{
    private InfoBar infoBar = null!;
    private PillButton btnToggle = null!;
    private SettingRow screenRow = null!;
    private SettingRow lampRow = null!;
    private PreviewSwatch screenSwatch = null!;
    private PreviewSwatch lampSwatch = null!;
    private PaletteRow paletteRow = null!;
    private InfoRows perfInfo = null!;
    private InfoRows lampInfo = null!;
    private Card manualCard = null!;
    private ToggleSwitch manualPower = null!;
    private SelectBox manualMode = null!;
    private ColorPicker colorPicker = null!;
    private SliderBar tempSlider = null!;
    private SliderBar brightSlider = null!;
    private SettingRow tempRow = null!;
    private SettingRow brightRow = null!;
    private SwatchRow quickRow = null!;
    private InputBox ipBox = null!;
    private InputBox portBox = null!;
    private LampList lampList = null!;
    private Card connectionCard = null!;
    private SettingRow scanRow = null!;
    private PillButton scanButton = null!;
    private SelectBox monitorSelect = null!;
    private LogList logList = null!;
    private List<MonitorInfo> monitorList = new();
    private bool manualSilent;
    private bool manualDirty;
    private long manualTouched;
    private long manualLastSend;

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
            x += b.Width + Theme.Px(8);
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

        infoBar = new InfoBar();
        btnToggle = Btn("Start", 92, ButtonKind.Primary);
        btnToggle.Click += (s, e) => ToggleSync();
        infoBar.Controls.Add(btnToggle);
        infoBar.ActionControl = btnToggle;
        page.Add(infoBar);

        var preview = NewCard("Live preview");
        screenSwatch = new PreviewSwatch();
        screenRow = new SettingRow { Title = "Screen color", Desc = "Not capturing", Inner = screenSwatch };
        lampSwatch = new PreviewSwatch();
        lampRow = new SettingRow { Title = "Lamp color", Desc = settings.LampIp, Inner = lampSwatch };
        paletteRow = new PaletteRow();
        preview.Add(screenRow, 68);
        preview.Add(lampRow, 68);
        preview.Add(paletteRow, 68);
        page.Add(preview);

        var performance = NewCard("Performance");
        perfInfo = new InfoRows();
        performance.Add(perfInfo, 148);
        page.Add(performance);

        BuildManual(page);
        AddPage(page);
    }

    private void BuildManual(ScrollPage page)
    {
        manualCard = NewCard("Manual control", "Sync is paused. Choose any color for the lamp");

        manualPower = new ToggleSwitch();
        manualPower.CheckedChanged += () =>
        {
            if (manualSilent) return;
            manualTouched = Environment.TickCount64;
            engine.SetPower(manualPower.Checked);
        };
        manualCard.Add(new SettingRow { Title = "Lamp power", Desc = "Turn the lamp on or off", Inner = manualPower }, 68);

        manualMode = new SelectBox { Items = new[] { "Color", "White" }, Width = Theme.Px(160) };
        manualMode.SetSelectedSilently(0);
        manualMode.SelectedChanged += () =>
        {
            if (manualSilent) return;
            ApplyManualMode();
            MarkManual();
        };
        manualCard.Add(new SettingRow { Title = "Light type", Desc = "Colored or white light", Inner = manualMode }, 68);

        quickRow = new SwatchRow();
        quickRow.Items.Add(new QuickSwatch { Name = "Warm white", Temp = 2700 });
        quickRow.Items.Add(new QuickSwatch { Name = "Cool white", Temp = 6500 });
        quickRow.Items.Add(new QuickSwatch { Name = "Red", Color = Color.FromArgb(255, 0, 0) });
        quickRow.Items.Add(new QuickSwatch { Name = "Orange", Color = Color.FromArgb(255, 120, 0) });
        quickRow.Items.Add(new QuickSwatch { Name = "Yellow", Color = Color.FromArgb(255, 220, 0) });
        quickRow.Items.Add(new QuickSwatch { Name = "Green", Color = Color.FromArgb(0, 255, 60) });
        quickRow.Items.Add(new QuickSwatch { Name = "Cyan", Color = Color.FromArgb(0, 230, 255) });
        quickRow.Items.Add(new QuickSwatch { Name = "Blue", Color = Color.FromArgb(30, 60, 255) });
        quickRow.Items.Add(new QuickSwatch { Name = "Purple", Color = Color.FromArgb(150, 50, 255) });
        quickRow.Items.Add(new QuickSwatch { Name = "Pink", Color = Color.FromArgb(255, 60, 160) });
        quickRow.Picked += OnQuickPicked;
        manualCard.Add(quickRow, 68);

        colorPicker = new ColorPicker();
        colorPicker.SetValue(Color.FromArgb(255, 160, 60), false);
        colorPicker.ColorChanged += () =>
        {
            if (!manualSilent) MarkManual();
        };
        manualCard.Add(colorPicker, 236);

        tempSlider = new SliderBar { Minimum = 2700, Maximum = 6500, Step = 50 };
        tempSlider.SetValue(4000, false);
        tempRow = new SettingRow { Title = "Color temperature", Desc = "From warm to cool white", Stacked = true, Inner = tempSlider, ValueText = "4000K", Visible = false };
        tempSlider.ValueChanged += () =>
        {
            tempRow.ValueText = ((int)Math.Round(tempSlider.Value)).ToString(CultureInfo.InvariantCulture) + "K";
            tempRow.Invalidate();
            if (!manualSilent) MarkManual();
        };
        manualCard.Add(tempRow, 86);

        brightSlider = new SliderBar { Minimum = 10, Maximum = 100, Step = 1 };
        brightSlider.SetValue(100, false);
        brightRow = new SettingRow { Title = "Brightness", Desc = "How bright the lamp is", Stacked = true, Inner = brightSlider, ValueText = "100%" };
        brightSlider.ValueChanged += () =>
        {
            brightRow.ValueText = ((int)Math.Round(brightSlider.Value)).ToString(CultureInfo.InvariantCulture) + "%";
            brightRow.Invalidate();
            if (!manualSilent) MarkManual();
        };
        manualCard.Add(brightRow, 86);

        page.Add(manualCard);
    }

    private void MarkManual()
    {
        manualDirty = true;
        manualTouched = Environment.TickCount64;
    }

    private void ApplyManualMode()
    {
        bool white = manualMode.SelectedIndex == 1;
        colorPicker.Visible = !white;
        tempRow.Visible = white;
        manualCard.Relayout();
    }

    private void OnQuickPicked(QuickSwatch swatch)
    {
        manualSilent = true;
        try
        {
            manualPower.SetSilently(true);
            if (swatch.Temp > 0)
            {
                manualMode.SetSelectedSilently(1);
                tempSlider.SetValue(swatch.Temp, false);
                tempRow.ValueText = swatch.Temp.ToString(CultureInfo.InvariantCulture) + "K";
                tempRow.Invalidate();
            }
            else
            {
                manualMode.SetSelectedSilently(0);
                colorPicker.SetValue(swatch.Color, false);
            }
        }
        finally
        {
            manualSilent = false;
        }
        ApplyManualMode();
        MarkManual();
    }

    private void SendManual()
    {
        manualDirty = false;
        manualLastSend = Environment.TickCount64;
        int dimming = (int)Math.Round(brightSlider.Value);
        if (manualMode.SelectedIndex == 1)
        {
            engine.ManualWhite((int)Math.Round(tempSlider.Value), dimming);
        }
        else
        {
            var c = colorPicker.Value;
            engine.ManualColor(c.R, c.G, c.B, dimming);
        }
        manualPower.SetSilently(true);
    }

    private void OnPilotForManual(PilotState pilot)
    {
        if (engine.Active || manualDirty) return;
        if (Environment.TickCount64 - manualTouched < 3000) return;
        SyncManualFromLamp(pilot);
    }

    private void SyncManualFromLamp(PilotState? pilot)
    {
        if (pilot == null) return;
        manualSilent = true;
        try
        {
            manualPower.SetSilently(pilot.State);
            if (pilot.Dimming.HasValue)
            {
                brightSlider.SetValue(pilot.Dimming.Value, false);
                brightRow.ValueText = pilot.Dimming.Value.ToString(CultureInfo.InvariantCulture) + "%";
                brightRow.Invalidate();
            }
            if (pilot.SceneId.HasValue && pilot.SceneId.Value > 0)
            {
                manualPower.SetSilently(pilot.State);
            }
            else if (pilot.Temp.HasValue && pilot.Temp.Value > 0)
            {
                manualMode.SetSelectedSilently(1);
                tempSlider.SetValue(pilot.Temp.Value, false);
                tempRow.ValueText = pilot.Temp.Value.ToString(CultureInfo.InvariantCulture) + "K";
                tempRow.Invalidate();
            }
            else if (pilot.R.HasValue && pilot.G.HasValue && pilot.B.HasValue)
            {
                manualMode.SetSelectedSilently(0);
                colorPicker.SetValue(Color.FromArgb(pilot.R.Value, pilot.G.Value, pilot.B.Value), false);
            }
        }
        finally
        {
            manualSilent = false;
        }
        ApplyManualMode();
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

        var source = NewCard("Source");
        AddSelect(source, "Sync mode", "Choose how the lamp follows your screen",
            new[] { "Auto", "Color only", "White only" },
            () => (int)settings.SyncMode, i => settings.SyncMode = (SyncMode)i);
        AddSelect(source, "Palette", "How the screen is turned into one color",
            new[] { "Dominant color", "Average color" },
            () => (int)settings.PaletteMode, i => settings.PaletteMode = (PaletteMode)i);

        monitorSelect = new SelectBox();
        var monitorRow = new SettingRow { Title = "Display", Desc = "Which screen to watch", Inner = monitorSelect };
        monitorSelect.SelectedChanged += () =>
        {
            if (silent) return;
            settings.Monitor = monitorSelect.SelectedIndex == 0 ? -1 : monitorSelect.SelectedIndex;
            Commit();
        };
        refreshers.Add(() => monitorSelect.SetSelectedSilently(settings.Monitor == -1 ? 0 : Math.Clamp(Math.Max(1, settings.Monitor), 1, Math.Max(1, monitorList.Count))));
        source.Add(monitorRow, 68);
        RebuildMonitorItems();

        AddToggle(source, "Ignore black bars", "Skip letterbox bars when averaging the screen",
            () => settings.IgnoreBlackBars, v => settings.IgnoreBlackBars = v);

        var presets = new SelectBox { Items = Presets.Names, Placeholder = "Choose a preset" };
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
        source.Add(new SettingRow { Title = "Preset", Desc = "Quick starting points for the settings below", Inner = presets }, 68);
        page.Add(source);

        var response = NewCard("Color");
        AddSlider(response, "Smoothing", "Lower is softer, higher reacts faster", 0.02, 1, 0.01, 2, "",
            () => settings.Smoothing, v => settings.Smoothing = v);
        AddSlider(response, "Saturation boost", "Make colors more vivid", 0.5, 2.5, 0.05, 2, "x",
            () => settings.SaturationBoost, v => settings.SaturationBoost = v);
        AddSlider(response, "Brightness gain", "How strongly the screen brightness drives the lamp", 0.5, 3, 0.05, 2, "x",
            () => settings.BrightnessGain, v => settings.BrightnessGain = v);
        AddSlider(response, "Minimum brightness", "The dimmest the lamp can get", 10, 100, 1, 0, "%",
            () => settings.MinDimming, v => settings.MinDimming = (int)Math.Round(v));
        AddSlider(response, "Maximum brightness", "The brightest the lamp can get", 10, 100, 1, 0, "%",
            () => settings.MaxDimming, v => settings.MaxDimming = (int)Math.Round(v));
        page.Add(response);

        var whiteCard = NewCard("White light");
        AddSlider(whiteCard, "Switch to white below", "Amount of color that triggers white light", 0, 120, 1, 0, "",
            () => settings.ChromaEnter, v => settings.ChromaEnter = (int)Math.Round(v));
        AddSlider(whiteCard, "Switch back to color above", "Amount of color that leaves white light", 0, 160, 1, 0, "",
            () => settings.ChromaExit, v => settings.ChromaExit = (int)Math.Round(v));
        AddSlider(whiteCard, "White temperature", "The base white of the lamp", 2700, 6500, 50, 0, "K",
            () => settings.WhiteTempCenter, v => settings.WhiteTempCenter = (int)Math.Round(v));
        AddSlider(whiteCard, "Warm and cool range", "How far a tint can shift the white", 0, 3800, 100, 0, "K",
            () => settings.WhiteTempRange, v => settings.WhiteTempRange = (int)Math.Round(v));
        AddSlider(whiteCard, "Temperature step", "Smallest white change that gets sent", 0, 1000, 10, 0, "K",
            () => settings.TempThreshold, v => settings.TempThreshold = (int)Math.Round(v));
        page.Add(whiteCard);

        var timing = NewCard("Timing");
        AddSlider(timing, "Send interval", "How often updates go to the lamp", 40, 1000, 10, 0, " ms",
            () => settings.SendIntervalMs, v => settings.SendIntervalMs = (int)Math.Round(v));
        AddSlider(timing, "Capture interval", "How often the screen is sampled", 16, 1000, 2, 0, " ms",
            () => settings.CaptureIntervalMs, v => settings.CaptureIntervalMs = (int)Math.Round(v));
        AddSlider(timing, "Color step", "Smallest color change that gets sent", 0, 40, 1, 0, "",
            () => settings.ColorThreshold, v => settings.ColorThreshold = (int)Math.Round(v));
        AddSlider(timing, "Brightness step", "Smallest brightness change that gets sent", 0, 30, 1, 0, "",
            () => settings.DimmingThreshold, v => settings.DimmingThreshold = (int)Math.Round(v));
        page.Add(timing);

        AddPage(page);
    }

    private void BuildLampPage()
    {
        var page = new ScrollPage();
        page.Add(new PageHeader { Title = "Lamp" });

        connectionCard = NewCard("Connection");

        ipBox = new InputBox { Text = settings.LampIp };
        ipBox.Committed += CommitIp;
        refreshers.Add(() =>
        {
            if (!ipBox.ContainsFocus) ipBox.Text = settings.LampIp;
        });
        connectionCard.Add(new SettingRow { Title = "IP address", Desc = "Shown in the WiZ app, or use Scan below", Inner = ipBox }, 68);

        portBox = new InputBox { Text = settings.LampPort.ToString(CultureInfo.InvariantCulture), DigitsOnly = true, Width = Theme.Px(120) };
        portBox.Committed += CommitPort;
        refreshers.Add(() =>
        {
            if (!portBox.ContainsFocus) portBox.Text = settings.LampPort.ToString(CultureInfo.InvariantCulture);
        });
        connectionCard.Add(new SettingRow { Title = "Port", Desc = "WiZ lamps use 38899", Inner = portBox }, 68);

        scanButton = Btn("Scan network", 132);
        scanButton.Click += async (s, e) => await ScanAsync();
        scanRow = new SettingRow { Title = "Find lamps", Desc = "Look for WiZ lamps on your network", Inner = scanButton };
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

        var behavior = NewCard("Reliability");
        AddSlider(behavior, "First reply wait", "How long to wait before warning that the lamp is silent", 500, 20000, 100, 0, " ms",
            () => settings.HelloTimeoutMs, v => settings.HelloTimeoutMs = (int)Math.Round(v));
        AddSlider(behavior, "Lost connection after", "Silence that counts as the lamp going offline", 1000, 60000, 500, 0, " ms",
            () => settings.ReplyTimeoutMs, v => settings.ReplyTimeoutMs = (int)Math.Round(v));
        AddSelect(behavior, "When syncing stops", "What the lamp does when you pause or quit",
            new[] { "Restore its previous state", "Turn the lamp off", "Leave it as it is" },
            () => (int)settings.StopBehavior, i => settings.StopBehavior = (StopBehavior)i);
        page.Add(behavior);

        var status = NewCard("Lamp status");
        lampInfo = new InfoRows();
        status.Add(lampInfo, 196);
        var test = Btn("Test lamp", 104);
        var power = Btn("Toggle power", 124);
        var refresh = Btn("Refresh", 90);
        test.Click += async (s, e) => await engine.TestAsync();
        power.Click += (s, e) => engine.TogglePower();
        refresh.Click += (s, e) => engine.Lamp.RequestPilot();
        status.Add(ButtonRow(test, power, refresh), 34);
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
                ? $"Found {found.Count} lamp(s). Select one to use it"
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

        var startup = NewCard("Startup");
        AddToggle(startup, "Start with Windows", "Launch quietly in the tray when you sign in",
            () => settings.StartWithWindows, v => settings.StartWithWindows = v,
            () => Autostart.Set(settings.StartWithWindows));
        AddToggle(startup, "Start minimized", "Open in the tray instead of showing the window",
            () => settings.StartMinimized, v => settings.StartMinimized = v);
        AddToggle(startup, "Start syncing on launch", "Begin matching the lamp as soon as the app opens",
            () => settings.AutoStartSync, v => settings.AutoStartSync = v);
        AddToggle(startup, "Close button hides to tray", "Keep syncing when you close the window",
            () => settings.CloseToTray, v => settings.CloseToTray = v);
        page.Add(startup);

        var behavior = NewCard("Behavior");
        AddToggle(behavior, "Pause when the PC is locked", "Resume automatically when you unlock",
            () => settings.PauseWhenLocked, v => settings.PauseWhenLocked = v);
        AddToggle(behavior, "Tray notifications", "Short pop-ups while the window is hidden",
            () => settings.Notifications, v => settings.Notifications = v);
        AddToggle(behavior, "Live preview", "Animate the dashboard. Turn off to save a little CPU",
            () => settings.LiveStatus, v => settings.LiveStatus = v);
        page.Add(behavior);

        var hotkeys = NewCard("Hotkeys");
        AddToggle(hotkeys, "Enable hotkeys", "Global shortcuts that work in any app",
            () => settings.HotkeysEnabled, v => settings.HotkeysEnabled = v,
            () => RegisterHotkeys());
        AddHotkey(hotkeys, "Pause or resume sync", "Select the box, then press your shortcut",
            () => settings.ToggleHotkey, v => settings.ToggleHotkey = v);
        AddHotkey(hotkeys, "Cycle sync mode", "Auto, color only, white only. Backspace clears a shortcut",
            () => settings.ModeHotkey, v => settings.ModeHotkey = v);
        page.Add(hotkeys);

        var data = NewCard("Data");
        var openFolder = Btn("Open folder", 120);
        var openLog = Btn("Open log file", 132);
        var reset = Btn("Reset settings", 132, ButtonKind.Danger);
        openFolder.Click += (s, e) => OpenPath(SettingsStore.Dir, true);
        openLog.Click += (s, e) => OpenPath(Log.FilePath, false);
        reset.Click += (s, e) => ResetSettings();
        data.Add(ButtonRow(openFolder, openLog, reset), 34);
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

        var toolbar = new Panel { Dock = DockStyle.Top, Height = Theme.Px(60), BackColor = Theme.Bg };
        var title = new Label
        {
            Text = "Activity",
            Font = Theme.H1,
            ForeColor = Theme.Fg,
            BackColor = Theme.Bg,
            AutoSize = true,
            Location = new Point(0, Theme.Px(6))
        };
        var clear = Btn("Clear", 80, ButtonKind.Danger);
        var copy = Btn("Copy all", 92);
        var open = Btn("Open file", 96);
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
                b.Location = new Point(x, Theme.Px(10));
                x -= Theme.Px(8);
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
