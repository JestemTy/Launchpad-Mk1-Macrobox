using System;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;

record AppPreferences(bool CloseToTray = false, PressEffect PressEffect = PressEffect.Flash,
    int EffectColor = 3, int EffectInterval = 70, IdleEffect IdleEffect = IdleEffect.Off,
    int IdleColor = 2, int IdleInterval = 160)
{
    public static AppPreferences Load(string path) => File.Exists(path)
        ? JsonSerializer.Deserialize<AppPreferences>(File.ReadAllText(path)) ?? new()
        : new();

    public void Save(string path)
    {
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(this,
            new JsonSerializerOptions { WriteIndented = true }));
        File.Move(path + ".tmp", path, true);
    }
}

interface IStartupRegistration
{
    bool IsEnabled { get; }
    void SetEnabled(bool enabled);
}

sealed class WindowsStartupRegistration : IStartupRegistration
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "LaunchpadMiniMacroBoard";
    readonly string command = BuildCommand(Environment.ProcessPath,
        Path.Combine(AppContext.BaseDirectory, typeof(Board).Assembly.GetName().Name + ".dll"));

    internal static string BuildCommand(string processPath, string assemblyPath)
    {
        if (string.IsNullOrEmpty(processPath)) throw new InvalidOperationException("Cannot locate the app executable.");
        return Path.GetFileNameWithoutExtension(processPath).Equals("dotnet", StringComparison.OrdinalIgnoreCase)
            ? $"\"{processPath}\" \"{assemblyPath}\"" : $"\"{processPath}\"";
    }

    public bool IsEnabled {
        get {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return string.Equals(key?.GetValue(ValueName) as string, command, StringComparison.OrdinalIgnoreCase);
        }
    }

    public void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
        if (enabled) key.SetValue(ValueName, command, RegistryValueKind.String);
        else key.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}
