using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

static class GestureChecks
{
    internal static void CheckEditor(Board form)
    {
        T Field<T>(string name) => (T)typeof(Board).GetField(name,
            BindingFlags.NonPublic | BindingFlags.Instance).GetValue(form);
        System.Collections.Generic.IEnumerable<Control> Descendants(Control parent) =>
            parent.Controls.Cast<Control>().SelectMany(c => new[] { c }.Concat(Descendants(c)));
        void Click(string text) => Descendants(form).OfType<Button>().Single(b => b.Text == text).PerformClick();
        var trigger = Field<ComboBox>("gesture");
        // Select Assign so PerformClick exercises the real visible buttons.
        Click("Assign");
        for (int i = 0; i < 3; i++) {
            trigger.SelectedIndex = i;
            Field<TextBox>("label").Text = "Gesture " + i;
            Field<TextBox>("action").Text = "^" + (char)('a' + i);
            Click("&Save pad");
        }
        var map = Field<Dictionary<int, Macro>>("macros");
        if (map[0].Action != "^a" || map[0].DoublePress?.Action != "^b" || map[0].Hold?.Action != "^c")
            throw new Exception("Saving a gesture overwrote another binding");
        trigger.SelectedIndex = 1;
        if (Field<TextBox>("action").Text != "^b") throw new Exception("Gesture editor loaded incorrect action");
        Click("Clear selected gesture");
        map = Field<Dictionary<int, Macro>>("macros");
        if (map[0].DoublePress != null || map[0].Hold?.Action != "^c" || map[0].Action != "^a")
            throw new Exception("Clearing a gesture affected other bindings");
        trigger.SelectedIndex = 0;
        Click("Add action");
        Field<ComboBox>("category").SelectedIndex = 3;
        Field<TextBox>("action").Text = "Write-Output 'second'";
        Click("&Save pad");
        map = Field<Dictionary<int, Macro>>("macros");
        if (map[0].Action != "^a" || map[0].AdditionalActions?.Single().Kind != MacroKind.PowerShell ||
            map[0].Hold?.Action != "^c") throw new Exception("Multiple actions overwrote a gesture");
        trigger.SelectedIndex = 2;
        trigger.SelectedIndex = 0;
        Field<ComboBox>("actionStep").SelectedIndex = 1;
        if (Field<TextBox>("action").Text != "Write-Output 'second'") throw new Exception("Additional action did not reload");
        Click("Move action up");
        Click("&Save pad");
        map = Field<Dictionary<int, Macro>>("macros");
        var restoredSequence = JsonSerializer.Deserialize<Macro>(JsonSerializer.Serialize(map[0]));
        if (restoredSequence.Kind != MacroKind.PowerShell || restoredSequence.AdditionalActions.Single().Action != "^a")
            throw new Exception("Action ordering or persistence failed");
        Click("Remove action");
        Click("&Save pad");
        if (Field<Dictionary<int, Macro>>("macros")[0].AdditionalActions != null)
            throw new Exception("Removing an action failed");
        Click("Clear pad");
        if (Field<Dictionary<int, Macro>>("macros").ContainsKey(0)) throw new Exception("Clear pad must clear all gestures");
        trigger.SelectedIndex = 0;
    }

    internal static void Run()
    {
        var input = new PadGestures();
        var fired = new List<(int, PadGesture)>();
        input.Triggered += (id, gesture) => fired.Add((id, gesture));
        void Expect(params (int, PadGesture)[] expected) {
            if (!System.Linq.Enumerable.SequenceEqual(fired, expected))
                throw new Exception("Unexpected gesture sequence: " + string.Join(", ", fired));
            fired.Clear();
            input.Clear();
        }
        input.Input(0, true, 0, false, false);
        input.Input(0, true, 10, false, false);
        Expect((0, PadGesture.Single)); // Legacy actions remain immediate; duplicate down is ignored.
        input.Input(0, true, 0, true, true);
        input.Input(0, false, 80, true, true);
        input.Advance(379);
        if (fired.Count != 0) throw new Exception("Single press ran before double window expired");
        input.Advance(380);
        Expect((0, PadGesture.Single));
        input.Input(0, true, 0, true, true);
        input.Input(0, false, 50, true, true);
        input.Input(0, true, 200, true, true);
        input.Input(0, false, 250, true, true);
        input.Advance(1000);
        Expect((0, PadGesture.Double));
        input.Input(135, true, 0, true, true);
        input.Advance(599);
        if (fired.Count != 0) throw new Exception("Hold ran too soon");
        input.Advance(600);
        input.Advance(1500);
        input.Input(135, false, 1600, true, true);
        input.Advance(2000);
        Expect((135, PadGesture.Hold));
        input.Input(8, true, 0, false, true);
        input.Input(8, false, 100, false, true);
        Expect((8, PadGesture.Single));
        // A long second press is a hold, without the single or double action.
        input.Input(0, true, 0, true, true);
        input.Input(0, false, 50, true, true);
        input.Input(0, true, 200, true, true);
        input.Advance(800);
        input.Input(0, false, 900, true, true);
        Expect((0, PadGesture.Hold));
        // Pads track timing independently.
        input.Input(0, true, 0, true, true);
        input.Input(0, false, 50, true, true);
        input.Input(1, true, 60, true, true);
        input.Advance(660);
        Expect((0, PadGesture.Single), (1, PadGesture.Hold));
        input.Input(0, true, 0, true, true);
        input.Input(0, false, 50, true, true);
        input.Clear();
        input.Advance(1000);
        Expect();
        input.Input(0, false, 1001, true, true);
        Expect();
        var legacy = JsonSerializer.Deserialize<Macro>("{\"Label\":\"Copy\",\"Action\":\"^c\",\"Color\":2}");
        if (legacy.DoublePress != null || legacy.Hold != null) throw new Exception("Legacy mapping changed");
        var mapping = legacy with { DoublePress = new Macro("Paste", "^v", 2),
            Hold = new Macro("Text", "Hello", 2, MacroKind.Text) };
        var restored = JsonSerializer.Deserialize<Macro>(JsonSerializer.Serialize(mapping));
        if (restored != mapping || (restored with { Color = 3 }).Hold != mapping.Hold)
            throw new Exception("Gesture persistence/painting failed");
        Console.WriteLine("PASS: single, double, hold, duplicate down, independent pads, cancellation and legacy/gesture persistence.");
    }
}
