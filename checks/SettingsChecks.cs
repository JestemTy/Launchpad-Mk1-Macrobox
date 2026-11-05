using System;
using System.IO;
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
        string directory = Path.Combine(Path.GetTempPath(), "MacroBoard-settings-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        var startup = new FakeStartup();
        try {
            using (var form = new Board(directory, startup)) {
                form.Show();
                Application.DoEvents();
                var trayOption = Field<CheckBox>(form, "closeToTray");
                var startupOption = Field<CheckBox>(form, "startWithWindows");
                Check(!trayOption.Checked && !startupOption.Checked, "Options must default off");
                Check(startup.Writes == 0, "Loading must not modify startup registration");
                trayOption.Checked = true;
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
            Console.WriteLine("PASS: settings persistence, startup toggle and failure rollback, tray hide/restore/exit, normal close, shutdown and launch path quoting.");
        }
        finally { Directory.Delete(directory, true); }
    }
}
