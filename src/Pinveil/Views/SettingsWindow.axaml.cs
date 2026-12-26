using Avalonia.Controls;
using Avalonia.Interactivity;
using Pinveil.Models;
using Pinveil.ViewModels;

namespace Pinveil.Views;

public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _model;
    private readonly Func<Preferences, Task<string?>> _apply;
    private bool _applying;
    internal event Action<double>? BackgroundTransparencyChanged;

    public SettingsWindow(SettingsViewModel model, Func<Preferences, Task<string?>> apply)
    {
        InitializeComponent();
        Classes.Set("animated", model.AnimationMode != AnimationMode.Instant);
        _model = model;
        _apply = apply;
        DataContext = model;
        _model.PropertyChanged += OnPreferenceChanged;
        Closed += (_, _) => _model.PropertyChanged -= OnPreferenceChanged;
        Closing += (_, e) => { if (_applying) e.Cancel = true; };
    }

    private void OnPreferenceChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsViewModel.BackgroundTransparency))
            BackgroundTransparencyChanged?.Invoke(_model.BackgroundTransparency);
    }

    private async void ApplyClicked(object? sender, RoutedEventArgs e)
    {
        if (_applying) return;
        _applying = true;
        PreferencesContent.IsEnabled = false;
        string? error;
        try { error = await _apply(_model.Snapshot()); }
        finally
        {
            _applying = false;
            PreferencesContent.IsEnabled = true;
        }
        if (error is null) Close();
        else _model.Error = error;
    }

    private void CancelClicked(object? sender, RoutedEventArgs e) => Close();
    private async void OpenRepository(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (!await Launcher.LaunchUriAsync(new Uri("https://github.com/znrxdev/Pinveil")))
                _model.Error = "Could not open the repository.";
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            _model.Error = error.Message;
        }
    }
}
