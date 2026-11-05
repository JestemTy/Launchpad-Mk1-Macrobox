enum IdleEffect { Off, Wave, Chase, Sparkle, Dance }

static class IdleLighting
{
    internal const int CycleLength = 144;

    internal static int? ColorAt(IdleEffect effect, int id, int frame, int color)
    {
        if (frame < 0) return null;
        frame %= CycleLength;
        var (x, y) = PressLighting.Position(id);
        return effect switch {
            IdleEffect.Wave when (x + y + frame) % 9 < 2 => color,
            IdleEffect.Chase when y * 9 + (y % 2 == 0 ? x : 8 - x) == frame % 81 => color,
            IdleEffect.Sparkle when (id * 37 + frame * 17) % 23 < 2 => color,
            IdleEffect.Dance when (x + y + frame) % 4 == 0 => 1 + (x + frame / 2) % 3,
            _ => null
        };
    }
}
