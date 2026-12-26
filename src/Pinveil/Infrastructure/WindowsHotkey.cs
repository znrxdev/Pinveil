using System.ComponentModel;
using System.Runtime.InteropServices;
using Pinveil.Models;

namespace Pinveil.Infrastructure;

// Una ventana Win32 de solo mensajes pertenece al hilo de Avalonia. Windows
// entrega WM_HOTKEY a su WndProc sin hooks globales ni sondeo del teclado.
public sealed class WindowsHotkey : IDisposable
{
    private const uint HotkeyMessage = 0x0312;
    private const uint NoRepeat = 0x4000;
    private readonly WndProc _callback;
    private readonly string _className = $"Pinveil.Hotkey.{Guid.NewGuid():N}";
    private readonly nint _module;
    private nint _window;
    private int _activeId;
    private Hotkey? _current;
    public event Action? Pressed;

    public WindowsHotkey()
    {
        _module = GetModuleHandle(null);
        _callback = WindowProc; // Mantiene vivo el delegado mientras Win32 conserva su puntero.
        var windowClass = new WindowClass
        {
            Size = (uint)Marshal.SizeOf<WindowClass>(),
            WindowProc = Marshal.GetFunctionPointerForDelegate(_callback),
            Instance = _module,
            ClassName = _className
        };
        if (RegisterClassEx(ref windowClass) == 0) throw new Win32Exception();
        _window = CreateWindowEx(0, _className, "", 0, 0, 0, 0, 0, new nint(-3), 0, _module, 0);
        if (_window == 0)
        {
            var error = new Win32Exception();
            UnregisterClass(_className, _module);
            throw error;
        }
    }

    public bool TryRegister(Hotkey hotkey, out string error)
    {
        if (_current == hotkey) { error = ""; return true; }
        if (!hotkey.IsValid) { error = "Choose at least one modifier and a supported key."; return false; }
        // Registrar primero con otro ID permite conservar el acceso anterior
        // si el nuevo atajo pertenece a otra aplicación.
        var nextId = _activeId == 1 ? 2 : 1;
        if (!RegisterHotKey(_window, nextId, (uint)hotkey.Modifiers | NoRepeat, hotkey.Key))
        {
            error = $"Could not register {hotkey}. {new Win32Exception().Message}";
            return false;
        }
        if (_activeId != 0) UnregisterHotKey(_window, _activeId);
        _activeId = nextId;
        _current = hotkey;
        error = "";
        return true;
    }

    public void Clear()
    {
        if (_activeId != 0) UnregisterHotKey(_window, _activeId);
        _activeId = 0;
        _current = null;
    }

    private nint WindowProc(nint hwnd, uint message, nint wParam, nint lParam)
    {
        if (message == HotkeyMessage && _activeId != 0 && wParam == _activeId)
        {
            // Se difiere la acción para no ejecutar código de la interfaz dentro de WndProc.
            Avalonia.Threading.Dispatcher.UIThread.Post(() => Pressed?.Invoke());
            return 0;
        }
        return DefWindowProc(hwnd, message, wParam, lParam);
    }

    public void Dispose()
    {
        if (_window == 0) return;
        Clear();
        DestroyWindow(_window);
        _window = 0;
        UnregisterClass(_className, _module);
    }

    public static (int X, int Y) CursorPosition()
    {
        GetCursorPos(out var point);
        return (point.X, point.Y);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint WndProc(nint hwnd, uint message, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WindowClass
    {
        public uint Size, Style;
        public nint WindowProc;
        public int ClassExtra, WindowExtra;
        public nint Instance, Icon, Cursor, Background;
        public string? MenuName, ClassName;
        public nint SmallIcon;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint GetModuleHandle(string? moduleName);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClassEx(ref WindowClass windowClass);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool UnregisterClass(string className, nint instance);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateWindowEx(uint exStyle, string className, string windowName,
        uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint DefWindowProc(nint hwnd, uint message, nint wParam, nint lParam);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(nint hwnd, int id);
    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(nint hwnd);
    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point point);
}
