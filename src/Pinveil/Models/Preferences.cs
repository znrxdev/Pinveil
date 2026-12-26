namespace Pinveil.Models;

[Flags]
public enum HotkeyModifiers : uint { Alt = 1, Control = 2, Shift = 4, Windows = 8 }

public sealed record Hotkey(HotkeyModifiers Modifiers, uint Key)
{
    public static Hotkey Default { get; } = new(HotkeyModifiers.Control | HotkeyModifiers.Shift, 0x4E);

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsValid => Modifiers != 0 && ((uint)Modifiers & ~15u) == 0 &&
        (Key is >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A or >= 0x70 and <= 0x7B);

    public override string ToString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(HotkeyModifiers.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(HotkeyModifiers.Windows)) parts.Add("Win");
        parts.Add(Key is >= 0x70 and <= 0x7B ? $"F{Key - 0x6F}" : ((char)Key).ToString());
        return string.Join(" + ", parts);
    }
}

public enum AnimationMode { Instant, Balanced, Smooth }

public sealed record Preferences(Hotkey Hotkey, AnimationMode AnimationMode, bool StartWithWindows, int BackgroundTransparency,
    bool SpecialAnimations = true)
{
    public const int DefaultBackgroundTransparency = 50;
    public static Preferences Default { get; } = new(Hotkey.Default, AnimationMode.Balanced, false, DefaultBackgroundTransparency);
}

public sealed record AppData(int SchemaVersion, Note[] Notes, Preferences Preferences)
{
    public static AppData Empty => new(1, [], Preferences.Default);
}
