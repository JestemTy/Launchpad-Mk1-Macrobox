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

In **LEDs > Button responses**, choose **Off**, **Flash pressed pad**,
**Ripple from pad**, **Sweep across device**, or **Dance across device**.
Choose red, green or amber and a slow, normal or fast speed; Dance cycles all
three colours. **Preview response** plays the effect on screen and on a connected
device, starting from the selected pad. Hardware presses trigger responses even
with macros disabled or no action assigned. Painting pauses responses.
Each press restarts the animation; saved pad colours return when it finishes.
Profile changes, pad edits and disconnect stop the animation. Response settings
are saved in `settings.json` and apply across profiles. Flash is the default.

Under **LEDs > Idle lighting**, choose **Off** (default), **Diagonal wave**,
**Chasing light**, **Sparkle**, or **Dance**, with separate colour and speed
settings. A connected device begins its idle animation after five seconds without
a hardware press. Press responses interrupt it; idle lighting resumes after the
pause. Painting suspends both types of animation. Unlit animation pads retain
their saved colours, and Dance cycles red, green and amber.
**Preview idle lighting** starts a continuous preview immediately, even without
a connected device. **Stop idle preview** restores saved colours; a connected
device resumes its normal five-second idle delay. Disconnect stops all animations.
Idle preferences are saved in `settings.json` across profiles and app restarts.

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

Each pad can have three independent gesture bindings. Each binding can run multiple actions. In **Assign > Button gesture**,
choose **Single press**, **Double press**, or **Hold (600 ms)**, configure the
action and **Save pad** before switching gestures. All macro categories work
with every gesture. Use **Add action** to build a sequence, and **Action in sequence**
to edit each step. **Move action up/down** changes the order; **Remove action**
removes the selected step. For example, configure Action 1 as a keyboard shortcut
and Action 2 as Run PowerShell, then choose **Save pad** to save both.
Actions run in order, waiting for each script to finish before continuing. An error
stops the sequence. The pad stays busy until the whole sequence finishes.
The label on the first action appears on the pad. Save before switching pads or gestures. **Clear selected gesture** removes just that action;
**Clear pad** removes all three actions and its LED colour. LED colour is shared
by the whole pad. Tooltips show all assigned gestures.

Double press means two taps with at most 300 ms between the first release and
the second press. Hold runs once after 600 ms, without also running single or
double press. A long second press also counts as a hold when a hold action is
assigned. With double press configured, a single tap waits 300 ms after release;
with only hold configured, a short tap runs on release. Pads with only a single
action keep their immediate press behaviour. Hardware note-off and zero-velocity
releases are supported, including top-button CC releases. Changing mappings or
profiles, disabling macros, painting, or disconnecting cancels pending gestures.
Existing mappings remain single-press actions. All three actions are preserved
by profile duplication, LED painting and undo.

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
