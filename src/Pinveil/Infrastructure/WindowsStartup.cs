using Microsoft.Win32;
using System.Runtime.Versioning;

namespace Pinveil.Infrastructure;

[SupportedOSPlatform("windows")]
public static class WindowsStartup
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Pinveil";

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
        if (enabled)
        {
            // Las comillas son necesarias para rutas de la distribución portable con espacios.
            var path = Environment.ProcessPath ?? throw new IOException("Executable path unavailable.");
            key.SetValue(ValueName, $"\"{path}\" --background", RegistryValueKind.String);
        }
        else key.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}
