# Launchpad Macrobox

A lightweight C# console prototype for a Launchpad macro box. No external packages.
Requires Windows and the .NET 10 SDK.

## Run

```powershell
dotnet run --project src/LaunchpadMacrobox
```

An 8-by-8 pad grid appears in the terminal. Type a coordinate such as `A1`,
or a logical pad number from `0` to `63`, then press Enter.
Type `grid` to show the grid again or `q` to quit.

| Pad | Action |
| --- | --- |
| A1 | Open Notepad |
| A2 | Open File Explorer |
| A3 | Show local time |
| A4 | Increment a session counter |
| A5 | Reset the counter |

All other pads are empty. The counter is kept in memory until the app exits.
Invalid input and action errors are reported without ending the app.

## Customize

Add bindings in `src/LaunchpadMacrobox/Program.cs`:

```csharp
Bind(8, "Hello", () => Console.WriteLine("Hello from B1"));
```

Logical pad numbers run left to right, then top to bottom: A1 is 0, A8 is 7,
B1 is 8, and H8 is 63. Keep labels at most eight characters for grid alignment.
`MacroMap` stores actions; binding an existing number replaces its action.

This prototype uses typed input. Physical Launchpad MIDI input, device-specific
pad mapping, and LED output are not implemented.

## Build

```powershell
dotnet build LaunchpadMacrobox.slnx
```
