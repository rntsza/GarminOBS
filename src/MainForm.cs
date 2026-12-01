using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

sealed class MainForm : Form
{
    static readonly Color Night = Color.FromArgb(11, 21, 34);
    static readonly Color Panel = Color.FromArgb(21, 36, 53);
    static readonly Color Light = Color.FromArgb(226, 243, 251);
    static readonly Color Cyan = Color.FromArgb(122, 227, 252);
    static readonly Color Muted = Color.FromArgb(163, 191, 208);

    readonly Session state;
    readonly HeartRateCapture capture;
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 250 };
    readonly Label title, status, bpm, stats, urlCaption, historyStatus;
    readonly Button historyButton, portuguese, english, start, demo, stop, copy, preview;
    HistoryForm historyWindow;

    public MainForm(Session state)
    {
        this.state = state;
        capture = new HeartRateCapture(state);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        ClientSize = new Size(548, 371);
        BackColor = Night;
        ForeColor = Light;
        Font = new Font("Segoe UI", 10);
        AutoScaleMode = AutoScaleMode.Dpi;

        title = Label("", 21, FontStyle.Bold, Light, 23, 17, 210, 44);
        portuguese = MakeButton("PT", 244, 20, 52, false);
        english = MakeButton("EN", 300, 20, 52, false);
        historyButton = MakeButton("", 409, 20, 110, false);
        historyButton.Enabled = state.History != null;
        historyButton.Click += (_, __) => ShowHistory();
        portuguese.Click += (_, __) => InterfaceText.Current.Use(InterfaceText.Portuguese);
        english.Click += (_, __) => InterfaceText.Current.Use(InterfaceText.English);
        status = Label("", 10, FontStyle.Regular, Muted, 26, 66, 496, 25);
        bpm = Label("", 31, FontStyle.Bold, Cyan, 22, 94, 498, 61);
        stats = Label("", 11, FontStyle.Regular, Light, 26, 164, 496, 30);

        start = MakeButton("", 26, 208, 167, true);
        demo = MakeButton("", 204, 208, 150, false);
        stop = MakeButton("", 365, 208, 154, false);
        start.Click += (_, __) => StartCapture(false);
        demo.Click += (_, __) => StartCapture(true);
        stop.Click += (_, __) => StopCapture();

        urlCaption = Label("", 9, FontStyle.Regular, Muted, 26, 263, 496, 20);
        var address = new TextBox
        {
            Text = OverlayServer.Url, ReadOnly = true, Font = new Font("Consolas", 10),
            BackColor = Panel, ForeColor = Light, BorderStyle = BorderStyle.FixedSingle,
            Bounds = new Rectangle(26, 295, 270, 28)
        };
        Controls.Add(address);
        copy = MakeButton("", 305, 288, 91, false);
        copy.Click += (_, __) =>
        {
            try { Clipboard.SetText(OverlayServer.Url); }
            catch (System.Runtime.InteropServices.ExternalException)
            { address.Focus(); address.SelectAll(); }
        };
        preview = MakeButton("", 405, 288, 114, false);
        preview.Click += (_, __) =>
        {
            try { Process.Start(OverlayServer.Url); }
            catch (Exception error) { MessageBox.Show(error.Message, InterfaceText.Current.AppName); }
        };

        historyStatus = Label("", 9, FontStyle.Regular, Color.Salmon, 26, 335, 496, 26);
        historyStatus.AutoEllipsis = true;
        var catalog = InterfaceText.Current;
        catalog.Changed += ApplyLanguage;
        Disposed += (_, __) => catalog.Changed -= ApplyLanguage;
        timer.Tick += (_, __) => RefreshStatus();
        timer.Start();
        FormClosing += (_, __) => { timer.Stop(); StopCapture(); };
        ApplyLanguage();
    }

    void ShowHistory()
    {
        if (state.History == null)
            return;
        if (historyWindow != null && !historyWindow.IsDisposed)
        {
            historyWindow.Activate();
            return;
        }
        historyWindow = new HistoryForm(state.History);
        historyWindow.FormClosed += (_, __) => historyWindow = null;
        historyWindow.Show(this);
    }

    Label Label(string text, float size, FontStyle style, Color color, int x, int y, int width, int height)
    {
        var label = new Label
        {
            Text = text, Font = new Font("Segoe UI", size, style), ForeColor = color,
            Bounds = new Rectangle(x, y, width, height), TextAlign = ContentAlignment.MiddleLeft
        };
        Controls.Add(label);
        return label;
    }

    Button MakeButton(string text, int x, int y, int width, bool primary)
    {
        var button = new Button
        {
            Text = text, FlatStyle = FlatStyle.Flat, BackColor = primary ? Cyan : Panel,
            ForeColor = primary ? Night : Light, Bounds = new Rectangle(x, y, width, 37)
        };
        button.FlatAppearance.BorderSize = 0;
        Controls.Add(button);
        return button;
    }

    void ApplyLanguage()
    {
        var text = InterfaceText.Current;
        Text = text.AppName;
        title.Text = text.AppName;
        historyButton.Text = text.HistoryButton;
        urlCaption.Text = text.BrowserSourceUrl;
        copy.Text = text.Copy;
        preview.Text = text.Preview;
        start.Text = text.Connect;
        demo.Text = text.Demo;
        stop.Text = text.Stop;
        portuguese.BackColor = text.IsPortuguese ? Cyan : Panel;
        portuguese.ForeColor = text.IsPortuguese ? Night : Light;
        english.BackColor = text.IsPortuguese ? Panel : Cyan;
        english.ForeColor = text.IsPortuguese ? Light : Night;
        RefreshStatus();
    }

    void StartCapture(bool demoMode)
    {
        capture.Stop();
        RefreshStatus();
        capture.Start(demoMode);
        RefreshStatus();
    }

    void StopCapture()
    {
        capture.Stop();
        RefreshStatus();
    }

    void RefreshStatus()
    {
        var text = InterfaceText.Current;
        var data = state.Read();
        var elapsed = TimeSpan.FromSeconds(data.seconds);
        bpm.Text = text.BpmReading(data.bpm.HasValue ? data.bpm.Value.ToString() : "--");
        stats.Text = text.SessionStats(
            data.min.HasValue ? data.min.Value.ToString() : "--",
            data.avg.HasValue ? data.avg.Value.ToString() : "--",
            data.max.HasValue ? data.max.Value.ToString() : "--",
            (int)elapsed.TotalMinutes, elapsed.Seconds);
        status.Text = text.CaptureStatus(data.status);
        historyStatus.Text = HistoryFooter(text);
        start.Enabled = data.status == "idle" || data.status == "demo" || data.status == "error";
        demo.Enabled = data.status != "demo";
        stop.Enabled = data.status != "idle";
    }

    string HistoryFooter(InterfaceText text)
    {
        if (state.History == null)
            return text.HistoryUnavailable;
        var error = state.History.Error;
        if (error == null)
            return "";
        if (error == HistoryStore.QueueFullErrorCode)
            return text.HistorySaveFailed(text.HistoryQueueFull);
        return text.HistorySaveFailed(error);
    }
}
