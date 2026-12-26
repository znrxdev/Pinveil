using Microsoft.Win32;

namespace Pinveil.Infrastructure;

public static class WindowsStartup
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Pinveil";
    private const string StartupTaskId = "PinveilStartup";

    public static async Task<bool> GetEnabledAsync(bool portablePreference)
    {
        if (!WindowsPackage.IsPackaged) return portablePreference;
        var task = await global::Windows.ApplicationModel.StartupTask.GetAsync(StartupTaskId);
        return task.State is global::Windows.ApplicationModel.StartupTaskState.Enabled
            or global::Windows.ApplicationModel.StartupTaskState.EnabledByPolicy;
    }

    public static async Task SetEnabledAsync(bool enabled)
    {
        if (!WindowsPackage.IsPackaged)
        {
            SetPortableEnabled(enabled);
            return;
        }

        // La entrada de inicio empaquetada pertenece a Windows. El usuario o
        // una directiva pueden bloquear su activación y hay que respetarlo.
        var task = await global::Windows.ApplicationModel.StartupTask.GetAsync(StartupTaskId);
        if (enabled)
        {
            var state = await task.RequestEnableAsync();
            if (state is not (global::Windows.ApplicationModel.StartupTaskState.Enabled or
                global::Windows.ApplicationModel.StartupTaskState.EnabledByPolicy))
                throw new InvalidOperationException("Windows did not enable startup. Check Startup apps in Windows Settings.");
        }
        else
        {
            task.Disable();
            if (task.State is global::Windows.ApplicationModel.StartupTaskState.Enabled or
                global::Windows.ApplicationModel.StartupTaskState.EnabledByPolicy)
                throw new InvalidOperationException("Windows did not disable startup. Check Startup apps in Windows Settings.");
        }
    }

    private static void SetPortableEnabled(bool enabled)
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
