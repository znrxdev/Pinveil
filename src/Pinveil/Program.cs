using Avalonia;

namespace Pinveil;

internal static class Program
{
    // Windows exige un hilo STA para las operaciones de escritorio. El mutex se
    // conserva durante toda la ejecución, incluso cuando el tablero está oculto.
    [STAThread]
    public static void Main(string[] args)
    {
        using var instance = new Mutex(true, @"Local\Pinveil.Desktop", out var ownsMutex);
        if (!ownsMutex)
            return;

        try
        {
            // AppBuilder selecciona el backend de la plataforma e inicializa el
            // Dispatcher antes de crear App. El ciclo de vida se controla explícitamente.
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args,
                Avalonia.Controls.ShutdownMode.OnExplicitShutdown);
        }
        finally
        {
            instance.ReleaseMutex();
        }
    }

    // Win32 usa la composición nativa de Windows cuando está disponible.
    // Ese backend marca el ritmo del renderizado sin fijar los FPS de Pinveil.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
