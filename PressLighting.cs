using System;

enum PressEffect { Off, Flash, Ripple, Sweep, Dance }

static class PressLighting
{
    internal static (int X, int Y) Position(int id) => id >= 128
        ? (id - 128, 0) : (id % 16, id / 16 + 1);

    internal static int FrameCount(PressEffect effect) => effect switch {
        PressEffect.Flash => 4, PressEffect.Ripple => 17,
        PressEffect.Sweep => 11, PressEffect.Dance => 24, _ => 0
    };

    // Null means show the pad's saved colour. Values are MK1 palette indexes.
    internal static int? ColorAt(PressEffect effect, int origin, int id, int frame, int color)
    {
        if (frame < 0 || frame >= FrameCount(effect)) return null;
        var (x, y) = Position(id);
        var (ox, oy) = Position(origin);
        return effect switch {
            PressEffect.Flash when id == origin => color,
            PressEffect.Ripple when Math.Abs(x - ox) + Math.Abs(y - oy) == frame => color,
            PressEffect.Sweep when x == frame || x == frame - 1 => color,
            PressEffect.Dance when (x + y + frame) % 4 == 0 => 1 + (x + frame / 2) % 3,
            _ => null
        };
    }
}
