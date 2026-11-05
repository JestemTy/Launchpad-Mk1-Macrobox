using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;

class Checks
{
    static readonly Type Board = Assembly.Load("MacroBoard").GetType("Board");
    static object Field(object obj, string name) => Board.GetField(name,
        BindingFlags.NonPublic | BindingFlags.Instance).GetValue(obj);
    static object Call(object obj, string name, params object[] args) => Board.GetMethod(name,
        BindingFlags.NonPublic | BindingFlags.Instance).Invoke(obj, args);
    static void Check(bool condition, string message) {
        if (!condition) throw new Exception(message);
    }
    static System.Collections.Generic.IEnumerable<Control> Controls(Control root) =>
        root.Controls.Cast<Control>().SelectMany(c => new[] { c }.Concat(Controls(c)));
    static void Click(Form form, string caption) {
        var button = Controls(form).OfType<Button>().First(b => b.Text == caption);
        for (Control parent = button.Parent; parent != null; parent = parent.Parent)
            if (parent is TabPage page) ((TabControl)page.Parent).SelectedTab = page;
        button.PerformClick();
        Controls(form).OfType<TabControl>().Single().SelectedIndex = 0;
    }
    [STAThread]
    static void Main()
    {
        string directory = Path.Combine(Path.GetTempPath(), "MacroBoard-check-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        try {
            string legacy = "{\"0\":{\"Label\":\"Copy\",\"Action\":\"^c\",\"Color\":2}}";
            File.WriteAllText(Path.Combine(directory, "macros.json"), legacy);
            using (var form = (Form)Activator.CreateInstance(Board, new object[] { directory })) {
                form.Show();
                Application.DoEvents();
                Check(((CheckBox)Field(form, "armed")).Checked, "Macros should start enabled");
                Check(!Controls(form).Any(c => c.Text.Contains("preset", StringComparison.OrdinalIgnoreCase)),
                    "Preset controls should be removed");
                Check(Controls(form).OfType<Button>().Count(b => b.AccessibleName?.Contains(":") == true) == 80,
                    "All Launchpad pads should be present");
                using (var preview = new System.Drawing.Bitmap(form.Width, form.Height)) {
                    form.DrawToBitmap(preview, new System.Drawing.Rectangle(0, 0, form.Width, form.Height));
                    preview.Save(Path.Combine(AppContext.BaseDirectory, "ui-preview.png"));
                }
                Check(((TextBox)Field(form, "action")).Text == "^c", "Legacy migration failed");
                var button = Controls(form).OfType<Button>().First(b => b.Text == "&Save pad");
                ((TextBox)Field(form, "label")).Text = "Edited";
                button.PerformClick();
                var stored = JsonNode.Parse(File.ReadAllText(Path.Combine(directory, "profiles.json")));
                Check((string)stored["Profiles"]["Default"]["0"]["Label"] == "Edited", "Save failed");
                Click(form, "Undo last change");
                Check(((TextBox)Field(form, "label")).Text == "Copy", "Undo failed");

                stored = JsonNode.Parse(File.ReadAllText(Path.Combine(directory, "profiles.json")));
                stored["Profiles"]["Game"] = JsonNode.Parse("{\"0\":{\"Label\":\"Jump\",\"Action\":\" \",\"Color\":3}}");
                File.WriteAllText(Path.Combine(directory, "profiles.json"), stored.ToJsonString());
            }
            using (var form = (Form)Activator.CreateInstance(Board, new object[] { directory })) {
                form.Show();
                Application.DoEvents();
                ((CheckBox)Field(form, "armed")).Checked = true;
                ((ComboBox)Field(form, "profile")).SelectedItem = "Game";
                Check(((CheckBox)Field(form, "armed")).Checked, "Profile switch should keep macros enabled");
                Check(((TextBox)Field(form, "label")).Text == "Jump", "Profile switch failed");
                ((ComboBox)Field(form, "profile")).SelectedItem = "Default";
                Check(((TextBox)Field(form, "label")).Text == "Copy", "Profile isolation failed");
                ((CheckBox)Field(form, "armed")).Checked = false;
                ((ComboBox)Field(form, "profile")).SelectedItem = "Game";
                Check(!((CheckBox)Field(form, "armed")).Checked, "Profile switch should preserve disabled setting");
                ((ComboBox)Field(form, "profile")).SelectedItem = "Default";
                ((CheckBox)Field(form, "armed")).Checked = true;
                ((CheckBox)Field(form, "paint")).Checked = true;
                Check(!((CheckBox)Field(form, "armed")).Checked, "Paint should disarm");
                var map = Field(form, "macros");
                var snapshot = Activator.CreateInstance(map.GetType(), new[] { map });
                Board.GetField("stroke", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(form, snapshot);
                ((ComboBox)Field(form, "brush")).SelectedIndex = 1;
                Call(form, "PaintPad", 0);
                Call(form, "FinishStroke");
                var painted = JsonNode.Parse(File.ReadAllText(Path.Combine(directory, "profiles.json")));
                Check((int)painted["Profiles"]["Default"]["0"]["Color"] == 1, "Painting failed");
                Check((string)painted["Profiles"]["Default"]["0"]["Action"] == "^c", "Painting changed action");
                Click(form, "Undo last change");
                var undone = JsonNode.Parse(File.ReadAllText(Path.Combine(directory, "profiles.json")));
                Check((int)undone["Profiles"]["Default"]["0"]["Color"] == 2, "Paint undo failed");
                ((CheckBox)Field(form, "paint")).Checked = false;
                var category = (ComboBox)Field(form, "category");
                var action = (TextBox)Field(form, "action");
                string[] actions = { "^c", "notepad.exe", "https://example.com", "Write-Output 'hello'",
                    "echo hello", directory, "Hello +^%{}\r\nworld" };
                for (int index = 0; index < category.Items.Count; index++) {
                    category.SelectedIndex = index;
                    action.Text = actions[index];
                    ((TextBox)Field(form, "arguments")).Text = "\"file with spaces.txt\"";
                    Click(form, "&Save pad");
                    Call(form, "SelectPad", 0);
                    Check(category.SelectedIndex == index && action.Text == actions[index], "Category round trip failed");
                    var json = JsonNode.Parse(File.ReadAllText(Path.Combine(directory, "profiles.json")));
                    Check((string)json["Profiles"]["Default"]["0"]["Kind"] != "Legacy", "Category was not persisted");
                    if (index == 1) Check(((TextBox)Field(form, "arguments")).Text == "\"file with spaces.txt\"", "Arguments lost");
                }
                category.SelectedIndex = 2;
                action.Text = "file:///C:/Windows";
                string beforeInvalid = File.ReadAllText(Path.Combine(directory, "profiles.json"));
                Click(form, "&Save pad");
                Check(File.ReadAllText(Path.Combine(directory, "profiles.json")) == beforeInvalid, "Invalid website saved");
                Call(form, "SelectPad", 0);
            }
            using (var form = (Form)Activator.CreateInstance(Board, new object[] { directory })) {
                Check(((ComboBox)Field(form, "category")).SelectedIndex == 6, "Saved category did not reload");
                Check(((TextBox)Field(form, "action")).Text == "Hello +^%{}\r\nworld", "Saved text did not reload");
            }
            Check(new Macro("", "https://example.com", 0).EffectiveKind == MacroKind.Website, "Legacy URL inference failed");
            Check(new Macro("", "^c", 0).EffectiveKind == MacroKind.Shortcut, "Legacy shortcut inference failed");
            Check(MacroRunner.LiteralKeys("+^%{}\r\n\t") == "{+}{^}{%}{{}{}}{ENTER}{TAB}", "Literal text escaping failed");
            var app = MacroRunner.PrepareProcess(new Macro("", "notepad.exe", 0, MacroKind.Application, "\"a b.txt\"", directory));
            Check(app.FileName == "notepad.exe" && app.Arguments == "\"a b.txt\"" && app.WorkingDirectory == directory,
                "App launch arguments incorrect");
            var fileInfo = MacroRunner.PrepareProcess(new Macro("", directory, 0, MacroKind.File));
            Check(fileInfo.UseShellExecute && fileInfo.FileName == directory, "File launch incorrect");
            Check(MacroRunner.PrepareProcess(new Macro("", "https://example.com", 0, MacroKind.Website)).UseShellExecute,
                "Website launch incorrect");
            string Run(Macro macro) => Task.Run(() => MacroRunner.RunAsync(macro, CancellationToken.None)).GetAwaiter().GetResult();
            Check(Run(new Macro("", "Write-Output 'hello λ'", 0, MacroKind.PowerShell)).Contains("hello λ"), "PowerShell execution failed");
            Check(Run(new Macro("", "echo hello", 0, MacroKind.Command)).Contains("hello"), "Command execution failed");
            try { Run(new Macro("", "throw 'expected failure'", 0, MacroKind.PowerShell)); throw new Exception("Missing script error"); }
            catch (Exception ex) when (ex.Message.Contains("Exit 1")) { }
            try {
                Task.Run(() => MacroRunner.RunAsync(new Macro("", "Start-Sleep 30", 0, MacroKind.PowerShell),
                    new CancellationToken(true))).GetAwaiter().GetResult();
                throw new Exception("Missing script cancellation");
            }
            catch (Exception ex) when (ex.Message.Contains("cancelled")) { }
            Check(File.ReadAllText(Path.Combine(directory, "macros.json")) == legacy, "Legacy file changed");
            Console.WriteLine("PASS: categories, legacy migration, round trips, validation, app arguments, literal text, PowerShell, commands, errors, cancellation, defaults, profiles, undo and LED painting.");
        }
        finally { Directory.Delete(directory, true); }
    }
}
