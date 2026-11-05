using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Windows.Forms;
using NAudio.Midi;

record ProfileStore(string Active, Dictionary<string, Dictionary<int, Macro>> Profiles);

class Board : Form
{
    readonly string file;
    Dictionary<int, Macro> macros = new();
    Dictionary<string, Dictionary<int, Macro>> profiles = new();
    readonly string profilesFile;
    readonly string preferencesFile;
    readonly IStartupRegistration startupRegistration;
    readonly CheckBox closeToTray = new() { Text = "Close to system tray", AutoSize = true };
    readonly CheckBox startWithWindows = new() { Text = "Start with Windows", AutoSize = true };
    readonly NotifyIcon tray = new() { Text = "Launchpad Mini Macro Board", Icon = SystemIcons.Application };
    readonly ContextMenuStrip trayMenu = new();
    bool updatingPreferences, exitRequested;
    string activeProfile = "Default";
    readonly ComboBox profile = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly CheckBox paint = new() { Text = "Paint LEDs (click or drag)", AutoSize = true };
    readonly ComboBox brush = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly Stack<Dictionary<int, Macro>> undo = new();
    Dictionary<int, Macro> stroke;
    bool updatingProfiles;
    readonly Dictionary<int, Button> pads = new();
    readonly TextBox label = new(), action = new();
    readonly TextBox arguments = new(), workingDirectory = new();
    readonly ComboBox category = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly Label actionCaption = new() { AutoSize = true };
    readonly Label actionHint = new() { AutoSize = true, MaximumSize = new Size(260, 0) };
    Control argumentsCaption, folderCaption;
    Button recordButton, browseButton, folderButton;
    readonly CancellationTokenSource lifetime = new();
    readonly HashSet<int> running = new();
    static readonly (MacroKind Kind, string Name)[] categories = {
        (MacroKind.Shortcut, "Keyboard shortcut"), (MacroKind.Application, "Open app"),
        (MacroKind.Website, "Open website"), (MacroKind.PowerShell, "Run PowerShell"),
        (MacroKind.Command, "Run command"), (MacroKind.File, "Open file / folder"),
        (MacroKind.Text, "Type text")
    };
    readonly ComboBox color = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly CheckBox armed = new() { Text = "Macros enabled", AutoSize = true, Checked = true };
    readonly Label status = new() { AutoSize = false, AutoEllipsis = true, Dock = DockStyle.Bottom, Height = 38,
        Padding = new Padding(20, 10, 0, 0), Text = "Ready. Connect your Launchpad to begin." };
    readonly Label selection = new() { AutoSize = true };
    readonly ToolTip tips = new();
    readonly int[] leds = { 12, 15, 60, 63 };
    static readonly Color background = Color.FromArgb(19, 23, 32);
    static readonly Color surface = Color.FromArgb(29, 35, 47);
    static readonly Color accent = Color.FromArgb(115, 216, 204);
    readonly Color[] colors = { Color.FromArgb(39, 47, 61), Color.FromArgb(159, 62, 77),
        Color.FromArgb(40, 114, 91), Color.FromArgb(211, 161, 62) };
    MidiIn input;
    MidiOut output;
    int selected;
    volatile bool closing;

