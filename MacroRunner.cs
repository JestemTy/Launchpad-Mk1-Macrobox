using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Checks")]

[JsonConverter(typeof(JsonStringEnumConverter))]
enum MacroKind { Legacy, Shortcut, Website, Application, PowerShell, Command, File, Text }

record Macro(string Label, string Action, int Color, MacroKind Kind = MacroKind.Legacy,
    string Arguments = "", string WorkingDirectory = "", Macro DoublePress = null, Macro Hold = null)
{
    [JsonIgnore]
    public MacroKind EffectiveKind => Kind == MacroKind.Legacy
        ? (Uri.TryCreate(Action, UriKind.Absolute, out var uri) &&
            (uri.Scheme == "http" || uri.Scheme == "https") ? MacroKind.Website : MacroKind.Shortcut)
        : Kind;
}

static class MacroRunner
{
    public static void Validate(Macro macro)
    {
        if (!Enum.IsDefined(macro.Kind)) throw new Exception("Choose a supported macro category.");
        if (string.IsNullOrEmpty(macro.Action)) return; // Empty LED-only pads are valid.
        if (macro.EffectiveKind == MacroKind.Website &&
            (!Uri.TryCreate(macro.Action, UriKind.Absolute, out var uri) ||
            (uri.Scheme != "http" && uri.Scheme != "https")))
            throw new Exception("Enter a complete website address starting with https:// or http://.");
        if (!string.IsNullOrWhiteSpace(macro.WorkingDirectory) &&
            !Directory.Exists(Environment.ExpandEnvironmentVariables(macro.WorkingDirectory)))
            throw new Exception("The working folder does not exist.");
    }

    public static ProcessStartInfo PrepareProcess(Macro macro)
    {
        Validate(macro);
        var info = new ProcessStartInfo();
        string target = Environment.ExpandEnvironmentVariables(macro.Action.Trim());
        switch (macro.EffectiveKind)
        {
            case MacroKind.Website:
                info.FileName = macro.Action;
                info.UseShellExecute = true;
                break;
            case MacroKind.Application:
            case MacroKind.File:
                info.FileName = target;
                info.UseShellExecute = true;
                info.Arguments = macro.EffectiveKind == MacroKind.Application ? macro.Arguments ?? "" : "";
                break;
            case MacroKind.PowerShell:
                info.FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
                    "WindowsPowerShell", "v1.0", "powershell.exe");
                info.ArgumentList.Add("-NoProfile");
                info.ArgumentList.Add("-NonInteractive");
                info.ArgumentList.Add("-OutputFormat");
                info.ArgumentList.Add("Text");
                info.ArgumentList.Add("-EncodedCommand");
                info.ArgumentList.Add(Convert.ToBase64String(Encoding.Unicode.GetBytes(
                    "[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding\n$ErrorActionPreference = 'Stop'\n" + macro.Action)));
                ConfigureScript(info);
                info.StandardOutputEncoding = info.StandardErrorEncoding = Encoding.UTF8;
                break;
            case MacroKind.Command:
                info.FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe");
                info.Arguments = "/d /s /c \"" + macro.Action + "\"";
                ConfigureScript(info);
                break;
            default: throw new Exception("This macro does not launch a process.");
        }
        if (!string.IsNullOrWhiteSpace(macro.WorkingDirectory))
            info.WorkingDirectory = Environment.ExpandEnvironmentVariables(macro.WorkingDirectory);
        return info;
    }

    static void ConfigureScript(ProcessStartInfo info)
    {
        info.UseShellExecute = false;
        info.CreateNoWindow = true;
        info.WindowStyle = ProcessWindowStyle.Hidden;
        info.RedirectStandardOutput = info.RedirectStandardError = true;
    }

    public static string LiteralKeys(string text)
    {
        var result = new StringBuilder();
        foreach (char c in text.Replace("\r\n", "\n"))
            result.Append(c switch {
                '\r' or '\n' => "{ENTER}", '\t' => "{TAB}",
                '+' or '^' or '%' or '~' or '(' or ')' or '{' or '}' => "{" + c + "}",
                _ => c.ToString()
            });
        return result.ToString();
    }

    public static async Task<string> RunAsync(Macro macro, CancellationToken cancellation)
    {
        Validate(macro);
        if (string.IsNullOrEmpty(macro.Action)) return "No action assigned.";
        if (macro.EffectiveKind is MacroKind.Shortcut or MacroKind.Text) {
            SendKeys.SendWait(macro.EffectiveKind == MacroKind.Text ? LiteralKeys(macro.Action) : macro.Action);
            return "Sent.";
        }
        using var process = Process.Start(PrepareProcess(macro));
        if (macro.EffectiveKind is not (MacroKind.PowerShell or MacroKind.Command)) return "Opened.";
        if (process == null) throw new Exception("The script could not be started.");
        var output = ReadOutput(process.StandardOutput);
        var errors = ReadOutput(process.StandardError);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        try { await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false); }
        catch (OperationCanceledException) {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync().ConfigureAwait(false);
            await Task.WhenAll(output, errors).ConfigureAwait(false);
            throw new Exception(cancellation.IsCancellationRequested ? "Script cancelled." : "Script stopped after 60 seconds.");
        }
        await Task.WhenAll(output, errors).ConfigureAwait(false);
        if (process.ExitCode != 0)
            throw new Exception($"Exit {process.ExitCode}: {errors.Result.Trim()}".Trim());
        return string.IsNullOrWhiteSpace(output.Result) ? "Completed." : output.Result.Trim();
    }

    static async Task<string> ReadOutput(StreamReader reader)
    {
        var result = new StringBuilder();
        var buffer = new char[1024];
        int read;
        while ((read = await reader.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
            if (result.Length < 4096) result.Append(buffer, 0, Math.Min(read, 4096 - result.Length));
        return result.ToString();
    }
}
