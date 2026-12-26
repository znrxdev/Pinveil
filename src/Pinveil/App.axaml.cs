using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Pinveil.Infrastructure;
using Pinveil.Models;
using Pinveil.Services;
using Pinveil.ViewModels;
using Pinveil.Views;

namespace Pinveil;

// Application vive durante todo el proceso; Window es el tablero que puede
// mostrarse y ocultarse. El ciclo explícito mantiene la bandeja disponible.
public partial class App : Application
{
    public static string VersionLabel { get; } = $"v{typeof(App).Assembly.GetName().Version!.ToString(3)}";

    private WindowsHotkey? _hotkey;
    private BoardWindow? _board;
    private BoardViewModel? _model;
    private IClassicDesktopStyleApplicationLifetime? _desktop;
    private bool _hotkeyRegistered;
    private bool _exiting;
    private bool _openingSettings;
    private bool _preferencesOperationPending;
    private string _hotkeyWarning = "";

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _desktop = desktop;
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var directory = WindowsPackage.DataDirectory;
            _model = new(new NoteRepository(new JsonStore(directory)));
            _board = new BoardWindow(_model);
            _board.SettingsRequested += OpenSettings;
            desktop.Exit += (_, _) => ReleaseResources();
            CreateTray();

            try
            {
                _hotkey = new WindowsHotkey();
                _hotkey.Pressed += _board.Toggle;
                _hotkeyRegistered = _hotkey.TryRegister(_model.Preferences.Hotkey, out _hotkeyWarning);
            }
            catch (System.ComponentModel.Win32Exception error)
            {
                _hotkeyWarning = $"Global shortcut unavailable. {error.Message}";
            }

            if (_hotkeyWarning.Length != 0) _model.Message = JoinMessages(_model.Message, _hotkeyWarning);
            if ((desktop.Args?.Contains("--background") != true && !WindowsPackage.IsStartupActivation()) || _model.HasMessage)
                Avalonia.Threading.Dispatcher.UIThread.Post(_board.RequestShow);
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void CreateTray()
    {
        using var stream = AssetLoader.Open(new Uri("avares://Pinveil/Assets/pinveil.ico"));
        var tray = new TrayIcon { Icon = new WindowIcon(stream), ToolTipText = "Pinveil", IsVisible = true };
        var menu = new NativeMenu();
        Add("Show / hide board", () => _board!.Toggle());
        Add("New note", () => { _model!.Create(NoteKind.Text); _board!.RequestShow(); });
        Add("New checklist", () => { _model!.Create(NoteKind.Tasks); _board!.RequestShow(); });
        Add("Hidden notes", () => { _model!.ShowHidden = true; _board!.RequestShow(); });
        Add("Settings", OpenSettings);
        menu.Add(new NativeMenuItemSeparator());
        Add("Exit Pinveil", Exit);
        tray.Menu = menu;
        tray.Clicked += (_, _) => _board!.Toggle();
        TrayIcon.SetIcons(this, new TrayIcons { tray });

        void Add(string label, Action action)
        {
            var item = new NativeMenuItem(label);
            item.Click += (_, _) => action();
            menu.Add(item);
        }
    }

    private async void OpenSettings()
    {
        if (_openingSettings) return;
        _openingSettings = true;
        try
        {
            var preferences = _model!.Preferences;
            var warning = _hotkeyWarning;
            try
            {
                _preferencesOperationPending = true;
                preferences = preferences with { StartWithWindows = await WindowsStartup.GetEnabledAsync(preferences.StartWithWindows) };
            }
            catch (Exception error) when (IsPreferenceError(error))
            {
                warning = JoinMessages(warning, error.Message);
            }
            finally { _preferencesOperationPending = false; }
            var settings = new SettingsViewModel(preferences) { Error = warning };
            await _board!.ShowSettings(new SettingsWindow(settings, next => ApplyPreferences(next, preferences.StartWithWindows)));
        }
        finally { _openingSettings = false; }
    }

    private async Task<string?> ApplyPreferences(Preferences next, bool previousStartup)
    {
        var previous = _model!.Preferences;
        var wasRegistered = _hotkeyRegistered;
        if (!OperatingSystem.IsWindows()) return "Pinveil requires Windows.";
        if (_hotkey is null) return "The Windows shortcut service is unavailable. Restart Pinveil.";
        if (!_hotkey.TryRegister(next.Hotkey, out var error)) return error;

        var startupChanged = false;
        _preferencesOperationPending = true;
        try
        {
            if (previousStartup != next.StartWithWindows)
            {
                await WindowsStartup.SetEnabledAsync(next.StartWithWindows);
                startupChanged = true;
            }
            _model.SavePreferences(next);
            _board!.UpdateAppearance();
            _hotkeyRegistered = true;
            if (_model.Message == _hotkeyWarning) _model.Message = "";
            _hotkeyWarning = "";
            return null;
        }
        catch (Exception failure) when (IsPreferenceError(failure))
        {
            var message = failure.Message;
            // Revertir los efectos externos si no se pudo guardar la preferencia.
            if (wasRegistered)
            {
                if (!_hotkey.TryRegister(previous.Hotkey, out var rollbackError))
                {
                    _hotkey.Clear();
                    _hotkeyRegistered = false;
                    _hotkeyWarning = rollbackError;
                    message = JoinMessages(message, rollbackError);
                }
            }
            else _hotkey.Clear();
            try
            {
                if (startupChanged)
                    await WindowsStartup.SetEnabledAsync(previousStartup);
            }
            catch (Exception rollback) when (IsPreferenceError(rollback))
            { message = JoinMessages(message, rollback.Message); }
            return message;
        }
        finally { _preferencesOperationPending = false; }
    }

    private static bool IsPreferenceError(Exception error) => JsonStore.IsStorageError(error) ||
        error is System.Security.SecurityException or System.Runtime.InteropServices.COMException or InvalidOperationException;

    private async void Exit()
    {
        if (_exiting || _preferencesOperationPending) return;
        _exiting = true;
        try
        {
            if (_model!.HasDirtyNotes)
            {
                var answer = await _board!.Ask("Save before leaving?",
                    "Some notes contain unsaved changes, including hidden notes and drafts.",
                    new("Save all", ChoiceKind.Primary), new("Discard", ChoiceKind.Destructive),
                    new("Cancel", ChoiceKind.Cancel));
                if (answer == "Save all" && !_model.SaveAll()) return;
                if (answer is not ("Save all" or "Discard")) return;
            }
            _board!.AllowClose();
            ReleaseResources();
            _desktop!.Shutdown();
        }
        finally { _exiting = false; }
    }

    private void ReleaseResources()
    {
        _hotkey?.Dispose();
        _hotkey = null;
        // Al retirar la colección adjunta, Avalonia elimina y libera sus iconos.
        TrayIcon.SetIcons(this, null);
    }

    private static string JoinMessages(string first, string second) =>
        string.Join(" ", new[] { first, second }.Where(s => !string.IsNullOrWhiteSpace(s)));
}
