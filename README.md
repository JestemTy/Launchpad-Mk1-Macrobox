# Launchpad Mini Macro Board

## Game profiles and LED painting

Choose a game/profile in the **Profiles** tab. **New game profile** creates an
empty map; **Duplicate profile** copies the current map. Maps and LED colours
are saved independently in profiles.json beside the executable. Your previous
macros.json is loaded as Default on first use and is left unchanged.
Macros are enabled by default at startup and after connecting. Switching profiles
keeps the current enabled setting. Selection is manual, so choose the game
profile before focusing the game. LED painting pauses macros; re-enable them
when you are ready to use your mappings.

Choose an **LED paint colour**, enable **Paint LEDs**, then click or drag over
the on-screen pads. Colours save when you release the mouse and update the
connected Launchpad immediately. Painting preserves actions and labels; blank
pads can also be coloured. Disable painting to select/edit pads normally.
**Undo last change** restores the last saved edit or paint stroke in the current
session/profile. Creating, deleting or switching profiles clears undo history.
The MK1 supports off, red, green and amber; RGB colours are not available.

Game mappings send key taps through Windows SendKeys. Games requiring held
keys, raw input, or controller input may not respond to these macros.

Minimal Windows desktop app for the original Novation Launchpad Mini MK1.
Requires the .NET 10 SDK. Uses NAudio 2.2.1 and Windows Forms.

Run `dotnet run` in this folder. In VS Code, Ctrl+Shift+B builds;
Terminal > Run Task > run starts the app.

To package a standalone Windows x64 executable with the .NET runtime included:

```powershell
dotnet publish MacroBoard.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o bin/publish/win-x64
```

Distribute `bin/publish/win-x64/MacroBoard.exe`. No separate .NET installation
is required. Keep it in a writable folder: profiles and settings are saved beside
the executable. To carry over your mappings, copy your existing `profiles.json`
alongside it. After moving the app, enable **Start with Windows** again from its
new location to update the startup path. This creates a portable app, not an installer.

Select a pad and use the **Assign** tab: choose a category, enter its action,
optionally add a label and LED colour, then **Save pad**. The editor only shows
options relevant to that category. Profile management and LED painting live in
the **Profiles** and **LEDs** tabs.

| Category | Action |
| --- | --- |
| Keyboard shortcut | Record keys or enter Windows SendKeys syntax. |
| Open app | Browse for an executable/shortcut or enter an executable name such as `notepad.exe`. Optional arguments and working folder are supported. |
| Open website | Enter a complete HTTP/HTTPS URL to open in your default browser. |
| Run PowerShell | Enter Windows PowerShell code, including multiple lines. Optional working folder. |
| Run command | Enter a command for `cmd.exe`, including command chains. Optional working folder. |
| Open file / folder | Browse for a file or choose a folder. Opens with its default Windows application. |
| Type text | Type literal text, including symbols, tabs and newlines, into the focused app. |

App and file paths support environment variables such as `%USERPROFILE%`.
Enter app paths without surrounding quotes; quote individual arguments containing
spaces in the arguments field. Script and command actions run asynchronously in
hidden processes with your Windows account's permissions. Results and errors
appear in the status bar; hover over it for longer output. Scripts stop after
60 seconds or when the board fully exits. Repeated presses on the same pad are ignored
while its script runs. Exiting the board leaves launched apps open.

Existing mappings load automatically: HTTP/HTTPS actions become website macros,
and other existing actions remain keyboard shortcuts. Categories, app arguments
and working folders are saved per pad in `profiles.json` and preserved by LED
painting, profile duplication and undo.

For easier mapping, choose **Record shortcut**, then press a key with
optional Ctrl, Alt or Shift. Escape cancels. Letters, digits, F1–F24, arrows,
navigation keys, Enter, Tab and Space are supported; Windows-key combinations
are not supported. Review the result and choose **Save pad**.

The selected pad has a thicker border and its position appears above the editor.
Use Tab to navigate, Alt+L for the label and Alt+C for the category;
Alt+S saves the pad. Pad tooltips show assigned actions.

Keyboard shortcut actions use Windows SendKeys syntax: `^c` for Ctrl+C, `%{TAB}` for Alt+Tab,
`^+{ESC}` for Ctrl+Shift+Esc, or plain text. Special characters such as
`+`, `^`, `%`, `~`, and braces require SendKeys escaping when typing them literally.
Use the website category for new HTTP/HTTPS URLs. Clear pad removes a mapping.

Connect selects the first MIDI input and output containing Launchpad.
Press pads with macros disabled to check their IDs in the status display.
Enable macros, focus your target application, and press hardware pads to run.
The app must stay running. Disconnect disables macros and clears LEDs.
Mappings save to profiles.json beside the executable.

In **Settings**, enable **Close to system tray** to keep the app and macros running
when you close the window. Double-click its tray icon or choose **Open Macro Board**
to restore it. Choose **Exit** from the tray menu or **Exit app** in Settings to
fully quit. With the option disabled, closing the window exits normally.
The tray preference is saved in `settings.json` beside the executable.

Enable **Start with Windows** to launch this copy of the app when you sign in.
Disable it to remove its startup entry. This uses your current user's Windows
Run registry key and does not require administrator access. Both options default
off. If you move the app, enable startup again from its new location.

The MK1 layout uses grid notes row*16+column, right buttons in column 8,
and top buttons on CC 104–111. UI IDs 128–135 represent those top buttons.
Hardware LED and pad operation must be checked on an attached MK1.
