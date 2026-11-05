using System;
using System.Collections.Generic;
using System.Linq;

enum PadGesture { Single, Double, Hold }

// Uses explicit monotonic timestamps so timing can be checked without sleeps or MIDI.
sealed class PadGestures
{
    internal const int DoublePressMilliseconds = 300;
    internal const int HoldMilliseconds = 600;
    sealed class State
    {
        internal bool Down, Second, Fired, DoubleEnabled, HoldEnabled;
        internal long PressedAt, ReleasedAt;
    }
    readonly Dictionary<int, State> states = new();
    internal event Action<int, PadGesture> Triggered;
    internal void Clear() => states.Clear();

    internal void Input(int id, bool down, long now, bool doubleEnabled, bool holdEnabled)
    {
        Advance(now);
        if (down) {
            if (states.TryGetValue(id, out var previous)) {
                if (previous.Down) return; // Ignore repeated note-on messages while held.
                previous.Down = true;
                previous.Second = true;
                previous.PressedAt = now;
                return;
            }
            var state = new State { Down = true, PressedAt = now,
                DoubleEnabled = doubleEnabled, HoldEnabled = holdEnabled };
            states[id] = state;
            if (!doubleEnabled && !holdEnabled) {
                state.Fired = true;
                Triggered?.Invoke(id, PadGesture.Single);
            }
        }
        else if (states.TryGetValue(id, out var state) && state.Down) {
            state.Down = false;
            state.ReleasedAt = now;
            if (state.Fired) states.Remove(id);
            else if (state.Second || !state.DoubleEnabled) {
                states.Remove(id);
                Triggered?.Invoke(id, state.Second ? PadGesture.Double : PadGesture.Single);
            }
        }
    }

    internal void Advance(long now)
    {
        foreach (var (id, state) in states.ToArray()) {
            if (state.Down && !state.Fired && state.HoldEnabled && now - state.PressedAt >= HoldMilliseconds) {
                state.Fired = true;
                Triggered?.Invoke(id, PadGesture.Hold);
            }
            else if (!state.Down && now - state.ReleasedAt >= DoublePressMilliseconds) {
                states.Remove(id);
                Triggered?.Invoke(id, PadGesture.Single);
            }
        }
    }
}
