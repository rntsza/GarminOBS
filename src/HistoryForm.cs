using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed class HistoryForm : Form
{
    static readonly Color Background = Color.FromArgb(11, 21, 34);
    static readonly Color Panel = Color.FromArgb(21, 36, 53);
    static readonly Color TextColor = Color.FromArgb(226, 243, 251);
    readonly HistoryStore history;
    readonly DataGridView sessions = CreateGrid();
    readonly DataGridView readings = CreateGrid();
    readonly TextBox filter = new TextBox { Width = 180, MaxLength = 120 };
    readonly TextBox context = new TextBox { Width = 240, MaxLength = 120 };
    readonly Label filterLabel = new Label { AutoSize = true, Margin = new Padding(2, 8, 5, 0) };
    readonly Label contextLabel = new Label { AutoSize = true, Margin = new Padding(2, 8, 5, 0) };
    readonly Label summary = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
    readonly Button refresh, folder, save, export;
    List<HistorySession> entries = new List<HistorySession>();
    int reloadVersion, selectionVersion;
    bool filling;

    public HistoryForm(HistoryStore history)
    {
        this.history = history;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        ClientSize = new Size(940, 610);
        MinimumSize = new Size(790, 510);
        Font = new Font("Segoe UI", 10);
        BackColor = Background;
        ForeColor = TextColor;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(12) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 51));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 49));

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        actions.Controls.Add(filterLabel);
        filter.Margin = new Padding(0, 5, 12, 0);
        actions.Controls.Add(filter);
        refresh = Button("");
        folder = Button("");
        actions.Controls.Add(refresh);
        actions.Controls.Add(folder);
        layout.Controls.Add(actions, 0, 0);

        AddColumn(sessions, 160);
        AddColumn(sessions, 145);
        AddColumn(sessions, 78);
        AddColumn(sessions, 48);
        AddColumn(sessions, 58);
        AddColumn(sessions, 48);
        AddColumn(sessions, 73);
        AddColumn(sessions, 90);
        AddColumn(sessions, 120);
        layout.Controls.Add(sessions, 0, 1);

        layout.Controls.Add(summary, 0, 2);
        var contextBar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        contextBar.Controls.Add(contextLabel);
        context.Margin = new Padding(0, 5, 8, 0);
        contextBar.Controls.Add(context);
        save = Button("");
        export = Button("");
        contextBar.Controls.Add(save);
        contextBar.Controls.Add(export);
        layout.Controls.Add(contextBar, 0, 3);
        AddColumn(readings, 250);
        AddColumn(readings, 100);
        AddColumn(readings, 180);
        layout.Controls.Add(readings, 0, 4);
        Controls.Add(layout);

        ApplyChrome();
        var catalog = InterfaceText.Current;
        catalog.Changed += OnLanguageChanged;
        Disposed += (_, __) => catalog.Changed -= OnLanguageChanged;
        Shown += async (_, __) => await ReloadAsync(null);
        refresh.Click += async (_, __) => await ReloadAsync(SelectedId());
        sessions.SelectionChanged += async (_, __) => { if (!filling) await ShowReadingsAsync(); };
        filter.TextChanged += async (_, __) => { Populate(null); await ShowReadingsAsync(); };
        save.Click += async (_, __) => await SaveAsync();
        export.Click += async (_, __) => await ExportAsync();
        folder.Click += (_, __) =>
        {
            try { System.Diagnostics.Process.Start("explorer.exe", "\"" + Path.GetDirectoryName(history.FilePath) + "\""); }
            catch (Exception error) { ShowError(error); }
        };
        UpdateActions(false);
    }

    async void OnLanguageChanged()
    {
        if (IsDisposed)
            return;
        ApplyChrome();
        await ReloadAsync(SelectedId());
    }

    void ApplyChrome()
    {
        var text = InterfaceText.Current;
        Text = text.HistoryTitle;
        filterLabel.Text = text.Filter;
        refresh.Text = text.Refresh;
        folder.Text = text.OpenDatabaseFolder;
        contextLabel.Text = text.SessionContext;
        save.Text = text.SaveContext;
        export.Text = text.ExportCsv;
        sessions.Columns[0].HeaderText = text.ColumnStart;
        sessions.Columns[1].HeaderText = text.ColumnContext;
        sessions.Columns[2].HeaderText = text.ColumnDuration;
        sessions.Columns[3].HeaderText = text.ColumnMinimum;
        sessions.Columns[4].HeaderText = text.ColumnAverage;
        sessions.Columns[5].HeaderText = text.ColumnMaximum;
        sessions.Columns[6].HeaderText = text.ColumnReadings;
        sessions.Columns[7].HeaderText = text.ColumnSituation;
        sessions.Columns[8].HeaderText = text.ColumnDevice;
        readings.Columns[0].HeaderText = text.ColumnLocalTime;
        readings.Columns[1].HeaderText = text.ColumnBpm;
        readings.Columns[2].HeaderText = text.ColumnElapsed;
    }

    string SelectedId()
    {
        return sessions.CurrentRow == null ? null : (string)sessions.CurrentRow.Tag;
    }

    async Task ReloadAsync(string selected)
    {
        var request = ++reloadVersion;
        summary.Text = InterfaceText.Current.LoadingSessions;
        try
        {
            var data = await Task.Run(() => history.Sessions());
            if (IsDisposed || request != reloadVersion) return;
            entries = data;
            Populate(selected);
            await ShowReadingsAsync();
        }
        catch (Exception error) { ShowError(error); }
    }

    void Populate(string selected)
    {
        var text = InterfaceText.Current;
        var term = filter.Text.Trim();
        filling = true;
        try
        {
            sessions.Rows.Clear();
            foreach (var entry in entries)
            {
                var date = text.SessionTimestamp(entry.Start);
                if (term.Length > 0 && entry.Context.IndexOf(term, StringComparison.CurrentCultureIgnoreCase) < 0
                    && date.IndexOf(term, StringComparison.CurrentCultureIgnoreCase) < 0
                    && entry.Device.IndexOf(term, StringComparison.CurrentCultureIgnoreCase) < 0)
                    continue;
                var row = sessions.Rows[sessions.Rows.Add(date, entry.Context, Duration(entry.DurationMs),
                    entry.Min, entry.Average.ToString("0.#"), entry.Max, entry.Count, text.Situation(entry.Status), entry.Device)];
                row.Tag = entry.Id;
            }
            var rowToSelect = sessions.Rows.Cast<DataGridViewRow>().FirstOrDefault(row => (string)row.Tag == selected);
            if (rowToSelect != null) sessions.CurrentCell = rowToSelect.Cells[0];
            else if (sessions.Rows.Count > 0) sessions.CurrentCell = sessions.Rows[0].Cells[0];
        }
        finally { filling = false; }
    }

    async Task ShowReadingsAsync()
    {
        var text = InterfaceText.Current;
        var id = SelectedId();
        var request = ++selectionVersion;
        var entry = entries.FirstOrDefault(item => item.Id == id);
        readings.Rows.Clear();
        UpdateActions(entry != null);
        context.Text = entry == null ? "" : entry.Context;
        if (entry == null)
        {
            summary.Text = entries.Count == 0 ? text.NoSessions : text.NoFilterMatch;
            return;
        }

        summary.Text = text.LoadingReadings;
        try
        {
            var rows = await Task.Run(() => history.Latest(id));
            if (IsDisposed || request != selectionVersion) return;
            foreach (var row in rows)
                readings.Rows.Add(text.ReadingTimestamp(row.At), row.Bpm, Duration(row.ElapsedMs));
            summary.Text = rows.Count < entry.Count
                ? text.LatestReadings(rows.Count, entry.Count)
                : text.SavedReadings(rows.Count);
        }
        catch (Exception error) { ShowError(error); }
    }

    async Task SaveAsync()
    {
        var id = SelectedId();
        if (id == null) return;
        var label = context.Text;
        save.Enabled = false;
        try
        {
            await Task.Run(() => history.SetContext(id, label));
            if (!IsDisposed) await ReloadAsync(id);
        }
        catch (Exception error) { ShowError(error); }
        finally { if (!IsDisposed) save.Enabled = SelectedId() != null; }
    }

    async Task ExportAsync()
    {
        var text = InterfaceText.Current;
        var id = SelectedId();
        var entry = entries.FirstOrDefault(item => item.Id == id);
        if (entry == null) return;
        using (var dialog = new SaveFileDialog
        {
            Filter = text.CsvFileFilter, DefaultExt = "csv", AddExtension = true,
            FileName = "garmin-" + entry.Start.ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture) + ".csv"
        })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var path = dialog.FileName;
            if (!String.Equals(Path.GetExtension(path), ".csv", StringComparison.OrdinalIgnoreCase))
            {
                summary.Text = InterfaceText.Current.ChooseCsvExtension;
                return;
            }
            export.Enabled = false;
            try
            {
                await Task.Run(() => history.Export(id, path));
                if (!IsDisposed) summary.Text = InterfaceText.Current.CsvExported;
            }
            catch (Exception error) { ShowError(error); }
            finally { if (!IsDisposed) export.Enabled = SelectedId() != null; }
        }
    }

    void UpdateActions(bool enabled)
    {
        context.Enabled = save.Enabled = export.Enabled = enabled;
    }

    void ShowError(Exception error)
    {
        if (!IsDisposed)
            summary.Text = error.Message;
    }

    static string Duration(long milliseconds)
    {
        var span = TimeSpan.FromMilliseconds(milliseconds);
        return String.Format("{0:00}:{1:00}:{2:00}", (int)span.TotalHours, span.Minutes, span.Seconds);
    }

    static Button Button(string text)
    {
        return new Button
        {
            Text = text, AutoSize = true, Height = 32, BackColor = Panel,
            ForeColor = TextColor, FlatStyle = FlatStyle.Flat
        };
    }

    static DataGridView CreateGrid()
    {
        return new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
            BackgroundColor = Background, GridColor = Panel, EnableHeadersVisualStyles = false,
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = Panel, ForeColor = TextColor },
            DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Background, ForeColor = TextColor, SelectionBackColor = Color.FromArgb(35, 69, 89),
                SelectionForeColor = TextColor
            }
        };
    }

    static void AddColumn(DataGridView grid, int weight)
    {
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable
        });
    }
}
