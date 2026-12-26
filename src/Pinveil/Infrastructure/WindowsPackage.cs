using System.Runtime.InteropServices;
using Windows.ApplicationModel.Activation;

namespace Pinveil.Infrastructure;

internal static class WindowsPackage
{
    private const int InsufficientBuffer = 122;
    private const int NoPackage = 15700;
    private static readonly Lazy<bool> Identity = new(DetectIdentity);

    internal static bool IsPackaged => Identity.Value;

    // Windows proporciona una carpeta de datos propia a las aplicaciones
    // empaquetadas. Su uso explícito evita mezclar archivos con la edición portable.
    internal static string DataDirectory => IsPackaged
        ? global::Windows.Storage.ApplicationData.Current.LocalFolder.Path
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pinveil");

    internal static bool IsStartupActivation()
    {
        if (!IsPackaged) return false;
        try
        {
            return global::Windows.ApplicationModel.AppInstance.GetActivatedEventArgs()?.Kind == ActivationKind.StartupTask;
        }
        catch (COMException error)
        {
            // Una ejecución directa del binario empaquetado puede carecer
            // de información de activación. En ese caso se abre el tablero.
            System.Diagnostics.Trace.WriteLine(error.Message);
            return false;
        }
    }

    private static bool DetectIdentity()
    {
        if (!OperatingSystem.IsWindows()) return false;
        uint length = 0;
        var result = GetCurrentPackageFullName(ref length, IntPtr.Zero);
        return result switch
        {
            InsufficientBuffer or 0 => true,
            NoPackage => false,
            _ => throw new System.ComponentModel.Win32Exception(result)
        };
    }

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern int GetCurrentPackageFullName(ref uint packageFullNameLength, IntPtr packageFullName);
}
