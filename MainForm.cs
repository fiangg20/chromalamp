using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Chromalamp;

internal sealed partial class MainForm : Form
{
    private static readonly string[] ModeNames = { "Auto", "Color only", "White only" };

    private readonly Settings settings;
    private readonly SyncEngine engine;
    private readonly NotifyIcon tray = new();
    private readonly System.Windows.Forms.Timer uiTimer = new() { Interval = 66 };
    private readonly System.Windows.Forms.Timer saveTimer = new() { Interval = 500 };
    private readonly List<Action> refreshers = new();
    private readonly List<Control> pages = new();
    private readonly List<NavItem> navItems = new();
    private readonly List<int> registeredHotkeys = new();
    private readonly WheelFilter wheelFilter = new();
    private readonly Panel host = new();
    private readonly RailFooter footer = new();

    private ToolStripMenuItem miHeader = null!;
    private ToolStripMenuItem miToggle = null!;
    private ToolStripMenuItem miStartup = null!;
    private ToolStripMenuItem[] miModes = Array.Empty<ToolStripMenuItem>();

    private bool silent;
    private bool allowShow;
    private bool exiting;
    private bool hintShown;
    private bool resumeAfterUnlock;
    private bool lastActive;
    private bool lastOnline;
    private int pageIndex = -1;
    private long lastHistoryTick;
    private (int, int, string, string, bool) previewKey;
    private long lastInfoTick;
    private Color dispScreen = Color.FromArgb(20, 22, 30);
    private Color dispLamp = Color.FromArgb(20, 22, 30);

    public MainForm(Settings settings, bool startHidden)
    {
        this.settings = settings;
        allowShow = !startHidden;

        SuspendLayout();
        AutoScaleMode = AutoScaleMode.None;
        Text = "Chromalamp";
        BackColor = Theme.Bg;
        ForeColor = Theme.Fg;
        Font = Theme.Body;
        DoubleBuffered = true;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(Theme.Px(1080), Theme.Px(720));
        MinimumSize = new Size(Theme.Px(940), Theme.Px(640));
        Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? Icon;

        engine = new SyncEngine(settings);

        BuildShell();
        BuildDashboard();
        BuildSyncPage();
        BuildLampPage();
        BuildGeneralPage();
        BuildLogsPage();
        BuildTray();
        ResumeLayout(true);

        engine.ActiveChanged += active => UI(() => UpdateStatus(engine.Latest));
        engine.Notice += message => UI(() => Notify(message, false));
        engine.Lamp.PilotReceived += pilot => UI(() => OnPilotForManual(pilot));
        Log.Added += OnLogAdded;
        Log.Cleared += OnLogCleared;
        SystemEvents.SessionSwitch += OnSessionSwitch;
        Application.AddMessageFilter(wheelFilter);

        uiTimer.Tick += (s, e) => OnUiTick();
        saveTimer.Tick += (s, e) =>
        {
            saveTimer.Stop();
            SettingsStore.Save(this.settings);
        };
        uiTimer.Start();

        RefreshAll();
        ShowPage(0);
        UpdateHints();
        RefreshTray();
        UpdateStatus(engine.Latest);

        Log.Info("Chromalamp is ready");
        if (settings.AutoStartSync) engine.SetActive(true);
    }

    private void UI(Action action)
    {
        if (exiting || !IsHandleCreated) return;
        try
        {
            BeginInvoke(action);
        }
        catch (InvalidOperationException)
        {
        }
    }