    [STAThread]
    static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.Run(new Board());
    }

    public Board(string storageDirectory = null, IStartupRegistration startupRegistration = null)
    {
        string directory = storageDirectory ?? AppContext.BaseDirectory;
        file = Path.Combine(directory, "macros.json");
        profilesFile = Path.Combine(directory, "profiles.json");
        preferencesFile = Path.Combine(directory, "settings.json");
        this.startupRegistration = startupRegistration ?? new WindowsStartupRegistration();
        Text = "Launchpad Mini Macro Board";
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 10);
        BackColor = background;
        ForeColor = Color.FromArgb(231, 237, 245);
        ClientSize = new Size(1180, 920);
        MinimumSize = new Size(1000, 780);
        StartPosition = FormStartPosition.CenterScreen;
        var header = new Panel { Dock = DockStyle.Top, Height = 90, BackColor = surface };
        header.Controls.Add(new Label { Text = "LAUNCHPAD / MACRO BOARD", AutoSize = true,
            Location = new Point(24, 16), Font = new Font("Segoe UI Semibold", 19) });
        header.Controls.Add(new Label { Text = "Your shortcuts. One touch away.", AutoSize = true,
            Location = new Point(26, 54), ForeColor = Color.FromArgb(162, 176, 196) });
        var connection = new FlowLayoutPanel { Dock = DockStyle.Right, Width = 330,
            Padding = new Padding(8, 24, 8, 8), BackColor = surface };
        header.Controls.Add(connection);
        var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(16, 9) };
        var sidebar = new Panel { Dock = DockStyle.Right, Width = 320, BackColor = surface };
        var navigation = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, BackColor = surface,
            Padding = new Padding(12, 4, 0, 4) };
        // Hide native headers; the navigation buttons use the app's dark theme.
        tabs.Appearance = TabAppearance.FlatButtons;
        tabs.ItemSize = new Size(0, 1);
        tabs.SizeMode = TabSizeMode.Fixed;
        sidebar.Controls.Add(tabs);
        sidebar.Controls.Add(navigation);
        FlowLayoutPanel Tab(string title) {
            var page = new TabPage(title) { BackColor = surface };
            var tabButton = new Button { Text = title, Width = 68, Height = 32,
                FlatStyle = FlatStyle.Flat, BackColor = title == "Assign" ? background : surface,
                ForeColor = title == "Assign" ? accent : ForeColor,
                Margin = new Padding(0, 0, 4, 0), Cursor = Cursors.Hand };
            tabButton.FlatAppearance.BorderSize = 0;
            tabButton.Click += (_, _) => tabs.SelectedTab = page;
            navigation.Controls.Add(tabButton);
            tabs.SelectedIndexChanged += (_, _) => {
                bool current = tabs.SelectedTab == page;
                tabButton.BackColor = current ? background : surface;
                tabButton.ForeColor = current ? accent : ForeColor;
            };
            var panel = new FlowLayoutPanel {
            Dock = DockStyle.Fill, AutoScroll = true, BackColor = surface,
            FlowDirection = FlowDirection.TopDown, WrapContents = false,
            Padding = new Padding(20, 12, 12, 16)
            };
            page.Controls.Add(panel);
            tabs.TabPages.Add(page);
            return panel;
        }
        var assignment = Tab("Assign");
        var profileEditor = Tab("Profiles");
        var ledEditor = Tab("LEDs");
        var settingsEditor = Tab("Settings");
        var editor = profileEditor;
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 9, ColumnCount = 9,
            Padding = new Padding(20), BackColor = background };
        Controls.Add(grid);
        Controls.Add(sidebar);
        Controls.Add(header);
        var footer = new Panel { Dock = DockStyle.Bottom, Height = 42, BackColor = surface };
        status.Dock = DockStyle.Fill;
        armed.AutoSize = false;
        armed.Dock = DockStyle.Right;
        armed.Width = 170;
        footer.Controls.Add(status);
        footer.Controls.Add(armed);
        Controls.Add(footer);
        status.BackColor = surface;
        for (int n = 0; n < 9; n++)
        {
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 9));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / 9));
        }
        Label Field(string caption, Control control, Label heading = null)
        {
            heading ??= new Label { AutoSize = true };
            heading.Text = caption;
            heading.Margin = new Padding(0, 10, 0, 4);
            heading.ForeColor = Color.FromArgb(162, 176, 196);
            editor.Controls.Add(heading);
            control.Width = 260;
            control.Margin = new Padding(0, 0, 0, 4);
            control.BackColor = background;
            control.ForeColor = ForeColor;
            if (control is TextBox box) box.BorderStyle = BorderStyle.FixedSingle;
            if (control is ComboBox combo) combo.FlatStyle = FlatStyle.Flat;
            control.AccessibleName = caption.Replace("&", "");
            editor.Controls.Add(control);
            return heading;
        }
        Button Command(string caption, Action work, Control parent = null)
        {
            var button = new Button { Text = caption, Width = parent == null ? 260 : 144,
                Height = 34, FlatStyle = FlatStyle.Flat, BackColor = background,
                ForeColor = ForeColor, Margin = new Padding(0, 4, 8, 0), Cursor = Cursors.Hand };
            button.FlatAppearance.BorderColor = Color.FromArgb(65, 79, 99);
            if (caption == "&Save pad") { button.BackColor = accent; button.ForeColor = background; }
            button.Click += (_, _) => Guard(work);
            (parent ?? editor).Controls.Add(button);
            return button;
        }
        void Section(string title)
        {
            editor.Controls.Add(new Label { Text = title, AutoSize = true,
                Font = new Font("Segoe UI Semibold", 11), ForeColor = accent,
                Margin = new Padding(0, 16, 0, 6) });
        }
        Command("Connect", Connect, connection);
        Command("Disconnect", Disconnect, connection);
        Section("PROFILE");
        Field("Game / &profile", profile);
        profile.SelectedIndexChanged += (_, _) => Guard(() => {
            if (updatingProfiles || profile.SelectedItem is not string name) return;
            if (name == activeProfile) return;
            paint.Checked = false;
            PersistProfiles(profiles, name);
            activeProfile = name;
            macros = profiles[name];
            undo.Clear();
            SelectPad(selected);
            PaintPads();
            status.Text = $"Loaded {name}. Macros {(armed.Checked ? "enabled" : "disabled")}.";
        });
        Command("New game profile...", () => CreateProfile(false));
        Command("Duplicate profile...", () => CreateProfile(true));
        Command("Delete profile", () => {
            if (profiles.Count == 1) throw new Exception("Keep at least one profile.");
            if (MessageBox.Show(this, $"Delete '{activeProfile}' and its mappings?", "Delete profile",
                MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            var updated = new Dictionary<string, Dictionary<int, Macro>>(profiles);
            updated.Remove(activeProfile);
            string next = updated.Keys.First();
            PersistProfiles(updated, next);
            profiles = updated;
            activeProfile = next;
            macros = profiles[next];
            undo.Clear();
            RefreshProfiles();
            SelectPad(selected);
            PaintPads();
        });
        editor = ledEditor;
        Section("LED STUDIO");
        brush.Items.AddRange(new object[] { "Off", "Red", "Green", "Amber" });
        brush.SelectedIndex = 2;
        Field("LED paint colour", brush);
        editor.Controls.Add(paint);
        paint.CheckedChanged += (_, _) => { if (paint.Checked) armed.Checked = false; };
        armed.CheckedChanged += (_, _) => { if (armed.Checked) paint.Checked = false; };
        Command("Undo last change", () => {
            if (undo.Count == 0) { status.Text = "Nothing to undo."; return; }
            var previous = undo.Peek();
            Commit(previous);
            undo.Pop();
            SelectPad(selected);
            status.Text = "Change undone.";
        });
        editor = assignment;
        Section("ASSIGN MACRO");
        editor.Controls.Add(selection);
        Field("&Label", label);
        Field("&Category", category);
        category.Items.AddRange(categories.Select(c => (object)c.Name).ToArray());
        category.SelectedIndexChanged += (_, _) => UpdateActionEditor();
        Field("Action", action, actionCaption);
        actionHint.ForeColor = Color.FromArgb(162, 176, 196);
        actionHint.Margin = new Padding(0, 4, 0, 8);
        editor.Controls.Add(actionHint);
        recordButton = Command("Record shortcut", RecordShortcut);
        browseButton = Command("Browse…", BrowseTarget);
        folderButton = Command("Choose folder…", () => {
            using var dialog = new FolderBrowserDialog();
            if (dialog.ShowDialog(this) == DialogResult.OK) action.Text = dialog.SelectedPath;
        });
        argumentsCaption = Field("Arguments (optional)", arguments);
        folderCaption = Field("Working folder (optional)", workingDirectory);
        color.Items.AddRange(new object[] { "Off", "Red", "Green", "Amber" });
        Field("LED colour", color);
        Command("&Save pad", () => {
            var macro = new Macro(label.Text, action.Text, color.SelectedIndex,
                categories[category.SelectedIndex].Kind,
                arguments.Visible ? arguments.Text : "", workingDirectory.Visible ? workingDirectory.Text : "");
            MacroRunner.Validate(macro);
            var updated = new Dictionary<int, Macro>(macros) {
                [selected] = macro
            };
            Save(updated);
        });
        Command("Clear pad", () => {
            var updated = new Dictionary<int, Macro>(macros);
            updated.Remove(selected);
            Save(updated);
            SelectPad(selected);
        });
        editor.Controls.Add(new Label {
            AutoSize = true,
            MaximumSize = new Size(260, 0), ForeColor = Color.FromArgb(162, 176, 196),
            Margin = new Padding(0, 10, 0, 0),
            Text = "Choose a category, add your action and save.\n\nMacros are enabled by default. Use the hardware pads to run them."
        });
        for (int row = 0; row < 9; row++)
        for (int col = 0; col < 9; col++)
        {
            if (row == 0 && col == 8) continue;
            int id = row == 0 ? 128 + col : (row - 1) * 16 + col;
            var button = new Button { Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat,
                Margin = new Padding(4), Cursor = Cursors.Hand, UseMnemonic = false,
                Font = new Font("Segoe UI Semibold", 10), AutoEllipsis = true };
            button.Click += (_, _) => { if (!paint.Checked) SelectPad(id); };
            button.MouseDown += (_, e) => {
                if (!paint.Checked || e.Button != MouseButtons.Left) return;
                stroke = new(macros);
                PaintAtCursor();
            };
            button.MouseMove += (_, e) => {
                if (stroke != null && e.Button == MouseButtons.Left) PaintAtCursor();
            };
            button.MouseUp += (_, _) => Guard(FinishStroke);
            pads[id] = button;
            grid.Controls.Add(button, col, row);
        }
        Guard(() => {
            if (File.Exists(profilesFile)) {
                var store = JsonSerializer.Deserialize<ProfileStore>(File.ReadAllText(profilesFile));
                if (store?.Profiles == null || store.Profiles.Count == 0 ||
                    !store.Profiles.ContainsKey(store.Active)) throw new Exception("Invalid profiles file.");
                foreach (var map in store.Profiles.Values) Validate(map);
                profiles = store.Profiles;
                activeProfile = store.Active;
                macros = profiles[activeProfile];
            }
            else if (File.Exists(file))
                macros = JsonSerializer.Deserialize<Dictionary<int, Macro>>(
                    File.ReadAllText(file)) ?? new();
            Validate(macros);
        });
        if (profiles.Count == 0) profiles[activeProfile] = macros;
        RefreshProfiles();
        SelectPad(0);
        PaintPads();
        editor = settingsEditor;
        Section("APP SETTINGS");
        editor.Controls.Add(closeToTray);
        editor.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(260, 0),
            Text = "Keep macros running when you close the window. Open or exit the app from its tray icon.",
            ForeColor = Color.FromArgb(162, 176, 196), Margin = new Padding(0, 6, 0, 18) });
        editor.Controls.Add(startWithWindows);
        editor.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(260, 0),
            Text = "Launch this copy of the app when you sign in to Windows.",
            ForeColor = Color.FromArgb(162, 176, 196), Margin = new Padding(0, 6, 0, 18) });
        Command("Exit app", ExitApp);
        trayMenu.Items.Add("Open Macro Board", null, (_, _) => RestoreFromTray());
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("Exit", null, (_, _) => ExitApp());
        tray.ContextMenuStrip = trayMenu;
        tray.DoubleClick += (_, _) => RestoreFromTray();
        Guard(() => closeToTray.Checked = AppPreferences.Load(preferencesFile).CloseToTray);
        Guard(() => startWithWindows.Checked = this.startupRegistration.IsEnabled);
        tray.Visible = closeToTray.Checked;
        closeToTray.CheckedChanged += (_, _) => {
            if (updatingPreferences) return;
            try {
                new AppPreferences(closeToTray.Checked).Save(preferencesFile);
                tray.Visible = closeToTray.Checked;
                status.Text = "Tray preference saved.";
            }
            catch (Exception ex) {
                updatingPreferences = true;
                closeToTray.Checked = !closeToTray.Checked;
                updatingPreferences = false;
                status.Text = $"Could not save tray preference: {ex.Message}";
            }
        };
        startWithWindows.CheckedChanged += (_, _) => {
            if (updatingPreferences) return;
            try {
                this.startupRegistration.SetEnabled(startWithWindows.Checked);
                status.Text = startWithWindows.Checked ? "Windows startup enabled." : "Windows startup disabled.";
            }
            catch (Exception ex) {
                updatingPreferences = true;
                startWithWindows.Checked = !startWithWindows.Checked;
                updatingPreferences = false;
                status.Text = $"Could not update Windows startup: {ex.Message}";
            }
        };
    }

    void RestoreFromTray()
    {
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
    }

    void ExitApp()
    {
        exitRequested = true;
        Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (e.Cancel) return;
        if (e.CloseReason == CloseReason.UserClosing && closeToTray.Checked && !exitRequested) {
            tray.Visible = true;
            e.Cancel = true;
            Hide();
            return;
        }
        closing = true;
        lifetime.Cancel();
        Guard(Disconnect);
        tray.Visible = false;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) {
            if (!closing) {
                closing = true;
                lifetime.Cancel();
                Guard(Disconnect);
            }
            tray.Dispose();
            trayMenu.Dispose();
            tips.Dispose();
        }
        base.Dispose(disposing);
    }

    void UpdateActionEditor()
    {
        if (category.SelectedIndex < 0) return;
        var kind = categories[category.SelectedIndex].Kind;
        bool script = kind is MacroKind.PowerShell or MacroKind.Command;
        action.Multiline = script || kind == MacroKind.Text;
        action.AcceptsReturn = action.Multiline;
        action.ScrollBars = action.Multiline ? ScrollBars.Vertical : ScrollBars.None;
        action.Height = action.Multiline ? 150 : 28;
        action.Font = new Font(script ? "Consolas" : "Segoe UI", 10);
        actionCaption.Text = kind switch {
            MacroKind.Shortcut => "Shortcut", MacroKind.Website => "Website address",
            MacroKind.Application => "App path or executable", MacroKind.PowerShell => "PowerShell code",
            MacroKind.Command => "Command", MacroKind.File => "File or folder path", _ => "Text to type"
        };
        action.AccessibleName = actionCaption.Text;
        action.PlaceholderText = kind switch {
            MacroKind.Shortcut => "Ctrl+C → ^c", MacroKind.Website => "https://example.com",
            MacroKind.Application => "notepad.exe", MacroKind.PowerShell => "Get-Date",
            MacroKind.Command => "echo Hello", MacroKind.File => @"C:\Users\Public", _ => "Type your text here…"
        };
        actionHint.Text = kind switch {
            MacroKind.Shortcut => "Record keys, or use ^ Ctrl · % Alt · + Shift.",
            MacroKind.Application => "Launch an app, with optional arguments.",
            MacroKind.Website => "Opens in your default browser.",
            MacroKind.PowerShell => "Runs in Windows PowerShell. Scripts stop after 60 seconds.",
            MacroKind.Command => "Runs with cmd.exe. Commands stop after 60 seconds.",
            MacroKind.File => "Opens with the default app or File Explorer.",
            _ => "Types literal text into the focused app. Symbols are preserved."
        };
        recordButton.Visible = kind == MacroKind.Shortcut;
        browseButton.Visible = kind is MacroKind.Application or MacroKind.File;
        folderButton.Visible = kind == MacroKind.File;
        arguments.Visible = argumentsCaption.Visible = kind == MacroKind.Application;
        workingDirectory.Visible = folderCaption.Visible = script || kind == MacroKind.Application;
    }

    void BrowseTarget()
    {
        using var dialog = new OpenFileDialog {
            Filter = categories[category.SelectedIndex].Kind == MacroKind.Application
                ? "Applications (*.exe;*.lnk)|*.exe;*.lnk|All files (*.*)|*.*" : "All files (*.*)|*.*",
            Title = "Choose macro target"
        };
        if (dialog.ShowDialog(this) == DialogResult.OK) {
            action.Text = dialog.FileName;
            if (string.IsNullOrWhiteSpace(label.Text)) label.Text = Path.GetFileNameWithoutExtension(dialog.FileName);
        }
    }

    async void RunMacro(int id, Macro macro)
    {
        if (!running.Add(id)) { status.Text = "This pad is still running."; return; }
        string name = string.IsNullOrWhiteSpace(macro.Label) ? PadName(id) : macro.Label;
        status.Text = $"Running {name}…";
        try {
            string result = await MacroRunner.RunAsync(macro, lifetime.Token);
            if (!closing) {
                status.Text = $"{name}: {result.ReplaceLineEndings(" ")}";
                tips.SetToolTip(status, result);
            }
        }
        catch (Exception ex) {
            if (!closing) { status.Text = $"{name}: {ex.Message.ReplaceLineEndings(" ")}"; tips.SetToolTip(status, ex.Message); }
        }
        finally { running.Remove(id); }
    }

    void Guard(Action work)
    {
        try { work(); }
        catch (Exception ex) { status.Text = ex.Message; }
    }

    void SelectPad(int id)
    {
        selected = id;
        macros.TryGetValue(id, out var macro);
        label.Text = macro?.Label ?? "";
        action.Text = macro?.Action ?? "";
        arguments.Text = macro?.Arguments ?? "";
        workingDirectory.Text = macro?.WorkingDirectory ?? "";
        category.SelectedIndex = Array.FindIndex(categories, c => c.Kind == (macro?.EffectiveKind ?? MacroKind.Shortcut));
        UpdateActionEditor();
        color.SelectedIndex = macro?.Color ?? 2;
        Text = $"Launchpad Mini · Pad {id}";
        selection.Text = $"Selected: {PadName(id)}";
        foreach (var (key, button) in pads)
        {
            button.FlatAppearance.BorderSize = key == id ? 3 : 1;
            button.FlatAppearance.BorderColor = key == id ? accent : Color.FromArgb(60, 72, 91);
        }
    }

    void Save(Dictionary<int, Macro> updated)
    {
        var previous = new Dictionary<int, Macro>(macros);
        Commit(updated);
        undo.Push(previous);
        status.Text = "Saved";
    }

    void Validate(Dictionary<int, Macro> map)
    {
        if (map == null || map.Any(p => !pads.ContainsKey(p.Key) || p.Value == null ||
            p.Value.Color < 0 || p.Value.Color > 3 || p.Value.Action == null))
            throw new Exception("Invalid saved mappings.");
        foreach (var macro in map.Values)
            if (!Enum.IsDefined(macro.Kind)) throw new Exception("Invalid macro category.");
    }

    void PersistProfiles(Dictionary<string, Dictionary<int, Macro>> updated, string active)
    {
        string temp = profilesFile + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(new ProfileStore(active, updated),
            new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, profilesFile, true);
    }

    void Commit(Dictionary<int, Macro> updated)
    {
        var all = new Dictionary<string, Dictionary<int, Macro>>(profiles) { [activeProfile] = updated };
        PersistProfiles(all, activeProfile);
        profiles = all;
        macros = updated;
        PaintPads();
    }

    void RefreshProfiles()
    {
        updatingProfiles = true;
        profile.Items.Clear();
        profile.Items.AddRange(profiles.Keys.Select(n => (object)n).ToArray());
        profile.SelectedItem = activeProfile;
        updatingProfiles = false;
    }

    void CreateProfile(bool duplicate)
    {
        using var dialog = new Form { Text = "Game profile name", ClientSize = new Size(350, 110),
            StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false };
        var name = new TextBox { Left = 15, Top = 15, Width = 320, AccessibleName = "Profile name" };
        var ok = new Button { Text = "Create", Left = 240, Top = 55, DialogResult = DialogResult.OK };
        dialog.Controls.AddRange(new Control[] { name, ok });
        dialog.AcceptButton = ok;
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        string title = name.Text.Trim();
        if (title.Length == 0 || profiles.Keys.Any(n => n.Equals(title, StringComparison.OrdinalIgnoreCase)))
            throw new Exception("Choose a nonempty, unique profile name.");
        var updated = new Dictionary<string, Dictionary<int, Macro>>(profiles) {
            [title] = duplicate ? new(macros) : new()
        };
        PersistProfiles(updated, title);
        profiles = updated;
        activeProfile = title;
        macros = profiles[title];
        paint.Checked = false;
        undo.Clear();
        RefreshProfiles();
        SelectPad(selected);
        PaintPads();
        status.Text = $"Loaded {title}. Macros {(armed.Checked ? "enabled" : "disabled")}.";
    }

    void PaintAtCursor()
    {
        foreach (var (id, button) in pads) {
            if (!button.RectangleToScreen(button.ClientRectangle).Contains(Cursor.Position)) continue;
            PaintPad(id);
            break;
        }
    }

    void PaintPad(int id)
    {
        macros.TryGetValue(id, out var current);
        macros[id] = current == null ? new("", "", brush.SelectedIndex) : current with { Color = brush.SelectedIndex };
        Guard(PaintPads);
    }

    void FinishStroke()
    {
        if (stroke == null) return;
        var before = stroke;
        stroke = null;
        var painted = new Dictionary<int, Macro>(macros);
        macros = before;
        profiles[activeProfile] = before;
        Save(painted);
        SelectPad(selected);
        status.Text = "LED colours saved.";
    }

    void PaintPads()
    {
        foreach (var (id, button) in pads)
        {
            macros.TryGetValue(id, out var macro);
            int c = macro?.Color ?? 0;
            string name = PadName(id);
            button.Text = string.IsNullOrEmpty(macro?.Label) ? name : macro.Label;
            button.AccessibleName = $"{name}: {macro?.Label ?? "Unassigned"}";
            string kind = macro == null ? "Unassigned" : categories.First(c => c.Kind == macro.EffectiveKind).Name;
            button.AccessibleDescription = $"{kind}: {macro?.Action}";
            tips.SetToolTip(button, $"{name} · {kind}\n{macro?.Label}\n{macro?.Action}");
            button.BackColor = colors[c];
            button.ForeColor = c == 3 ? Color.Black : Color.White;
            int command = id >= 128 ? 0xB0 : 0x90;
            int number = id >= 128 ? id - 24 : id;
            output?.Send(command | (number << 8) | (leds[c] << 16));
        }
    }

    static string PadName(int id) => id >= 128 ? $"Top {id - 127}" :
        id % 16 == 8 ? $"Side {id / 16 + 1}" : $"{id / 16 + 1},{id % 16 + 1}";

    void RecordShortcut()
    {
        using var dialog = new Form {
            Text = "Record shortcut", ClientSize = new Size(440, 150),
            StartPosition = FormStartPosition.CenterParent, KeyPreview = true,
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false,
            MinimizeBox = false, Font = Font
        };
        var prompt = new Label { Dock = DockStyle.Fill, Padding = new Padding(16),
            Text = "Press a key with optional Ctrl, Alt or Shift.\nExample: hold Ctrl and press C.\n\nEscape cancels. Windows-key shortcuts are not supported." };
        dialog.Controls.Add(prompt);
        string captured = null, caption = null;
        dialog.KeyDown += (_, e) => {
            e.SuppressKeyPress = true;
            if (e.KeyCode == Keys.Escape) { dialog.Close(); return; }
            if (e.KeyCode is Keys.ControlKey or Keys.ShiftKey or Keys.Menu) return;
            string key = ShortcutKey(e.KeyCode);
            if (key == null) {
                prompt.Text = "That key is not supported. Try a letter, number, function key,\narrow, Enter, Tab, Space or Delete. Escape cancels.";
                return;
            }
            captured = (e.Control ? "^" : "") + (e.Alt ? "%" : "") + (e.Shift ? "+" : "") + key;
            caption = (e.Control ? "Ctrl+" : "") + (e.Alt ? "Alt+" : "") + (e.Shift ? "Shift+" : "") + e.KeyCode;
            dialog.DialogResult = DialogResult.OK;
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        action.Text = captured;
        if (string.IsNullOrWhiteSpace(label.Text)) label.Text = caption;
        status.Text = $"Recorded {caption}. Choose Save pad to keep it.";
    }

    internal static string ShortcutKey(Keys key)
    {
        if (key >= Keys.A && key <= Keys.Z) return key.ToString().ToLowerInvariant();
        if (key >= Keys.D0 && key <= Keys.D9) return ((int)key - (int)Keys.D0).ToString();
        if (key >= Keys.F1 && key <= Keys.F24) return "{" + key + "}";
        return key switch {
            Keys.Enter => "{ENTER}", Keys.Tab => "{TAB}", Keys.Space => " ",
            Keys.Back => "{BACKSPACE}", Keys.Delete => "{DELETE}",
            Keys.Insert => "{INSERT}", Keys.Home => "{HOME}", Keys.End => "{END}",
            Keys.PageUp => "{PGUP}", Keys.PageDown => "{PGDN}",
            Keys.Up => "{UP}", Keys.Down => "{DOWN}", Keys.Left => "{LEFT}",
            Keys.Right => "{RIGHT}", Keys.PrintScreen => "{PRTSC}", _ => null
        };
    }

    void Connect()
    {
        Disconnect();
        try
        {
            int Find(int count, Func<int, string> name) =>
                Enumerable.Range(0, count).FirstOrDefault(i => name(i).Contains(
                    "Launchpad", StringComparison.OrdinalIgnoreCase), -1);
            int i = Find(MidiIn.NumberOfDevices, n => MidiIn.DeviceInfo(n).ProductName);
            int o = Find(MidiOut.NumberOfDevices, n => MidiOut.DeviceInfo(n).ProductName);
            if (i < 0 || o < 0) throw new Exception("Launchpad MIDI ports not found.");
            output = new MidiOut(o);
            output.Send(0xB0);
            output.Send(0xB0 | (1 << 16));
            input = new MidiIn(i);
            var source = input;
            input.MessageReceived += (_, e) => {
                if (closing || !IsHandleCreated) return;
                try {
                    BeginInvoke(new Action(() => Guard(() => {
                        if (source != input) return;
                        int type = e.RawMessage & 255;
                        int number = (e.RawMessage >> 8) & 127;
                        int value = (e.RawMessage >> 16) & 127;
                        if (value == 0 || (type != 0x90 && type != 0xB0)) return;
                        int id = type == 0xB0 ? number + 24 : number;
                        status.Text = $"Pressed {id}";
                        if (!armed.Checked || !macros.TryGetValue(id, out var macro) ||
                            string.IsNullOrEmpty(macro.Action)) return;
                        RunMacro(id, macro);
                    })));
                }
                catch (InvalidOperationException) { }
            };
            input.Start();
            PaintPads();
            armed.Checked = true;
            status.Text = "Launchpad connected. Macros enabled.";
        }
        catch { Guard(Disconnect); throw; }
    }

    void Disconnect()
    {
        armed.Checked = false;
        var oldInput = input;
        var oldOutput = output;
        input = null;
        output = null;
        try { oldInput?.Dispose(); }
        finally {
            try { oldOutput?.Send(0xB0); }
            finally { oldOutput?.Dispose(); }
        }
        status.Text = "Disconnected";
    }
}
