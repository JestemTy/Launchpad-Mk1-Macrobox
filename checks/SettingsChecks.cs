using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

sealed class FakeStartup : IStartupRegistration
{
    public bool IsEnabled { get; private set; }
    public int Writes;
    public bool Fail;
    public void SetEnabled(bool enabled) {
        Writes++;
        if (Fail) throw new IOException("Test registration failure");
        IsEnabled = enabled;
    }
}

static class SettingsChecks
{
    static T Field<T>(Board form, string name) => (T)typeof(Board)
        .GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(form);
    static void Check(bool condition, string message) {
        if (!condition) throw new Exception(message);
    }

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        GestureChecks.Run();
        string sequenceFile = Path.Combine(Path.GetTempPath(), "MacroBoard-sequence-" + Guid.NewGuid());
        try {
            string path = sequenceFile.Replace("'", "''");
            var sequence = new Macro("Sequence", $"Set-Content -LiteralPath '{path}' -Value 'first'", 0,
                MacroKind.PowerShell, AdditionalActions: new[] {
                    new Macro("Append", $"Add-Content -LiteralPath '{path}' -Value 'second'", 0, MacroKind.PowerShell)
                });
            MacroRunner.RunAsync(sequence, CancellationToken.None).GetAwaiter().GetResult();
            Check(File.ReadAllLines(sequenceFile).SequenceEqual(new[] { "first", "second" }),
                "Sequence did not await scripts in order");
            File.Delete(sequenceFile);
            try {
                MacroRunner.RunAsync(sequence with { Action = "throw 'failure'" }, CancellationToken.None)
                    .GetAwaiter().GetResult();
                throw new Exception("Failing sequence unexpectedly succeeded");
            }
            catch (Exception ex) when (ex.Message.StartsWith("Action 1:")) { }
            Check(!File.Exists(sequenceFile), "Sequence continued after an error");
        }
        finally { if (File.Exists(sequenceFile)) File.Delete(sequenceFile); }
        string directory = Path.Combine(Path.GetTempPath(), "MacroBoard-settings-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        var startup = new FakeStartup();
        try {
            using (var form = new Board(directory, startup)) {
                form.Show();
                Application.DoEvents();
                GestureChecks.CheckEditor(form);
                var trayOption = Field<CheckBox>(form, "closeToTray");
                var startupOption = Field<CheckBox>(form, "startWithWindows");
                Check(!trayOption.Checked && !startupOption.Checked, "Options must default off");
                Check(startup.Writes == 0, "Loading must not modify startup registration");
                var effect = Field<ComboBox>(form, "pressEffect");
                Check(effect.SelectedIndex == (int)PressEffect.Flash, "Default response must be Flash");
                effect.SelectedIndex = (int)PressEffect.Dance;
                trayOption.Checked = true;
                Check(AppPreferences.Load(Path.Combine(directory, "settings.json")).PressEffect == PressEffect.Dance,
                    "Tray change must preserve lighting preference");
                typeof(Board).GetMethod("StartLighting", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(form, new object[] { 0 });
                Check(Field<System.Windows.Forms.Timer>(form, "lightTimer").Enabled, "Preview must start timer without MIDI");
                var tick = typeof(System.Windows.Forms.Timer).GetMethod("OnTick", BindingFlags.NonPublic | BindingFlags.Instance);
                for (int i = 0; i < PressLighting.FrameCount(PressEffect.Dance); i++)
                    tick.Invoke(Field<System.Windows.Forms.Timer>(form, "lightTimer"), new object[] { EventArgs.Empty });
                Check(!Field<System.Windows.Forms.Timer>(form, "lightTimer").Enabled, "Effect must finish");
                Check(Field<System.Collections.Generic.Dictionary<int, Button>>(form, "pads")[0].BackColor ==
                    System.Drawing.Color.FromArgb(39, 47, 61), "Effect must restore unassigned pad colour");
                var idle = Field<ComboBox>(form, "idleEffect");
                Check(idle.SelectedIndex == (int)IdleEffect.Off, "Idle lighting must default off");
                idle.SelectedIndex = (int)IdleEffect.Wave;
                Field<ComboBox>(form, "idleColor").SelectedIndex = 2;
                Field<ComboBox>(form, "idleSpeed").SelectedIndex = 2;
                Check(!Field<System.Windows.Forms.Timer>(form, "idleTimer").Enabled,
                    "Disconnected board must not animate without preview");
                typeof(Board).GetField("idlePreview", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(form, true);
                typeof(Board).GetMethod("ResetIdle", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(form, null);
                var idleTimer = Field<System.Windows.Forms.Timer>(form, "idleTimer");
                Check(idleTimer.Enabled && idleTimer.Interval == 80, "Idle preview must use selected speed");
                tick.Invoke(idleTimer, new object[] { EventArgs.Empty });
                Check(Field<int>(form, "idleFrame") == 0, "Idle preview must advance");
                typeof(Board).GetMethod("StartLighting", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(form, new object[] { 0 });
                tick.Invoke(idleTimer, new object[] { EventArgs.Empty });
                Check(Field<int>(form, "idleFrame") == -1, "Press response must suppress idle lighting");
                Field<CheckBox>(form, "paint").Checked = true;
                Check(!idleTimer.Enabled && !Field<System.Windows.Forms.Timer>(form, "lightTimer").Enabled,
                    "Painting must pause both animations");
                Field<CheckBox>(form, "paint").Checked = false;
                Field<CheckBox>(form, "armed").Checked = true;
                typeof(Board).GetField("idlePreview", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(form, false);
                typeof(Board).GetMethod("ResetIdle", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(form, null);
                startupOption.Checked = true;
                Check(startup.IsEnabled && startup.Writes == 1, "Startup enable failed");
                Check(AppPreferences.Load(Path.Combine(directory, "settings.json")).CloseToTray,
                    "Tray setting did not persist");
                form.Close();
                Check(!form.IsDisposed && !form.Visible, "Close should hide instead of dispose");
                Check(!Field<CancellationTokenSource>(form, "lifetime").IsCancellationRequested,
                    "Closing to tray must preserve macro execution");
                Check(Field<CheckBox>(form, "armed").Checked, "Closing to tray must preserve macros enabled");
                var icon = Field<NotifyIcon>(form, "tray");
                Check(icon.Visible, "Tray icon must be available");
                ((ToolStripMenuItem)icon.ContextMenuStrip.Items[0]).PerformClick();
                Check(form.Visible, "Tray Open should restore the window");
                form.WindowState = FormWindowState.Minimized;
                ((ToolStripMenuItem)icon.ContextMenuStrip.Items[0]).PerformClick();
                Check(form.WindowState == FormWindowState.Normal, "Restore should unminimize");
                startup.Fail = true;
                startupOption.Checked = false;
                Check(startupOption.Checked && startup.IsEnabled, "Registration failure must restore checkbox");
                startup.Fail = false;
                startupOption.Checked = false;
                Check(!startup.IsEnabled, "Startup disable failed");
                ((ToolStripMenuItem)icon.ContextMenuStrip.Items[2]).PerformClick();
                Check(form.IsDisposed, "Tray Exit must fully close the app");
            }
            using (var form = new Board(directory, startup)) {
                form.Show();
                Check(Field<CheckBox>(form, "closeToTray").Checked, "Tray preference must reload");
                Check(Field<ComboBox>(form, "pressEffect").SelectedIndex == (int)PressEffect.Dance,
                    "Lighting preference must reload");
                Check(Field<ComboBox>(form, "idleEffect").SelectedIndex == (int)IdleEffect.Wave &&
                    Field<ComboBox>(form, "idleColor").SelectedIndex == 2 &&
                    Field<ComboBox>(form, "idleSpeed").SelectedIndex == 2, "Idle preferences must reload");
                Field<CheckBox>(form, "closeToTray").Checked = false;
                Check(!Field<NotifyIcon>(form, "tray").Visible, "Disabling tray should remove icon");
                form.Close();
                Check(form.IsDisposed, "Normal Close must exit when tray disabled");
            }
            new AppPreferences(true).Save(Path.Combine(directory, "settings.json"));
            using (var form = new Board(directory, startup)) {
                var args = new FormClosingEventArgs(CloseReason.WindowsShutDown, false);
                typeof(Board).GetMethod("OnFormClosing", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(form, new object[] { args });
                Check(!args.Cancel, "Tray option must not prevent Windows shutdown");
                Check(Field<CancellationTokenSource>(form, "lifetime").IsCancellationRequested,
                    "Actual exit must cancel scripts");
                Check(!Field<NotifyIcon>(form, "tray").Visible, "Exit should remove tray icon");
            }
            Check(WindowsStartupRegistration.BuildCommand(@"C:\My App\MacroBoard.exe", "unused") ==
                "\"C:\\My App\\MacroBoard.exe\"", "Executable path must be quoted");
            Check(WindowsStartupRegistration.BuildCommand(@"C:\Program Files\dotnet\dotnet.exe", @"C:\My App\MacroBoard.dll") ==
                "\"C:\\Program Files\\dotnet\\dotnet.exe\" \"C:\\My App\\MacroBoard.dll\"", "Dotnet host launch must include DLL");
            int[] ids = System.Linq.Enumerable.Range(0, 128).Where(id => id % 16 <= 8)
                .Concat(System.Linq.Enumerable.Range(128, 8)).ToArray();
            foreach (var mode in new[] { PressEffect.Flash, PressEffect.Ripple, PressEffect.Sweep, PressEffect.Dance }) {
                foreach (int origin in new[] { 0, 120, 135 }) {
                    foreach (int id in ids) {
                        bool lit = false;
                        for (int frame = 0; frame < PressLighting.FrameCount(mode); frame++) {
                            int? c = PressLighting.ColorAt(mode, origin, id, frame, 3);
                            Check(c == null || c >= 1 && c <= 3, "Invalid MK1 colour");
                            lit |= c.HasValue;
                        }
                        Check(lit == (mode != PressEffect.Flash || id == origin), "Effect coverage incorrect");
                        Check(PressLighting.ColorAt(mode, origin, id, PressLighting.FrameCount(mode), 3) == null,
                            "Finished effect must restore saved colour");
                    }
                }
            }
            foreach (var mode in new[] { IdleEffect.Wave, IdleEffect.Chase, IdleEffect.Sparkle, IdleEffect.Dance }) {
                foreach (int id in ids) {
                    bool lit = false;
                    for (int frame = 0; frame < IdleLighting.CycleLength; frame++) {
                        int? c = IdleLighting.ColorAt(mode, id, frame, 2);
                        Check(c == null || c >= 1 && c <= 3, "Invalid idle palette");
                        lit |= c.HasValue;
                        Check(c == IdleLighting.ColorAt(mode, id, frame + IdleLighting.CycleLength, 2),
                            "Idle animation must loop");
                    }
                    Check(lit, "Idle effect must reach every pad");
                    Check(IdleLighting.ColorAt(mode, id, -1, 2) == null, "Paused idle must restore colours");
                    Check(IdleLighting.ColorAt(IdleEffect.Off, id, 0, 2) == null, "Idle Off must preserve colours");
                }
            }
            Console.WriteLine("PASS: press and idle lighting coverage, palette, preview, priority, painting pause and persistence; settings, startup and tray lifecycle.");
        }
        finally { Directory.Delete(directory, true); }
    }
}
