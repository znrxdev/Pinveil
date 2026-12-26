using Pinveil.Models;

namespace Pinveil.ViewModels;

public sealed class SettingsViewModel : ObservableObject
{
    private string _error = "";
    private double _backgroundTransparency;
    public bool Control { get; set; }
    public bool Shift { get; set; }
    public bool Alt { get; set; }
    public bool Windows { get; set; }
    public string Key { get; set; }
    public AnimationMode AnimationMode { get; set; }
    public bool SpecialAnimations { get; set; }
    public AnimationMode[] AnimationModes { get; } = Enum.GetValues<AnimationMode>();
    public bool StartWithWindows { get; set; }
    public double BackgroundTransparency
    {
        get => _backgroundTransparency;
        set => Set(ref _backgroundTransparency, value);
    }
    public string[] Keys { get; } = [.. Enumerable.Range('A', 26).Select(i => ((char)i).ToString()),
        .. Enumerable.Range(0, 10).Select(i => i.ToString()), .. Enumerable.Range(1, 12).Select(i => $"F{i}")];

    public string Error { get => _error; set { if (Set(ref _error, value)) Notify(nameof(HasError)); } }
    public bool HasError => !string.IsNullOrEmpty(Error);

    public SettingsViewModel(Preferences prefs)
    {
        Control = prefs.Hotkey.Modifiers.HasFlag(HotkeyModifiers.Control);
        Shift = prefs.Hotkey.Modifiers.HasFlag(HotkeyModifiers.Shift);
        Alt = prefs.Hotkey.Modifiers.HasFlag(HotkeyModifiers.Alt);
        Windows = prefs.Hotkey.Modifiers.HasFlag(HotkeyModifiers.Windows);
        Key = prefs.Hotkey.Key is >= 0x70 and <= 0x7B ? $"F{prefs.Hotkey.Key - 0x6F}" :
            ((char)prefs.Hotkey.Key).ToString();
        AnimationMode = prefs.AnimationMode;
        SpecialAnimations = prefs.SpecialAnimations;
        StartWithWindows = prefs.StartWithWindows;
        _backgroundTransparency = prefs.BackgroundTransparency;
    }

    public Preferences Snapshot()
    {
        HotkeyModifiers modifiers = 0;
        if (Control) modifiers |= HotkeyModifiers.Control;
        if (Shift) modifiers |= HotkeyModifiers.Shift;
        if (Alt) modifiers |= HotkeyModifiers.Alt;
        if (Windows) modifiers |= HotkeyModifiers.Windows;
        uint key = Key.Length > 1 ? 0x6F + uint.Parse(Key[1..]) : Key[0];
        return new Preferences(new Hotkey(modifiers, key), AnimationMode, StartWithWindows,
            (int)Math.Round(BackgroundTransparency), SpecialAnimations);
    }
}