    protected override void SetVisibleCore(bool value)
    {
        if (!allowShow && value)
        {
            if (!IsHandleCreated) CreateHandle();
            value = false;
        }
        base.SetVisibleCore(value);
        if (IsHandleCreated) uiTimer.Interval = Visible ? 66 : 500;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int on = 1;
        if (Native.DwmSetWindowAttribute(Handle, 20, ref on, sizeof(int)) != 0)
        {
            Native.DwmSetWindowAttribute(Handle, 19, ref on, sizeof(int));
        }
        int caption = Theme.Bg.R | (Theme.Bg.G << 8) | (Theme.Bg.B << 16);
        int captionText = 0x00FFFFFF;
        Native.DwmSetWindowAttribute(Handle, 35, ref caption, sizeof(int));
        Native.DwmSetWindowAttribute(Handle, 34, ref caption, sizeof(int));
        Native.DwmSetWindowAttribute(Handle, 36, ref captionText, sizeof(int));
        RegisterHotkeys();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        UnregisterHotkeys();
        base.OnHandleDestroyed(e);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!exiting && e.CloseReason == CloseReason.UserClosing && settings.CloseToTray)
        {
            e.Cancel = true;
            Hide();
            if (!hintShown)
            {
                hintShown = true;
                Notify("Chromalamp is still running in the tray", true);
            }
            return;
        }
        if (!exiting) ExitApp();
        base.OnFormClosing(e);
    }

    public void RequestShow()
    {
        UI(ShowMain);
    }

    public void ShowMain()
    {
        allowShow = true;
        if (!Visible) Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        BringToFront();
        if (pageIndex == 4) FillLogs();
    }

    private void ExitApp()
    {
        if (exiting) return;
        exiting = true;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        Application.RemoveMessageFilter(wheelFilter);
        Log.Added -= OnLogAdded;
        Log.Cleared -= OnLogCleared;
        uiTimer.Stop();
        saveTimer.Stop();
        SettingsStore.Save(settings);
        try
        {
            engine.SetActive(false, true);
        }
        catch
        {
        }
        Thread.Sleep(150);
        UnregisterHotkeys();
        tray.Visible = false;
        tray.Dispose();
        engine.Dispose();
        Application.Exit();
    }

    private void BuildShell()
    {
        var rail = new Panel { Dock = DockStyle.Left, Width = Theme.Px(244), BackColor = Theme.Rail };
        var navPanel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Rail };
        var footerHost = new Panel { Dock = DockStyle.Bottom, Height = Theme.Px(110), BackColor = Theme.Rail, Padding = new Padding(Theme.Px(14), Theme.Px(10), Theme.Px(14), Theme.Px(14)) };
        var header = new RailHeader { Dock = DockStyle.Top, AppIcon = Icon };

        footer.Dock = DockStyle.Fill;
        footerHost.Controls.Add(footer);

        string[] labels = { "Dashboard", "Sync", "Lamp", "General", "Activity" };
        string[] glyphs = { "\uE80F", "\uE895", "\uE706", "\uE713", "\uE81C" };
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            var item = new NavItem { Label = labels[i], Glyph = glyphs[i], IconKind = i };
            item.Click += (s, e) => ShowPage(index);
            navItems.Add(item);
            navPanel.Controls.Add(item);
        }
        navPanel.Resize += (s, e) => LayoutNav(navPanel);
        LayoutNav(navPanel);

        rail.Controls.Add(navPanel);
        rail.Controls.Add(footerHost);
        rail.Controls.Add(header);

        host.Dock = DockStyle.Fill;
        host.BackColor = Theme.Bg;

        Controls.Add(host);
        Controls.Add(rail);
    }

    private void LayoutNav(Panel panel)
    {
        int y = Theme.Px(8);
        foreach (var item in navItems)
        {
            item.SetBounds(Theme.Px(10), y, Math.Max(Theme.Px(80), panel.Width - Theme.Px(20)), Theme.Px(40));
            y += Theme.Px(44);
        }
    }

    private void AddPage(Control page)
    {
        page.Dock = DockStyle.Fill;
        page.Visible = false;
        pages.Add(page);
        host.Controls.Add(page);
    }

    private void ShowPage(int index)
    {
        pageIndex = index;
        for (int i = 0; i < pages.Count; i++)
        {
            pages[i].Visible = i == index;
            navItems[i].Selected = i == index;
        }
        if (pages[index] is ScrollPage scroll) scroll.Relayout();
        if (index == 1) RebuildMonitorItems();
        if (index == 4) FillLogs();
        if (index == 0) SyncManualFromLamp(engine.Lamp.LastPilot);
        RefreshAll();
    }

    private void Commit(bool lamp = false, bool hotkeys = false)
    {
        if (settings.Normalize()) RefreshAll();
        saveTimer.Stop();
        saveTimer.Start();
        if (lamp) engine.ReconfigureLamp();
        if (hotkeys) RegisterHotkeys();
        UpdateHints();
        RefreshTray();
        UpdateStatus(engine.Latest);
    }

    private void RefreshAll()
    {
        silent = true;
        try
        {
            foreach (var refresh in refreshers) refresh();
        }
        finally
        {
            silent = false;
        }
    }

    private void UpdateHints()
    {
        bool hotkey = settings.HotkeysEnabled && !string.IsNullOrWhiteSpace(settings.ToggleHotkey);
        footer.Ip = settings.LampIp;
        footer.Hint = hotkey ? $"{settings.ToggleHotkey}  pause or resume" : "";
        footer.Invalidate();
    }

    private void ToggleSync()
    {
        engine.SetActive(!engine.Active);
    }

    private void SetSyncMode(SyncMode mode)
    {
        settings.SyncMode = mode;
        Log.Info($"Sync mode: {ModeNames[(int)mode]}");
        RefreshAll();
        Commit();
    }

    private void CycleMode()
    {
        var next = (SyncMode)(((int)settings.SyncMode + 1) % 3);
        SetSyncMode(next);
        Notify($"Sync mode: {ModeNames[(int)next]}", false);
    }

    private void Notify(string message, bool force)
    {
        if (exiting) return;
        if (!force && (!settings.Notifications || Visible)) return;
        try
        {
            tray.ShowBalloonTip(2500, "Chromalamp", message, ToolTipIcon.Info);
        }
        catch
        {
        }
    }

    private void OnSessionSwitch(object? sender, SessionSwitchEventArgs e)
    {
        if (!settings.PauseWhenLocked) return;
        if (e.Reason == SessionSwitchReason.SessionLock && engine.Active)
        {
            resumeAfterUnlock = true;
            engine.SetActive(false);
            Log.Info("Session locked, sync paused");
        }
        else if (e.Reason == SessionSwitchReason.SessionUnlock && resumeAfterUnlock)
        {
            resumeAfterUnlock = false;
            engine.SetActive(true);
            Log.Info("Session unlocked, sync resumed");
        }
    }

    private void OnUiTick()
    {
        var snap = engine.Latest;
        if (manualDirty && !engine.Active && Environment.TickCount64 - manualLastSend >= 90) SendManual();
        if (snap.Active != lastActive || snap.Online != lastOnline)
        {
            lastActive = snap.Active;
            lastOnline = snap.Online;
            UpdateStatus(snap);
        }

        if (!Visible || WindowState == FormWindowState.Minimized) return;

        if (pageIndex == 0)
        {
            UpdateDashboard(snap);
        }
        else if (pageIndex == 2 && Environment.TickCount64 - lastInfoTick > 400)
        {
            lastInfoTick = Environment.TickCount64;
            UpdateLampInfo(snap);
        }
    }

    private void UpdateStatus(EngineSnapshot snap)
    {
        bool active = engine.Active;
        string ip = settings.LampIp;
        bool hotkey = settings.HotkeysEnabled && !string.IsNullOrWhiteSpace(settings.ToggleHotkey);

        if (active && snap.Online)
        {
            infoBar.Kind = Severity.Success;
            infoBar.Title = "Syncing";
            infoBar.Message = $"Matching {ip} to your screen.";
        }
        else if (active)
        {
            infoBar.Kind = Severity.Warning;
            infoBar.Title = "Waiting for the lamp";
            infoBar.Message = $"No reply from {ip} yet. Check the Lamp page.";
        }
        else if (!snap.Online)
        {
            infoBar.Kind = Severity.Error;
            infoBar.Title = "Lamp not found";
            infoBar.Message = $"{ip} did not answer. Check the Lamp page.";
        }
        else
        {
            infoBar.Kind = Severity.Info;
            infoBar.Title = "Sync is paused";
            infoBar.Message = hotkey ? $"Select Start or press {settings.ToggleHotkey}." : "Select Start to match the lamp to your screen.";
        }

        btnToggle.Label = active ? "Pause" : "Start";
        btnToggle.Invalidate();

        manualCard.Enabled = !active;
        manualCard.Subtitle = active ? "Pause sync to control the lamp yourself" : "Sync is paused. Choose any color for the lamp";
        manualCard.Invalidate();

        footer.Active = active;
        footer.Online = snap.Online;
        footer.Ip = ip;
        footer.Invalidate();

        miHeader.Text = active ? "Chromalamp - syncing" : "Chromalamp - paused";
        miToggle.Text = active ? "Pause sync" : "Resume sync";
        tray.Text = active ? "Chromalamp - syncing" : "Chromalamp - paused";
    }

    private void UpdateDashboard(EngineSnapshot snap)
    {
        if (!settings.LiveStatus)
        {
            screenRow.Desc = "Live preview is off";
            lampRow.Desc = settings.LampIp;
            screenRow.Invalidate();
            lampRow.Invalidate();
            paletteRow.Empty = true;
            paletteRow.Invalidate();
            return;
        }

        dispScreen = Theme.Mix(dispScreen, snap.HasFrame ? snap.Screen : Color.FromArgb(32, 32, 32), 0.4);
        dispLamp = Theme.Mix(dispLamp, snap.HasFrame ? snap.Lamp : Color.FromArgb(32, 32, 32), 0.4);
        screenSwatch.Set(dispScreen);
        lampSwatch.Set(dispLamp);

        string screenText = snap.HasFrame ? $"rgb({dispScreen.R}, {dispScreen.G}, {dispScreen.B})" : "Not capturing";
        string lampText = snap.HasFrame ? $"{snap.Detail}, brightness {snap.Dimming}%" : settings.LampIp;
        var key = (dispScreen.ToArgb(), dispLamp.ToArgb(), screenText, lampText, snap.HasFrame);
        if (!key.Equals(previewKey))
        {
            previewKey = key;
            screenRow.Desc = screenText;
            lampRow.Desc = lampText;
            screenRow.Invalidate();
            lampRow.Invalidate();
        }

        long now = Environment.TickCount64;
        if (now - lastHistoryTick < 200) return;
        lastHistoryTick = now;

        paletteRow.Weights = snap.Weights;
        paletteRow.Colors = snap.BucketColors;
        paletteRow.Dominant = snap.Dominant;
        paletteRow.Empty = !snap.HasFrame;
        paletteRow.Invalidate();

        perfInfo.Rows.Clear();
        perfInfo.Rows.Add(("Capture rate", snap.Active ? $"{snap.CaptureFps.ToString("0", CultureInfo.InvariantCulture)} fps" : "-", Theme.Fg));
        perfInfo.Rows.Add(("Updates sent", snap.Active ? $"{snap.SendsPerSec.ToString("0", CultureInfo.InvariantCulture)} per second" : "-", Theme.Fg));
        perfInfo.Rows.Add(("Lamp latency", snap.LatencyMs >= 0 ? $"{snap.LatencyMs} ms" : "-", Theme.Fg));
        perfInfo.Rows.Add(("Light type", snap.Active && snap.HasFrame ? snap.ModeLabel : ModeNames[(int)settings.SyncMode], Theme.Fg));
        perfInfo.Invalidate();
    }

    private void UpdateLampInfo(EngineSnapshot snap)
    {
        var pilot = engine.Lamp.LastPilot;
        lampInfo.Rows.Clear();
        lampInfo.Rows.Add(("Reachable", snap.Online ? "Yes" : "No reply", snap.Online ? Theme.Good : Theme.Bad));
        lampInfo.Rows.Add(("Power", pilot == null ? "-" : (pilot.State ? "On" : "Off"), Theme.Fg));
        string look = "-";
        if (pilot != null)
        {
            if (pilot.SceneId.HasValue && pilot.SceneId.Value > 0) look = $"Scene {pilot.SceneId}";
            else if (pilot.Temp.HasValue && pilot.Temp.Value > 0) look = $"{pilot.Temp}K white";
            else if (pilot.R.HasValue && pilot.G.HasValue && pilot.B.HasValue) look = $"rgb({pilot.R}, {pilot.G}, {pilot.B})";
        }
        lampInfo.Rows.Add(("Looks like", look, Theme.Fg));
        lampInfo.Rows.Add(("Brightness", pilot?.Dimming != null ? $"{pilot.Dimming}%" : "-", Theme.Fg));
        lampInfo.Rows.Add(("Latency", engine.Lamp.LatencyMs >= 0 ? $"{engine.Lamp.LatencyMs} ms" : "-", Theme.Fg));
        lampInfo.Rows.Add(("MAC address", pilot != null && pilot.Mac.Length > 0 ? pilot.Mac : "-", Theme.Muted));
        lampInfo.Invalidate();
    }

    private void BuildTray()
    {
        var menu = Theme.MakeMenu();

        miHeader = new ToolStripMenuItem("Chromalamp") { Enabled = false };
        var miOpen = new ToolStripMenuItem("Open Chromalamp");
        miOpen.Click += (s, e) => ShowMain();
        miToggle = new ToolStripMenuItem("Pause sync");
        miToggle.Click += (s, e) => ToggleSync();

        var miMode = new ToolStripMenuItem("Sync mode");
        Theme.StyleMenu(miMode.DropDown);
        miModes = new ToolStripMenuItem[ModeNames.Length];
        for (int i = 0; i < ModeNames.Length; i++)
        {
            var mode = (SyncMode)i;
            var item = new ToolStripMenuItem(ModeNames[i]);
            item.Click += (s, e) => SetSyncMode(mode);
            miModes[i] = item;
            miMode.DropDownItems.Add(item);
        }

        var miTest = new ToolStripMenuItem("Test lamp");
        miTest.Click += async (s, e) => await engine.TestAsync();
        var miPower = new ToolStripMenuItem("Toggle lamp power");
        miPower.Click += (s, e) => engine.TogglePower();

        miStartup = new ToolStripMenuItem("Start with Windows");
        miStartup.Click += (s, e) =>
        {
            settings.StartWithWindows = !settings.StartWithWindows;
            Autostart.Set(settings.StartWithWindows);
            RefreshAll();
            Commit();
        };

        var miQuit = new ToolStripMenuItem("Quit Chromalamp");
        miQuit.Click += (s, e) => ExitApp();

        menu.Items.Add(miHeader);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(miOpen);
        menu.Items.Add(miToggle);
        menu.Items.Add(miMode);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(miTest);
        menu.Items.Add(miPower);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(miStartup);
        menu.Items.Add(miQuit);
        menu.Opening += (s, e) => RefreshTray();

        tray.Icon = Icon;
        tray.Text = "Chromalamp";
        tray.ContextMenuStrip = menu;
        tray.MouseClick += (s, e) =>
        {
            if (e.Button == MouseButtons.Left) ShowMain();
        };
        tray.Visible = true;
    }

    private void RefreshTray()
    {
        if (miModes.Length == 0) return;
        for (int i = 0; i < miModes.Length; i++)
        {
            miModes[i].Text = (i == (int)settings.SyncMode ? "\u25CF  " : "     ") + ModeNames[i];
        }
        miStartup.Text = "Start with Windows: " + (settings.StartWithWindows ? "On" : "Off");
    }

    private void RegisterHotkeys()
    {
        UnregisterHotkeys();
        if (!settings.HotkeysEnabled || !IsHandleCreated) return;
        TryRegister(1, settings.ToggleHotkey, "pause and resume");
        TryRegister(2, settings.ModeHotkey, "cycling the sync mode");
    }

    private void TryRegister(int id, string text, string label)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        if (!HotkeyText.TryParse(text, out uint modifiers, out uint vk))
        {
            Log.Warn($"Hotkey '{text}' is not valid");
            return;
        }
        if (Native.RegisterHotKey(Handle, id, modifiers | Native.MOD_NOREPEAT, vk))
        {
            registeredHotkeys.Add(id);
        }
        else
        {
            Log.Warn($"Could not register {text} for {label}. Another app may already use it");
        }
    }

    private void UnregisterHotkeys()
    {
        if (IsHandleCreated)
        {
            foreach (int id in registeredHotkeys) Native.UnregisterHotKey(Handle, id);
        }
        registeredHotkeys.Clear();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Native.WM_HOTKEY)
        {
            int id = m.WParam.ToInt32();
            if (id == 1)
            {
                ToggleSync();
                Notify(engine.Active ? "Sync resumed" : "Sync paused", false);
            }
            else if (id == 2)
            {
                CycleMode();
            }
        }
        base.WndProc(ref m);
    }

    private sealed class WheelFilter : IMessageFilter
    {
        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != Native.WM_MOUSEWHEEL) return false;
            var position = Cursor.Position;
            var point = new Native.POINT { X = position.X, Y = position.Y };
            IntPtr target = Native.WindowFromPoint(point);
            if (target == IntPtr.Zero || target == m.HWnd) return false;
            Native.SendMessage(target, m.Msg, m.WParam, m.LParam);
            return true;
        }
    }
}
